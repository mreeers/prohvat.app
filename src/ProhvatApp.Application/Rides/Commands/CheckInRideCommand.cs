using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Rides.Commands;

public record CheckInRideCommand(Guid RideId, Guid UserId, RideCheckInStatus Status) : IRequest<RideCheckInResult>;

public record RideCheckInResult(Guid RideId, Guid UserId, string Status, DateTime? CheckedInAt);

public class CheckInRideCommandHandler : IRequestHandler<CheckInRideCommand, RideCheckInResult>
{
    private readonly IApplicationDbContext _context;

    public CheckInRideCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<RideCheckInResult> Handle(CheckInRideCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(typeof(RideCheckInStatus), request.Status))
            throw new ArgumentException("Некорректный статус чек-ина.");

        var ride = await _context.Rides
            .FirstOrDefaultAsync(r => r.Id == request.RideId, cancellationToken);

        if (ride == null)
            throw new KeyNotFoundException("Покатушка не найдена.");

        var membership = await _context.RideMembers
            .FirstOrDefaultAsync(m => m.RideId == request.RideId && m.UserId == request.UserId, cancellationToken);

        if (membership == null)
        {
            if (ride.OrganizerId != request.UserId)
                throw new UnauthorizedAccessException("Только участники покатушки могут отметиться на точке сбора.");

            membership = new RideMember
            {
                RideId = request.RideId,
                UserId = request.UserId,
                Status = MemberStatus.Approved,
                JoinedAt = DateTime.UtcNow
            };
            _context.RideMembers.Add(membership);
        }

        membership.CheckInStatus = request.Status;
        membership.CheckedInAt = request.Status == RideCheckInStatus.None ? null : DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new RideCheckInResult(
            request.RideId,
            request.UserId,
            membership.CheckInStatus.ToString(),
            membership.CheckedInAt);
    }
}
