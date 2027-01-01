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
using ProhvatApp.Application.Profile.Commands;

namespace ProhvatApp.Application.Profile.Queries;

public record GetNearbyLookingForCompanyQuery(
    Guid CurrentUserId,
    double? Latitude = null,
    double? Longitude = null,
    double RadiusKm = 25.0) : IRequest<List<NearbyCompanyRiderDto>>;

public class GetNearbyLookingForCompanyQueryHandler : IRequestHandler<GetNearbyLookingForCompanyQuery, List<NearbyCompanyRiderDto>>
{
    private readonly IApplicationDbContext _context;

    public GetNearbyLookingForCompanyQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<NearbyCompanyRiderDto>> Handle(GetNearbyLookingForCompanyQuery request, CancellationToken cancellationToken)
    {
        Point? origin = null;
        if (request.Latitude.HasValue && request.Longitude.HasValue &&
            request.Latitude.Value >= -90 && request.Latitude.Value <= 90 &&
            request.Longitude.Value >= -180 && request.Longitude.Value <= 180)
        {
            var gf = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
            origin = gf.CreatePoint(new Coordinate(request.Longitude.Value, request.Latitude.Value));
        }
        else
        {
            var currentUser = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
            origin = currentUser?.LastKnownLocation;
        }

        if (origin == null)
        {
            return new List<NearbyCompanyRiderDto>();
        }

        var radiusKm = Math.Clamp(request.RadiusKm, 1.0, 100.0);
        var radiusMeters = radiusKm * 1000.0;
        var companyCutoff = DateTime.UtcNow.AddHours(-4);

        var candidates = await _context.Users
            .AsNoTracking()
            .Include(u => u.Vehicles)
            .ThenInclude(v => v.Category)
            .Where(u => u.Id != request.CurrentUserId &&
                        u.IsLookingForCompany &&
                        u.LookingForCompanySince != null &&
                        u.LookingForCompanySince > companyCutoff &&
                        u.LastKnownLocation != null &&
                        u.LastKnownLocation.IsWithinDistance(origin, radiusMeters))
            .ToListAsync(cancellationToken);

        return candidates
            .Select(u =>
            {
                var masked = HomePrivacyHelper.ApplyHomePrivacy(
                    u.LastKnownLocation!.Y,
                    u.LastKnownLocation!.X,
                    u.HomePrivacyLat,
                    u.HomePrivacyLng,
                    u.HomePrivacyRadiusMeters,
                    u.Id);

                var distKm = SetLookingForCompanyCommandHandler.CalculateDistanceKm(
                    origin.Y, origin.X,
                    masked.Latitude, masked.Longitude);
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
                    Latitude = masked.Latitude,
                    Longitude = masked.Longitude,
                    DistanceKm = distKm,
                    Since = u.LookingForCompanySince!.Value
                };
            })
            .Where(r => r.DistanceKm <= radiusKm)
            .OrderBy(r => r.DistanceKm)
            .ToList();
    }
}
