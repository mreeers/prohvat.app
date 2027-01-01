using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services;

public class TelegramBotService : ITelegramBotService
{
    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TelegramBotService> _logger;

    public string BotToken { get; }
    public string BotUsername { get; }
    public string WebAppUrl { get; }
    public bool IsConfigured => !string.IsNullOrWhiteSpace(BotToken);

    public TelegramBotService(
        IConfiguration configuration,
        IServiceScopeFactory scopeFactory,
        ILogger<TelegramBotService> logger)
    {
        BotToken = (configuration["Telegram:BotToken"] ?? string.Empty).Trim();
        BotUsername = (configuration["Telegram:BotUsername"] ?? string.Empty).Trim().TrimStart('@');
        WebAppUrl = (configuration["Telegram:WebAppUrl"] ?? string.Empty).Trim().TrimEnd('/');
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task SendMessageAsync(
        long chatId,
        string text,
        string? webAppButtonText = null,
        string? webAppRelativePath = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(text))
            return;

        try
        {
            var url = $"https://api.telegram.org/bot{BotToken}/sendMessage";
            object payload;

            if (!string.IsNullOrWhiteSpace(webAppButtonText) &&
                !string.IsNullOrWhiteSpace(WebAppUrl) &&
                WebAppUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                var rel = string.IsNullOrWhiteSpace(webAppRelativePath)
                    ? string.Empty
                    : (webAppRelativePath.StartsWith('/') ? webAppRelativePath : $"/{webAppRelativePath}");

                payload = new
                {
                    chat_id = chatId,
                    text,
                    disable_web_page_preview = true,
                    reply_markup = new
                    {
                        inline_keyboard = new[]
                        {
                            new[]
                            {
                                new
                                {
                                    text = webAppButtonText,
                                    web_app = new { url = $"{WebAppUrl}{rel}" }
                                }
                            }
                        }
                    }
                };
            }
            else
            {
                payload = new
                {
                    chat_id = chatId,
                    text,
                    disable_web_page_preview = true
                };
            }

            using var response = await SharedHttpClient.PostAsJsonAsync(url, payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Telegram sendMessage returned status {StatusCode} for chat {ChatId}", response.StatusCode, chatId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send Telegram message to chat {ChatId}", chatId);
        }
    }

    public async Task SendLocationAsync(
        long chatId,
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
            return;

        try
        {
            var url = $"https://api.telegram.org/bot{BotToken}/sendLocation";
            var payload = new
            {
                chat_id = chatId,
                latitude,
                longitude
            };

            using var response = await SharedHttpClient.PostAsJsonAsync(url, payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Telegram sendLocation returned status {StatusCode} for chat {ChatId}", response.StatusCode, chatId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send Telegram location to chat {ChatId}", chatId);
        }
    }

    public async Task NotifyUserAsync(
        Guid userId,
        string title,
        string message,
        string? relativeLink = null,
        double? sosLat = null,
        double? sosLng = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
            return;

        long? telegramId;
        bool enabled;

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var info = await context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.TelegramId, u.TelegramNotificationsEnabled })
                .FirstOrDefaultAsync(cancellationToken);

            telegramId = info?.TelegramId;
            enabled = info?.TelegramNotificationsEnabled ?? false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read Telegram preferences for user {UserId}", userId);
            return;
        }

        if (!telegramId.HasValue || !enabled)
            return;

        var fullText = string.IsNullOrWhiteSpace(title) ? message : $"{title}\n{message}";
        var buttonText = (sosLat.HasValue && sosLng.HasValue)
            ? "🚨 Открыть SOS на карте"
            : (!string.IsNullOrWhiteSpace(relativeLink) && relativeLink.Contains("rideId=", StringComparison.OrdinalIgnoreCase)
                ? "🗺️ Открыть рейд"
                : "🗺️ Открыть в PROHVAT");

        await SendMessageAsync(telegramId.Value, fullText, buttonText, relativeLink, cancellationToken);

        if (sosLat.HasValue && sosLng.HasValue)
        {
            await SendLocationAsync(telegramId.Value, sosLat.Value, sosLng.Value, cancellationToken);
        }
    }
}
