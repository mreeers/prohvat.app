using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ProhvatApp.Application.Profile.Queries;

public class ActiveRiderDto
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? VehicleName { get; set; }
    public string? VehicleCategoryName { get; set; }
    public DateTime LocationUpdatedAt { get; set; }
    public bool IsLookingForCompany { get; set; }
    public string? LookingForCompanyNote { get; set; }
    public DateTime? LookingForCompanySince { get; set; }
}

public class GetActiveRidersQuery : IRequest<List<ActiveRiderDto>>
{
}

public class GetActiveRidersQueryHandler : IRequestHandler<GetActiveRidersQuery, List<ActiveRiderDto>>
{
    private readonly IApplicationDbContext _context;

    public GetActiveRidersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<ActiveRiderDto>> Handle(GetActiveRidersQuery request, CancellationToken cancellationToken)
    {
        var locationCutoff = DateTime.UtcNow.AddHours(-1);
        var companyCutoff = DateTime.UtcNow.AddHours(-4);

        var activeUsers = await _context.Users
            .AsNoTracking()
            .Include(u => u.Vehicles)
            .ThenInclude(v => v.Category)
            .Where(u => u.LastKnownLocation != null &&
                        ((u.IsVisibleOnMap && u.LocationUpdatedAt != null && u.LocationUpdatedAt > locationCutoff) ||
                         (u.IsLookingForCompany && u.LookingForCompanySince != null && u.LookingForCompanySince > companyCutoff)))
            .ToListAsync(cancellationToken);

        return activeUsers
            .Select(u =>
            {
                var primaryVehicle = u.Vehicles.FirstOrDefault();
                var activelyLooking = u.IsLookingForCompany &&
                                      u.LookingForCompanySince.HasValue &&
                                      u.LookingForCompanySince.Value > companyCutoff;
                var rawLat = u.LastKnownLocation!.Y; // NetTopologySuite: Y is Latitude
                var rawLng = u.LastKnownLocation!.X; // NetTopologySuite: X is Longitude
                var masked = HomePrivacyHelper.ApplyHomePrivacy(
                    rawLat,
                    rawLng,
                    u.HomePrivacyLat,
                    u.HomePrivacyLng,
                    u.HomePrivacyRadiusMeters,
                    u.Id);

                return new ActiveRiderDto
                {
                    UserId = u.Id,
                    Username = u.Username ?? u.Name,
                    AvatarUrl = u.AvatarUrl,
                    Latitude = masked.Latitude,
                    Longitude = masked.Longitude,
                    LocationUpdatedAt = u.LocationUpdatedAt ?? u.LookingForCompanySince ?? DateTime.UtcNow,
                    VehicleName = primaryVehicle != null ? $"{primaryVehicle.Brand} {primaryVehicle.Model}" : null,
                    VehicleCategoryName = primaryVehicle?.Category?.Name,
                    IsLookingForCompany = activelyLooking,
                    LookingForCompanyNote = activelyLooking ? u.LookingForCompanyNote : null,
                    LookingForCompanySince = activelyLooking ? u.LookingForCompanySince : null
                };
            })
            .OrderByDescending(r => r.IsLookingForCompany)
            .ThenByDescending(r => r.LocationUpdatedAt)
            .ToList();
    }
}
