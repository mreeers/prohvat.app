using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Profile.Commands;

namespace ProhvatApp.Application.Profile.Queries;

public record GetPrivacyZoneQuery(Guid UserId) : IRequest<PrivacyZoneDto>;

public class GetPrivacyZoneQueryHandler : IRequestHandler<GetPrivacyZoneQuery, PrivacyZoneDto>
{
    private readonly IApplicationDbContext _context;

    public GetPrivacyZoneQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PrivacyZoneDto> Handle(GetPrivacyZoneQuery request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user == null)
            throw new KeyNotFoundException("Пользователь не найден.");

        return new PrivacyZoneDto
        {
            Latitude = user.HomePrivacyLat,
            Longitude = user.HomePrivacyLng,
            RadiusMeters = user.HomePrivacyRadiusMeters
        };
    }
}
