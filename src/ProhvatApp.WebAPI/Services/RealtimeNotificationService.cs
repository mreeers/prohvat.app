using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Sos.DTOs;
using ProhvatApp.WebAPI.Hubs;

namespace ProhvatApp.WebAPI.Services;

public class RealtimeNotificationService : IRealtimeNotificationService
{
    private readonly IHubContext<ProhvatHub> _hubContext;
    private readonly ITelegramBotService _telegramBotService;

    public RealtimeNotificationService(
        IHubContext<ProhvatHub> hubContext,
        ITelegramBotService telegramBotService)
    {
        _hubContext = hubContext;
        _telegramBotService = telegramBotService;
    }

    public async Task SendNotificationAsync(Guid userId, string title, string message, string? url = null, Guid? notificationId = null)
    {
        var id = notificationId ?? Guid.NewGuid();
        var link = url ?? string.Empty;
        await _hubContext.Clients.User(userId.ToString()).SendAsync("ReceiveNotification", new
        {
            Id = id,
            Title = title,
            Message = message,
            Link = link,
            Url = link,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        // SOS alerts are pushed to Telegram in BroadcastSosAlertAsync with a native GPS pin (avoid duplicates)
        if (!string.IsNullOrWhiteSpace(title) && !title.StartsWith("🚨", StringComparison.Ordinal))
        {
            await _telegramBotService.NotifyUserAsync(userId, title, message, link);
        }
    }

    public async Task BroadcastSosAlertAsync(SosSignalDto signal, IEnumerable<Guid>? urgentTargetUserIds = null)
    {
        await _hubContext.Clients.All.SendAsync("ReceiveSosAlert", signal);

        var targets = urgentTargetUserIds?.Distinct().ToList();
        if (targets != null && targets.Count > 0)
        {
            await _hubContext.Clients.Users(targets.Select(x => x.ToString()).ToList()).SendAsync("ReceiveUrgentSos", signal);

            var latStr = signal.Latitude.ToString("F6", CultureInfo.InvariantCulture);
            var lngStr = signal.Longitude.ToString("F6", CultureInfo.InvariantCulture);
            var link = $"/?sosId={signal.Id}&lat={latStr}&lng={lngStr}&zoom=15";
            var sourceLabel = string.Equals(signal.Source, "SMS", StringComparison.OrdinalIgnoreCase) ? " [SMS]" : string.Empty;
            var msg = $"SOS{sourceLabel} от @{signal.Username} ({signal.ProblemLabel}): {signal.Message}\nКоординаты: {latStr}, {lngStr}";

            foreach (var targetId in targets)
            {
                await _telegramBotService.NotifyUserAsync(
                    targetId,
                    "🚨 ЭКСТРЕННЫЙ СИГНАЛ SOS",
                    msg,
                    link,
                    signal.Latitude,
                    signal.Longitude);
            }
        }
    }

    public async Task BroadcastSosResolvedAsync(Guid sosId, Guid userId)
    {
        await _hubContext.Clients.All.SendAsync("SosResolved", new
        {
            SosId = sosId,
            UserId = userId
        });
    }
}
