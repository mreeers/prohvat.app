using System;
using System.Threading;
using System.Threading.Tasks;

namespace ProhvatApp.Application.Common.Interfaces;

public interface ITelegramBotService
{
    bool IsConfigured { get; }
    string BotUsername { get; }
    string WebAppUrl { get; }
    string BotToken { get; }

    Task SendMessageAsync(
        long chatId,
        string text,
        string? webAppButtonText = null,
        string? webAppRelativePath = null,
        CancellationToken cancellationToken = default);

    Task SendLocationAsync(
        long chatId,
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default);

    Task NotifyUserAsync(
        Guid userId,
        string title,
        string message,
        string? relativeLink = null,
        double? sosLat = null,
        double? sosLng = null,
        CancellationToken cancellationToken = default);
}
