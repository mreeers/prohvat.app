using System;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TelegramController : ControllerBase
{
    private readonly ITelegramBotService _telegramBotService;
    private readonly IApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public TelegramController(
        ITelegramBotService telegramBotService,
        IApplicationDbContext context,
        IConfiguration configuration)
    {
        _telegramBotService = telegramBotService;
        _context = context;
        _configuration = configuration;
    }

    [HttpPost("webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook([FromBody] JsonElement update, CancellationToken cancellationToken)
    {
        if (!_telegramBotService.IsConfigured)
        {
            return StatusCode(503, new { Error = "Telegram bot is not configured." });
        }

        var configuredSecret = (_configuration["Telegram:WebhookSecret"] ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(configuredSecret))
        {
            return StatusCode(503, new { Error = "Telegram webhook secret is not configured." });
        }

        var providedSecret = Request.Headers["X-Telegram-Bot-Api-Secret-Token"].ToString();
        if (!string.Equals(configuredSecret, providedSecret, StringComparison.Ordinal))
        {
            return Unauthorized();
        }

        if (!update.TryGetProperty("message", out var messageEl))
            return Ok();

        if (!messageEl.TryGetProperty("chat", out var chatEl) || !chatEl.TryGetProperty("id", out var chatIdEl) || !chatIdEl.TryGetInt64(out var chatId))
            return Ok();

        var text = messageEl.TryGetProperty("text", out var textEl) ? (textEl.GetString() ?? string.Empty).Trim() : string.Empty;
        var firstName = messageEl.TryGetProperty("from", out var fromEl) && fromEl.TryGetProperty("first_name", out var fnEl)
            ? fnEl.GetString() ?? "райдер"
            : "райдер";

        var command = text.Split(' ', '@')[0].ToLowerInvariant();

        switch (command)
        {
            case "/start":
                await _telegramBotService.SendMessageAsync(
                    chatId,
                    $"Привет, {firstName}! 🏍️❄️\n\nPROHVAT.APP — 100% бесплатный сервис, чтобы находить компанию на покатушку рядом, следить за колонной в Live Tracking и вызывать помощь по SOS.\n\nКоманды:\n/company — кто ищет компанию\n/sos — экстренная помощь\n/help — справка",
                    "🗺️ Открыть карту PROHVAT",
                    "/",
                    cancellationToken);
                break;

            case "/company":
                await _telegramBotService.SendMessageAsync(
                    chatId,
                    "🤝 Открой карту PROHVAT, нажми «Компания» — и тебя сразу увидят райдеры рядом, готовые катнуть вместе!",
                    "🤝 Найти компанию",
                    "/",
                    cancellationToken);
                break;

            case "/sos":
                await _telegramBotService.SendMessageAsync(
                    chatId,
                    "🚨 Если нужна экстренная помощь — открой SOS в приложении (оповестит райдеров в 15 км и всю колонну, а без интернета сформирует офлайн-SMS).",
                    "🚨 Открыть SOS",
                    "/",
                    cancellationToken);
                break;

            case "/help":
                await _telegramBotService.SendMessageAsync(
                    chatId,
                    "Доступные команды:\n/start — открыть PROHVAT Mini App\n/company — найти компанию рядом\n/sos — экстренный вызов помощи\n\nВсе функции платформы бесплатны — без подписок и ограничений.",
                    "🗺️ Открыть PROHVAT",
                    "/",
                    cancellationToken);
                break;
        }

        return Ok();
    }

    [HttpPut("notifications")]
    [Authorize]
    public async Task<IActionResult> SetNotifications([FromBody] TelegramNotificationsRequest request, CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null)
            return NotFound();

        user.TelegramNotificationsEnabled = request.Enabled;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new { Enabled = user.TelegramNotificationsEnabled });
    }
}

public class TelegramNotificationsRequest
{
    public bool Enabled { get; set; }
}
