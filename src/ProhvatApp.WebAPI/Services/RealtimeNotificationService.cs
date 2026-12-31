using System;
using System.Collections.Generic;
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

    public RealtimeNotificationService(IHubContext<ProhvatHub> hubContext)
    {
        _hubContext = hubContext;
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
    }

    public async Task BroadcastSosAlertAsync(SosSignalDto signal, IEnumerable<Guid>? urgentTargetUserIds = null)
    {
        await _hubContext.Clients.All.SendAsync("ReceiveSosAlert", signal);

        var targets = urgentTargetUserIds?.Distinct().Select(x => x.ToString()).ToList();
        if (targets != null && targets.Count > 0)
        {
            await _hubContext.Clients.Users(targets).SendAsync("ReceiveUrgentSos", signal);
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
