using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Sos.DTOs;
using ProhvatApp.Domain.Entities;

namespace ProhvatApp.Application.Sos.Commands;

public record CreateSosSignalCommand(
    Guid UserId,
    double Latitude,
    double Longitude,
    string Message,
    string ProblemCode = SosProblemCodes.Other,
    Guid? RideId = null,
    string Source = "App") : IRequest<SosSignalDto>;

public class CreateSosSignalCommandHandler : IRequestHandler<CreateSosSignalCommand, SosSignalDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IRealtimeNotificationService _notificationService;

    public CreateSosSignalCommandHandler(IApplicationDbContext context, IRealtimeNotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    public async Task<SosSignalDto> Handle(CreateSosSignalCommand request, CancellationToken cancellationToken)
    {
        if (request.Latitude < -90 || request.Latitude > 90)
            throw new ArgumentOutOfRangeException(nameof(request.Latitude), "Широта должна быть в диапазоне от -90 до 90.");

        if (request.Longitude < -180 || request.Longitude > 180)
            throw new ArgumentOutOfRangeException(nameof(request.Longitude), "Долгота должна быть в диапазоне от -180 до 180.");

        var sender = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw new KeyNotFoundException("Пользователь не найден.");

        var problemCode = SosProblemCodes.Normalize(request.ProblemCode);
        var problemLabel = SosProblemCodes.GetLabel(problemCode);
        var message = string.IsNullOrWhiteSpace(request.Message) ? problemLabel : request.Message.Trim();
        var source = string.IsNullOrWhiteSpace(request.Source) ? "App" : request.Source.Trim();

        var geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var location = geometryFactory.CreatePoint(new Coordinate(request.Longitude, request.Latitude));

        // Keep sender location fresh
        sender.LastKnownLocation = location;
        sender.LocationUpdatedAt = DateTime.UtcNow;

        var sos = new SosSignal
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            RideId = request.RideId,
            Location = location,
            ProblemCode = problemCode,
            Message = message,
            Source = source,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.SosSignals.Add(sos);
        await _context.SaveChangesAsync(cancellationToken);

        // Find users within 15 km (geography SRID 4326 => meters)
        var nearbyUserIds = await _context.Users
            .Where(u => u.Id != request.UserId && u.LastKnownLocation != null && u.LastKnownLocation.IsWithinDistance(location, 15000))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        var targetUserIds = new HashSet<Guid>(nearbyUserIds);

        // Also notify all participants/organizer of the active ride if specified
        if (request.RideId.HasValue)
        {
            var ride = await _context.Rides
                .Include(r => r.Members)
                .FirstOrDefaultAsync(r => r.Id == request.RideId.Value, cancellationToken);

            if (ride != null)
            {
                if (ride.OrganizerId != request.UserId)
                    targetUserIds.Add(ride.OrganizerId);

                foreach (var member in ride.Members)
                {
                    if (member.UserId != request.UserId)
                        targetUserIds.Add(member.UserId);
                }
            }
        }

        var senderName = sender.Username ?? sender.Name;
        var latStr = request.Latitude.ToString("F6", CultureInfo.InvariantCulture);
        var lngStr = request.Longitude.ToString("F6", CultureInfo.InvariantCulture);
        var link = $"/?sosId={sos.Id}&lat={latStr}&lng={lngStr}&zoom=15";
        var sourceTag = string.Equals(source, "SMS", StringComparison.OrdinalIgnoreCase) ? " [SMS]" : string.Empty;
        var notifMessage = $"🚨 SOS{sourceTag} от @{senderName} ({problemLabel}): {message}";

        var notificationsToSend = new List<(Guid UserId, Guid NotifId)>();
        foreach (var targetId in targetUserIds)
        {
            var notifId = Guid.NewGuid();
            _context.Notifications.Add(new Notification
            {
                Id = notifId,
                UserId = targetId,
                Message = notifMessage,
                CreatedAt = DateTime.UtcNow,
                IsRead = false,
                Link = link
            });
            notificationsToSend.Add((targetId, notifId));
        }

        if (notificationsToSend.Count > 0)
            await _context.SaveChangesAsync(cancellationToken);

        var dto = new SosSignalDto
        {
            Id = sos.Id,
            UserId = sender.Id,
            Username = sender.Username ?? sender.Name,
            UserFullName = sender.Name,
            AvatarUrl = sender.AvatarUrl,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            ProblemCode = problemCode,
            ProblemLabel = problemLabel,
            Message = message,
            Source = source,
            RideId = request.RideId,
            IsActive = true,
            CreatedAt = sos.CreatedAt,
            ResolvedAt = null
        };

        foreach (var (targetId, notifId) in notificationsToSend)
        {
            await _notificationService.SendNotificationAsync(targetId, "🚨 СИГНАЛ SOS", notifMessage, link, notifId);
        }

        await _notificationService.BroadcastSosAlertAsync(dto, targetUserIds);

        return dto;
    }
}
