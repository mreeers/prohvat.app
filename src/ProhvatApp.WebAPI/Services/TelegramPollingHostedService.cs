using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.WebAPI.Services;

public class TelegramPollingHostedService : BackgroundService
{
    private static readonly HttpClient PollingClient = new()
    {
        Timeout = TimeSpan.FromSeconds(40)
    };

    private readonly ITelegramBotService _telegramBotService;
    private readonly ITelegramUpdateHandler _updateHandler;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TelegramPollingHostedService> _logger;

    public TelegramPollingHostedService(
        ITelegramBotService telegramBotService,
        ITelegramUpdateHandler updateHandler,
        IConfiguration configuration,
        ILogger<TelegramPollingHostedService> logger)
    {
        _telegramBotService = telegramBotService;
        _updateHandler = updateHandler;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var usePolling = _configuration.GetValue("Telegram:UsePolling", true);
        if (!usePolling || !_telegramBotService.IsConfigured)
        {
            _logger.LogInformation("Telegram long polling is disabled (UsePolling={UsePolling}, IsConfigured={IsConfigured}).",
                usePolling, _telegramBotService.IsConfigured);
            return;
        }

        var token = (_configuration["Telegram:BotToken"] ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(token))
            return;

        // Disable webhook (preserving pending updates) so getUpdates does not receive 409 Conflict.
        try
        {
            var deleteUrl = $"https://api.telegram.org/bot{token}/deleteWebhook?drop_pending_updates=false";
            using var delResponse = await PollingClient.PostAsync(deleteUrl, content: null, stoppingToken);
            if (delResponse.IsSuccessStatusCode)
            {
                _logger.LogInformation("Telegram webhook cleared; starting long polling for @{BotUsername}.", _telegramBotService.BotUsername);
            }
            else
            {
                _logger.LogWarning("Telegram deleteWebhook returned {StatusCode}; will continue polling.", delResponse.StatusCode);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to call Telegram deleteWebhook before polling.");
        }

        long offset = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var url = $"https://api.telegram.org/bot{token}/getUpdates?offset={offset}&timeout=25&allowed_updates=%5B%22message%22%5D";
                using var response = await PollingClient.GetAsync(url, stoppingToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Telegram getUpdates returned {StatusCode}.", response.StatusCode);
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                    continue;
                }

                await using var stream = await response.Content.ReadAsStreamAsync(stoppingToken);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: stoppingToken);

                if (!doc.RootElement.TryGetProperty("ok", out var okEl) || !okEl.GetBoolean())
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                    continue;
                }

                if (!doc.RootElement.TryGetProperty("result", out var resultsEl) || resultsEl.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var item in resultsEl.EnumerateArray())
                {
                    if (item.TryGetProperty("update_id", out var idEl) && idEl.TryGetInt64(out var updateId))
                    {
                        if (updateId >= offset)
                            offset = updateId + 1;
                    }

                    try
                    {
                        await _updateHandler.HandleUpdateAsync(item, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to handle Telegram update at offset {Offset}.", offset);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Telegram polling iteration failed; retrying in 5 seconds.");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
