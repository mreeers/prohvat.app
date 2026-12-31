using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProhvatApp.Application.Sos.DTOs;

namespace ProhvatApp.Application.Common.Interfaces;

public interface IRealtimeNotificationService
{
    Task SendNotificationAsync(Guid userId, string title, string message, string? url = null, Guid? notificationId = null);
    Task BroadcastSosAlertAsync(SosSignalDto signal, IEnumerable<Guid>? urgentTargetUserIds = null);
    Task BroadcastSosResolvedAsync(Guid sosId, Guid userId);
}
