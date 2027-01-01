using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Spots.Commands;

public record DeleteSpotCommand(Guid SpotId, Guid UserId) : IRequest<bool>;

public class DeleteSpotCommandHandler : IRequestHandler<DeleteSpotCommand, bool>
{
    private readonly IApplicationDbContext _context;

    public DeleteSpotCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteSpotCommand request, CancellationToken cancellationToken)
    {
        var spot = await _context.Spots
            .FirstOrDefaultAsync(s => s.Id == request.SpotId, cancellationToken);

        if (spot == null)
            throw new KeyNotFoundException("Спот не найден.");

        if (spot.CreatorId != request.UserId)
            throw new UnauthorizedAccessException("Только автор может удалить спот.");

        var comments = await _context.Comments
            .Where(c => c.TargetType == TargetType.Spot && c.TargetId == request.SpotId)
            .ToListAsync(cancellationToken);
        if (comments.Count > 0)
            _context.Comments.RemoveRange(comments);

        var likes = await _context.Likes
            .Where(l => l.TargetType == TargetType.Spot && l.TargetId == request.SpotId)
            .ToListAsync(cancellationToken);
        if (likes.Count > 0)
            _context.Likes.RemoveRange(likes);

        _context.Spots.Remove(spot);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
