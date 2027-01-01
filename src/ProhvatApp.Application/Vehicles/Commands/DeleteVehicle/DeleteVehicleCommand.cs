using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Vehicles.Commands;

public record DeleteVehicleCommand(Guid VehicleId, Guid UserId) : IRequest<bool>;

public class DeleteVehicleCommandHandler : IRequestHandler<DeleteVehicleCommand, bool>
{
    private readonly IApplicationDbContext _context;
    private readonly IVehicleLogRepository _vehicleLogRepository;

    public DeleteVehicleCommandHandler(IApplicationDbContext context, IVehicleLogRepository vehicleLogRepository)
    {
        _context = context;
        _vehicleLogRepository = vehicleLogRepository;
    }

    public async Task<bool> Handle(DeleteVehicleCommand request, CancellationToken cancellationToken)
    {
        var vehicle = await _context.Vehicles
            .FirstOrDefaultAsync(v => v.Id == request.VehicleId, cancellationToken);

        if (vehicle == null)
            throw new KeyNotFoundException("Техника не найдена.");

        if (vehicle.UserId != request.UserId)
            throw new UnauthorizedAccessException("Только владелец может удалить технику.");

        var comments = await _context.Comments
            .Where(c => c.TargetType == TargetType.Vehicle && c.TargetId == request.VehicleId)
            .ToListAsync(cancellationToken);
        if (comments.Count > 0)
            _context.Comments.RemoveRange(comments);

        var likes = await _context.Likes
            .Where(l => l.TargetType == TargetType.Vehicle && l.TargetId == request.VehicleId)
            .ToListAsync(cancellationToken);
        if (likes.Count > 0)
            _context.Likes.RemoveRange(likes);

        _context.Vehicles.Remove(vehicle);
        await _context.SaveChangesAsync(cancellationToken);
        await _vehicleLogRepository.DeleteByVehicleIdAsync(request.VehicleId, cancellationToken);

        return true;
    }
}
