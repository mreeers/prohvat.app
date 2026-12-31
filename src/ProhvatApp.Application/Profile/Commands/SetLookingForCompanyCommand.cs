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
using ProhvatApp.Domain.Entities;

namespace ProhvatApp.Application.Profile.Commands;

public class NearbyCompanyRiderDto
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string? VehicleName { get; set; }
    public string? VehicleCategoryName { get; set; }
    public string? Note { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double DistanceKm { get; set; }
    public DateTime Since { get; set; }
}

public class SetLookingForCompanyResult
{
    public bool IsLookingForCompany { get; set; }
    public string? Note { get; set; }
    public DateTime? Since { get; set; }
    public List<NearbyCompanyRiderDto> NearbyRiders { get; set; } = new();
}

public record SetLookingForCompanyCommand(
    Guid UserId,
    bool IsLookingForCompany,
    string? Note = null,
    double? Latitude = null,
    double? Longitude = null,
    double RadiusKm = 25.0) : IRequest<SetLookingForCompanyResult>;

public class SetLookingForCompanyCommandHandler : IRequestHandler<SetLookingForCompanyCommand, SetLookingForCompanyResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IRealtimeNotificationService _notificationService;

    public SetLookingForCompanyCommandHandler(
        IApplicationDbContext context,
        IRealtimeNotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    public async Task<SetLookingForCompanyResult> Handle(SetLookingForCompanyCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .Include(u => u.Vehicles)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw new KeyNotFoundException("Пользователь не найден.");

        var normalizedNote = string.IsNullOrWhiteSpace(request.Note)
            ? null
            : request.Note.Trim();
        if (normalizedNote != null && normalizedNote.Length > 160)
        {
            normalizedNote = normalizedNote[..160];
        }

        var now = DateTime.UtcNow;
        user.IsLookingForCompany = request.IsLookingForCompany;
        user.LookingForCompanyNote = request.IsLookingForCompany ? normalizedNote : null;
        user.LookingForCompanySince = request.IsLookingForCompany ? now : null;

        if (request.IsLookingForCompany)
        {
            user.IsVisibleOnMap = true;

            if (request.Latitude.HasValue && request.Longitude.HasValue &&
                request.Latitude.Value >= -90 && request.Latitude.Value <= 90 &&
                request.Longitude.Value >= -180 && request.Longitude.Value <= 180)
            {
                var geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
                user.LastKnownLocation = geometryFactory.CreatePoint(new Coordinate(request.Longitude.Value, request.Latitude.Value));
                user.LocationUpdatedAt = now;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        var nearbyMatches = new List<NearbyCompanyRiderDto>();

        if (request.IsLookingForCompany && user.LastKnownLocation != null)
        {
            var radiusKm = Math.Clamp(request.RadiusKm, 1.0, 100.0);
            var radiusMeters = radiusKm * 1000.0;
            var companyCutoff = now.AddHours(-4);
            var origin = user.LastKnownLocation;

            var candidates = await _context.Users
                .AsNoTracking()
                .Include(u => u.Vehicles)
                .ThenInclude(v => v.Category)
                .Where(u => u.Id != user.Id &&
                            u.IsLookingForCompany &&
                            u.LookingForCompanySince != null &&
                            u.LookingForCompanySince > companyCutoff &&
                            u.LastKnownLocation != null &&
                            u.LastKnownLocation.IsWithinDistance(origin, radiusMeters))
                .ToListAsync(cancellationToken);

            nearbyMatches = candidates
                .Select(u =>
                {
                    var distKm = CalculateDistanceKm(origin.Y, origin.X, u.LastKnownLocation!.Y, u.LastKnownLocation!.X);
                    var primaryVehicle = u.Vehicles.FirstOrDefault();
                    return new NearbyCompanyRiderDto
                    {
                        UserId = u.Id,
                        Username = u.Username ?? u.Name,
                        Name = u.Name,
                        AvatarUrl = u.AvatarUrl,
                        VehicleName = primaryVehicle != null ? $"{primaryVehicle.Brand} {primaryVehicle.Model}" : null,
                        VehicleCategoryName = primaryVehicle?.Category?.Name,
                        Note = u.LookingForCompanyNote,
                        Latitude = u.LastKnownLocation.Y,
                        Longitude = u.LastKnownLocation.X,
                        DistanceKm = distKm,
                        Since = u.LookingForCompanySince!.Value
                    };
                })
                .Where(r => r.DistanceKm <= radiusKm)
                .OrderBy(r => r.DistanceKm)
                .ToList();

            if (nearbyMatches.Count > 0)
            {
                var senderName = user.Username ?? user.Name;
                var latStr = origin.Y.ToString("F6", CultureInfo.InvariantCulture);
                var lngStr = origin.X.ToString("F6", CultureInfo.InvariantCulture);
                var link = $"/?lat={latStr}&lng={lngStr}&zoom=14";
                var toNotify = new List<(Guid UserId, Guid NotifId, string Message)>();

                foreach (var match in nearbyMatches)
                {
                    var distLabel = match.DistanceKm.ToString("F1", CultureInfo.InvariantCulture);
                    var notePart = string.IsNullOrWhiteSpace(user.LookingForCompanyNote) ? string.Empty : $" «{user.LookingForCompanyNote}»";
                    var message = $"🤝 @{senderName} (~{distLabel} км от вас) тоже ищет компанию на покатушку!{notePart}";
                    var notifId = Guid.NewGuid();

                    _context.Notifications.Add(new Notification
                    {
                        Id = notifId,
                        UserId = match.UserId,
                        Message = message,
                        Link = link,
                        IsRead = false,
                        CreatedAt = now
                    });
                    toNotify.Add((match.UserId, notifId, message));
                }

                await _context.SaveChangesAsync(cancellationToken);

                foreach (var item in toNotify)
                {
                    await _notificationService.SendNotificationAsync(item.UserId, "Ищу компанию", item.Message, link, item.NotifId);
                }
            }
        }

        return new SetLookingForCompanyResult
        {
            IsLookingForCompany = user.IsLookingForCompany,
            Note = user.LookingForCompanyNote,
            Since = user.LookingForCompanySince,
            NearbyRiders = nearbyMatches
        };
    }

    internal static double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371.0;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(r * c, 1);
    }
}
