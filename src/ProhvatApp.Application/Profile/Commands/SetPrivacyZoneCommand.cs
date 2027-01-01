using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Profile.Commands;

public class PrivacyZoneDto
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public int RadiusMeters { get; set; }
}

public record SetPrivacyZoneCommand(Guid UserId, double? Latitude, double? Longitude, int RadiusMeters) : IRequest<PrivacyZoneDto>;

public class SetPrivacyZoneCommandHandler : IRequestHandler<SetPrivacyZoneCommand, PrivacyZoneDto>
{
    private readonly IApplicationDbContext _context;

    public SetPrivacyZoneCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PrivacyZoneDto> Handle(SetPrivacyZoneCommand request, CancellationToken cancellationToken)
    {
        if (request.RadiusMeters < 0)
            throw new ArgumentException("Радиус домашней зоны не может быть отрицательным.");

        if (request.RadiusMeters > 0 &&
            (request.RadiusMeters < HomePrivacyHelper.MinRadiusMeters || request.RadiusMeters > HomePrivacyHelper.MaxRadiusMeters))
        {
            throw new ArgumentException("Радиус домашней зоны должен быть от 500 до 5000 метров или 0 для отключения.");
        }

        if (request.RadiusMeters > 0)
        {
            if (!request.Latitude.HasValue || !request.Longitude.HasValue ||
                request.Latitude.Value < -90 || request.Latitude.Value > 90 ||
                request.Longitude.Value < -180 || request.Longitude.Value > 180)
            {
                throw new ArgumentException("Укажите корректные координаты домашней зоны.");
            }
        }

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user == null)
            throw new KeyNotFoundException("Пользователь не найден.");

        if (request.RadiusMeters == 0)
        {
            user.HomePrivacyRadiusMeters = 0;
            user.HomePrivacyLat = null;
            user.HomePrivacyLng = null;
        }
        else
        {
            user.HomePrivacyLat = request.Latitude;
            user.HomePrivacyLng = request.Longitude;
            user.HomePrivacyRadiusMeters = request.RadiusMeters;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new PrivacyZoneDto
        {
            Latitude = user.HomePrivacyLat,
            Longitude = user.HomePrivacyLng,
            RadiusMeters = user.HomePrivacyRadiusMeters
        };
    }
}
