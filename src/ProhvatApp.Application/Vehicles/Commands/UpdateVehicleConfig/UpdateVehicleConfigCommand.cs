using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Vehicles.Commands;

public record UpdateVehicleConfigCommand(Guid VehicleId, Guid UserId, string TechnicalConfigJson) : IRequest;

public class UpdateVehicleConfigCommandHandler : IRequestHandler<UpdateVehicleConfigCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IAchievementEvaluator? _achievementEvaluator;

    public UpdateVehicleConfigCommandHandler(IApplicationDbContext context, IAchievementEvaluator? achievementEvaluator = null)
    {
        _context = context;
        _achievementEvaluator = achievementEvaluator;
    }

    public async Task Handle(UpdateVehicleConfigCommand request, CancellationToken cancellationToken)
    {
        var vehicle = await _context.Vehicles.FirstOrDefaultAsync(v => v.Id == request.VehicleId, cancellationToken);
        
        if (vehicle == null)
            throw new KeyNotFoundException("Техника не найдена.");

        if (vehicle.UserId != request.UserId)
            throw new UnauthorizedAccessException("Нельзя редактировать чужую технику.");

        vehicle.TechnicalConfigJson = request.TechnicalConfigJson;
        await _context.SaveChangesAsync(cancellationToken);

        if (_achievementEvaluator != null)
        {
            try { await _achievementEvaluator.EvaluateGarageAsync(request.UserId, cancellationToken); }
            catch { }
        }
    }
}
