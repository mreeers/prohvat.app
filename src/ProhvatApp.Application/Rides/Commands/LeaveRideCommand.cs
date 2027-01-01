using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Rides.Commands;

public record LeaveRideCommand(Guid RideId, Guid UserId) : IRequest<bool>;

public class LeaveRideCommandHandler : IRequestHandler<LeaveRideCommand, bool>
{
    private readonly IApplicationDbContext _context;

    public LeaveRideCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(LeaveRideCommand request, CancellationToken cancellationToken)
    {
        var ride = await _context.Rides
            .FirstOrDefaultAsync(r => r.Id == request.RideId, cancellationToken);

        if (ride == null)
            throw new KeyNotFoundException("Покатушка не найдена.");

        if (ride.OrganizerId == request.UserId)
            throw new ArgumentException("Организатор не может покинуть собственную покатушку.");

        var member = await _context.RideMembers
            .FirstOrDefaultAsync(rm => rm.RideId == request.RideId && rm.UserId == request.UserId, cancellationToken);

        if (member == null)
            throw new KeyNotFoundException("Вы не являетесь участником этой покатушки.");

        _context.RideMembers.Remove(member);

        var conversation = await _context.Conversations
            .FirstOrDefaultAsync(c => c.RideId == request.RideId, cancellationToken);
        if (conversation != null)
        {
            var participant = await _context.ConversationParticipants
                .FirstOrDefaultAsync(cp => cp.ConversationId == conversation.Id && cp.UserId == request.UserId, cancellationToken);
            if (participant != null)
                _context.ConversationParticipants.Remove(participant);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
