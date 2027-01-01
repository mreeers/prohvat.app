using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Rides.Commands;

public record UpdateRideCommand(
    Guid RideId,
    Guid UserId,
    string Title,
    string Description,
    DateTime EventDate,
    ComplexityType Complexity,
    int MaxMembers
) : IRequest<bool>;

public class UpdateRideCommandHandler : IRequestHandler<UpdateRideCommand, bool>
{
    private readonly IApplicationDbContext _context;

    public UpdateRideCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateRideCommand request, CancellationToken cancellationToken)
    {
        var ride = await _context.Rides
            .FirstOrDefaultAsync(r => r.Id == request.RideId, cancellationToken);

        if (ride == null)
            throw new KeyNotFoundException("Покатушка не найдена.");

        if (ride.OrganizerId != request.UserId)
            throw new UnauthorizedAccessException("Только организатор может редактировать покатушку.");

        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Название покатушки не может быть пустым.");

        if (request.MaxMembers < 1)
            throw new ArgumentException("Лимит участников должен быть не меньше 1.");

        ride.Title = request.Title.Trim();
        ride.Description = request.Description?.Trim() ?? string.Empty;
        ride.EventDate = request.EventDate;
        ride.Complexity = request.Complexity;
        ride.MaxMembers = request.MaxMembers;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
