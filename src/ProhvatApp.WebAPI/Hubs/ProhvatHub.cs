using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using ProhvatApp.Application.Chat.Commands;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Rides.DTOs;

namespace ProhvatApp.WebAPI.Hubs;

[Authorize]
public class ProhvatHub : Hub
{
    private readonly IMediator _mediator;
    private readonly IRideLiveTracker _liveTracker;
    private readonly IServiceScopeFactory _scopeFactory;

    private static readonly ConcurrentDictionary<Guid, CachedRiderProfile> ProfileCache = new();
    private static readonly ConcurrentDictionary<Guid, DateTime> LastDbLocationUpdate = new();
    private static readonly ConcurrentDictionary<(Guid RideId, Guid UserId), DateTime> RideAccessCache = new();
    private static readonly TimeSpan ProfileCacheTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RideAccessCacheTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DbLocationThrottle = TimeSpan.FromSeconds(30);

    public ProhvatHub(
        IMediator mediator,
        IRideLiveTracker liveTracker,
        IServiceScopeFactory scopeFactory)
    {
        _mediator = mediator;
        _liveTracker = liveTracker;
        _scopeFactory = scopeFactory;
    }

    // --- Chat ---
    public async Task JoinConversation(Guid conversationId)
    {
        var userId = GetCurrentUserId();
        if (!await IsConversationParticipantAsync(conversationId, userId))
            throw new HubException("Нет доступа к этому диалогу.");

        await Groups.AddToGroupAsync(Context.ConnectionId, $"Conversation_{conversationId}");
    }

    public async Task LeaveConversation(Guid conversationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Conversation_{conversationId}");
    }

    public async Task SendMessage(Guid conversationId, string text)
    {
        var userId = GetCurrentUserId();
        if (!await IsConversationParticipantAsync(conversationId, userId))
            throw new HubException("Нет доступа к этому диалогу.");

        var command = new SendChatMessageCommand(conversationId, userId, text);
        var result = await _mediator.Send(command);

        if (result != null)
        {
            await Clients.Group($"Conversation_{conversationId}").SendAsync("ReceiveMessage", result);
        }
    }

    // --- Ride Live Tracking ---
    public async Task<IReadOnlyList<RiderLivePositionDto>> JoinRideTracking(Guid rideId)
    {
        var userId = GetCurrentUserId();
        if (!await IsRideParticipantAsync(rideId, userId))
            throw new HubException("Нет доступа к отслеживанию этой покатушки.");

        await Groups.AddToGroupAsync(Context.ConnectionId, $"RideLive_{rideId}");
        return _liveTracker.GetActivePositions(rideId);
    }

    public async Task LeaveRideTracking(Guid rideId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"RideLive_{rideId}");

        var userIdStr = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(userIdStr, out var userId) && _liveTracker.RemoveRider(rideId, userId))
        {
            await Clients.Group($"RideLive_{rideId}").SendAsync("RideMemberStoppedTracking", new
            {
                RideId = rideId,
                UserId = userId
            });
        }
    }

    public Task SendRideLocationBasic(Guid rideId, double latitude, double longitude)
    {
        return SendRideLocation(rideId, latitude, longitude, null, null, null);
    }

    public async Task SendRideLocation(
        Guid rideId,
        double latitude,
        double longitude,
        double? speedKmh,
        double? heading,
        double? accuracy)
    {
        if (latitude < -90 || latitude > 90 || longitude < -180 || longitude > 180)
            return;

        var userId = GetCurrentUserId();
        if (!await IsRideParticipantAsync(rideId, userId))
            throw new HubException("Нет доступа к отправке геолокации в эту покатушку.");

        var profile = await GetOrLoadRiderProfileAsync(userId);
        var now = DateTime.UtcNow;

        var dto = new RiderLivePositionDto
        {
            RideId = rideId,
            UserId = userId,
            Username = profile.Username,
            UserFullName = profile.Name,
            AvatarUrl = profile.AvatarUrl,
            VehicleName = profile.VehicleName,
            Latitude = latitude,
            Longitude = longitude,
            SpeedKmh = speedKmh,
            Heading = heading,
            Accuracy = accuracy,
            UpdatedAt = now
        };

        _liveTracker.UpdatePosition(dto);
        await Clients.Group($"RideLive_{rideId}").SendAsync("ReceiveRideLocation", dto);

        // Throttled PostGIS LastKnownLocation update (every 30s) so 15 km SOS stays accurate while riding
        if (!LastDbLocationUpdate.TryGetValue(userId, out var lastUpdate) || (now - lastUpdate) >= DbLocationThrottle)
        {
            LastDbLocationUpdate[userId] = now;
            await PersistLastKnownLocationAsync(userId, latitude, longitude, now);
        }
    }

    private Guid GetCurrentUserId()
    {
        var userIdStr = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            throw new HubException("Unauthorized");
        return userId;
    }

    private async Task<bool> IsConversationParticipantAsync(Guid conversationId, Guid userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        return await context.ConversationParticipants
            .AsNoTracking()
            .AnyAsync(p => p.ConversationId == conversationId && p.UserId == userId);
    }

    private async Task<bool> IsRideParticipantAsync(Guid rideId, Guid userId)
    {
        var now = DateTime.UtcNow;
        var cacheKey = (rideId, userId);
        if (RideAccessCache.TryGetValue(cacheKey, out var cachedAt) && (now - cachedAt) < RideAccessCacheTtl)
        {
            return true;
        }

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        var hasAccess = await context.Rides
            .AsNoTracking()
            .AnyAsync(r => r.Id == rideId && (r.OrganizerId == userId || r.Members.Any(m => m.UserId == userId)));

        if (hasAccess)
        {
            RideAccessCache[cacheKey] = now;
        }

        return hasAccess;
    }

    private async Task<CachedRiderProfile> GetOrLoadRiderProfileAsync(Guid userId)
    {
        var now = DateTime.UtcNow;
        if (ProfileCache.TryGetValue(userId, out var cached) && (now - cached.CachedAt) < ProfileCacheTtl)
        {
            return cached;
        }

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        var user = await context.Users
            .AsNoTracking()
            .Include(u => u.Vehicles)
            .FirstOrDefaultAsync(u => u.Id == userId);

        var primaryVehicle = user?.Vehicles.FirstOrDefault();
        var profile = new CachedRiderProfile(
            Username: user?.Username ?? user?.Name ?? "rider",
            Name: user?.Name ?? "Райдер",
            AvatarUrl: user?.AvatarUrl,
            VehicleName: primaryVehicle != null ? $"{primaryVehicle.Brand} {primaryVehicle.Model}" : null,
            CachedAt: now
        );

        ProfileCache[userId] = profile;
        return profile;
    }

    private async Task PersistLastKnownLocationAsync(Guid userId, double latitude, double longitude, DateTime timestamp)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return;

        var geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        user.LastKnownLocation = geometryFactory.CreatePoint(new Coordinate(longitude, latitude));
        user.LocationUpdatedAt = timestamp;
        await context.SaveChangesAsync(System.Threading.CancellationToken.None);
    }

    private record CachedRiderProfile(
        string Username,
        string Name,
        string? AvatarUrl,
        string? VehicleName,
        DateTime CachedAt);
}
