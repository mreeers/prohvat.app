using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Rides.Commands;

public record CreateRideCommand(
    Guid OrganizerId,
    string Title,
    string Description,
    Guid TargetCategoryId,
    DateTime EventDate,
    ComplexityType Complexity,
    SeasonType Season,
    double Latitude,
    double Longitude,
    Guid? CityId,
    int MaxMembers = 10,
    string? GpxTrackPath = null) : IRequest<Guid>;

public class CreateRideCommandHandler : IRequestHandler<CreateRideCommand, Guid>
{
    private const double NearbyRadiusMeters = 30_000;
    private const int MaxNearbyNotifications = 100;

    private readonly IApplicationDbContext _context;
    private readonly IRealtimeNotificationService? _realtimeNotifications;
    private readonly IAchievementEvaluator? _achievementEvaluator;
    private readonly ICacheService? _cache;

    public CreateRideCommandHandler(
        IApplicationDbContext context,
        IRealtimeNotificationService? realtimeNotifications = null,
        IAchievementEvaluator? achievementEvaluator = null,
        ICacheService? cache = null)
    {
        _context = context;
        _realtimeNotifications = realtimeNotifications;
        _achievementEvaluator = achievementEvaluator;
        _cache = cache;
    }

    public async Task<Guid> Handle(CreateRideCommand request, CancellationToken cancellationToken)
    {
        var geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var point = geometryFactory.CreatePoint(new Coordinate(request.Longitude, request.Latitude));

        var ride = new Ride
        {
            Id = Guid.NewGuid(),
            OrganizerId = request.OrganizerId,
            Title = request.Title,
            Description = request.Description,
            TargetCategoryId = request.TargetCategoryId,
            EventDate = request.EventDate,
            Complexity = request.Complexity,
            Season = request.Season,
            Type = RideType.Friendly, // For MVP, all are friendly
            MaxMembers = request.MaxMembers,
            StartPoint = point,
            CityId = request.CityId,
            GpxTrackPath = request.GpxTrackPath ?? string.Empty
        };

        _context.Rides.Add(ride);

        // Add organizer as member
        _context.RideMembers.Add(new RideMember
        {
            RideId = ride.Id,
            UserId = request.OrganizerId,
            JoinedAt = DateTime.UtcNow
        });

        // Create Group Conversation for Ride
        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            Type = ProhvatApp.Domain.Enums.ConversationType.RideGroup,
            RideId = ride.Id,
            Title = request.Title,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _context.Conversations.Add(conversation);

        // Add organizer to conversation
        _context.ConversationParticipants.Add(new ConversationParticipant
        {
            ConversationId = conversation.Id,
            UserId = request.OrganizerId,
            JoinedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);

        await RideFeedCache.InvalidateAsync(_cache, cancellationToken);

        await NotifyNearbyRidersAsync(ride, point, cancellationToken);
        await EvaluateRideAchievementAsync(request.OrganizerId, cancellationToken);

        return ride.Id;
    }

    private async Task NotifyNearbyRidersAsync(Ride ride, Point startPoint, CancellationToken cancellationToken)
    {
        if (_realtimeNotifications == null)
            return;

        try
        {
            var cityId = ride.CityId;
            var candidates = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id != ride.OrganizerId &&
                    ((cityId.HasValue && u.CityId == cityId) || u.LastKnownLocation != null))
                .Select(u => new { u.Id, u.CityId, u.LastKnownLocation })
                .ToListAsync(cancellationToken);

            if (candidates.Count == 0)
                return;

            var targets = candidates
                .Select(u =>
                {
                    var cityMatch = cityId.HasValue && u.CityId == cityId;
                    double? distance = null;
                    if (u.LastKnownLocation != null)
                    {
                        distance = HomePrivacyHelper.DistanceMeters(
                            startPoint.Y,
                            startPoint.X,
                            u.LastKnownLocation.Y,
                            u.LastKnownLocation.X);
                    }

                    var nearby = distance.HasValue && distance.Value <= NearbyRadiusMeters;
                    return new { u.Id, Match = cityMatch || nearby, Distance = distance ?? double.MaxValue };
                })
                .Where(x => x.Match)
                .OrderBy(x => x.Distance)
                .Take(MaxNearbyNotifications)
                .ToList();

            if (targets.Count == 0)
                return;

            var title = "🏍️ Новая покатушка рядом";
            var message = $"{ride.Title} — старт {ride.EventDate:dd.MM в HH:mm}. Присоединяйтесь!";
            var link = $"/?rideId={ride.Id}";

            var notificationIds = new Dictionary<Guid, Guid>();
            foreach (var target in targets)
            {
                var notificationId = Guid.NewGuid();
                notificationIds[target.Id] = notificationId;
                _context.Notifications.Add(new Notification
                {
                    Id = notificationId,
                    UserId = target.Id,
                    Message = $"{title}: {message}",
                    Link = link,
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync(cancellationToken);

            foreach (var target in targets)
            {
                try
                {
                    await _realtimeNotifications.SendNotificationAsync(
                        target.Id,
                        title,
                        message,
                        link,
                        notificationIds[target.Id]);
                }
                catch
                {
                    // Delivery failure to one rider must not prevent notifying others or creating the ride.
                }
            }
        }
        catch
        {
            // Notification failures must never break ride creation.
        }
    }

    private async Task EvaluateRideAchievementAsync(Guid organizerId, CancellationToken cancellationToken)
    {
        if (_achievementEvaluator == null)
            return;

        try
        {
            await _achievementEvaluator.EvaluateRideCreatedAsync(organizerId, cancellationToken);
        }
        catch
        {
            // Achievement evaluation must never break ride creation.
        }
    }
}
