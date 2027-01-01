using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Rides.Commands;

public record DeleteRideCommand(Guid RideId, Guid UserId) : IRequest<bool>;

public class DeleteRideCommandHandler : IRequestHandler<DeleteRideCommand, bool>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService? _cache;

    public DeleteRideCommandHandler(IApplicationDbContext context, ICacheService? cache = null)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<bool> Handle(DeleteRideCommand request, CancellationToken cancellationToken)
    {
        var ride = await _context.Rides
            .FirstOrDefaultAsync(r => r.Id == request.RideId, cancellationToken);

        if (ride == null)
            throw new KeyNotFoundException("Покатушка не найдена.");

        if (ride.OrganizerId != request.UserId)
            throw new UnauthorizedAccessException("Только организатор может удалить покатушку.");

        var members = await _context.RideMembers
            .Where(m => m.RideId == request.RideId)
            .ToListAsync(cancellationToken);
        if (members.Count > 0)
            _context.RideMembers.RemoveRange(members);

        var invites = await _context.RideInvites
            .Where(i => i.RideId == request.RideId)
            .ToListAsync(cancellationToken);
        if (invites.Count > 0)
            _context.RideInvites.RemoveRange(invites);

        var reviews = await _context.RideReviews
            .Where(r => r.RideId == request.RideId)
            .ToListAsync(cancellationToken);
        if (reviews.Count > 0)
            _context.RideReviews.RemoveRange(reviews);

        var conversations = await _context.Conversations
            .Where(c => c.RideId == request.RideId)
            .ToListAsync(cancellationToken);
        foreach (var conversation in conversations)
        {
            var messages = await _context.ChatMessages
                .Where(m => m.ConversationId == conversation.Id)
                .ToListAsync(cancellationToken);
            if (messages.Count > 0)
                _context.ChatMessages.RemoveRange(messages);

            var participants = await _context.ConversationParticipants
                .Where(p => p.ConversationId == conversation.Id)
                .ToListAsync(cancellationToken);
            if (participants.Count > 0)
                _context.ConversationParticipants.RemoveRange(participants);

            _context.Conversations.Remove(conversation);
        }

        var comments = await _context.Comments
            .Where(c => c.TargetType == TargetType.Ride && c.TargetId == request.RideId)
            .ToListAsync(cancellationToken);
        if (comments.Count > 0)
            _context.Comments.RemoveRange(comments);

        var likes = await _context.Likes
            .Where(l => l.TargetType == TargetType.Ride && l.TargetId == request.RideId)
            .ToListAsync(cancellationToken);
        if (likes.Count > 0)
            _context.Likes.RemoveRange(likes);

        _context.Rides.Remove(ride);
        await _context.SaveChangesAsync(cancellationToken);
        await RideFeedCache.InvalidateAsync(_cache, cancellationToken);
        return true;
    }
}
