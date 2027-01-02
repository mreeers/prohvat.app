using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services;

public class TelegramUpdateHandler : ITelegramUpdateHandler
{
    private readonly ITelegramBotService _telegramBotService;

    public TelegramUpdateHandler(ITelegramBotService telegramBotService)
    {
        _telegramBotService = telegramBotService;
    }

    public async Task HandleUpdateAsync(JsonElement update, CancellationToken cancellationToken = default)
    {
        if (!update.TryGetProperty("message", out var messageEl))
            return;

        if (!messageEl.TryGetProperty("chat", out var chatEl) ||
            !chatEl.TryGetProperty("id", out var chatIdEl) ||
            !chatIdEl.TryGetInt64(out var chatId))
            return;

        var text = messageEl.TryGetProperty("text", out var textEl)
            ? (textEl.GetString() ?? string.Empty).Trim()
            : string.Empty;

        if (string.IsNullOrWhiteSpace(text))
            return;

        var firstName = messageEl.TryGetProperty("from", out var fromEl) &&
                        fromEl.TryGetProperty("first_name", out var fnEl)
            ? (fnEl.GetString() ?? "райдер")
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
    }
}
