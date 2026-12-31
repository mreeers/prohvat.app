using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Sos.Commands;

public record ResolveSosSignalCommand(Guid SosId, Guid UserId) : IRequest<bool>;

public class ResolveSosSignalCommandHandler : IRequestHandler<ResolveSosSignalCommand, bool>
{
    private readonly IApplicationDbContext _context;
    private readonly IRealtimeNotificationService _notificationService;

    public ResolveSosSignalCommandHandler(IApplicationDbContext context, IRealtimeNotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    public async Task<bool> Handle(ResolveSosSignalCommand request, CancellationToken cancellationToken)
    {
        var sos = await _context.SosSignals
            .FirstOrDefaultAsync(s => s.Id == request.SosId && s.IsActive, cancellationToken);

        if (sos == null || sos.UserId != request.UserId)
            return false;

        sos.IsActive = false;
        sos.ResolvedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        await _notificationService.BroadcastSosResolvedAsync(sos.Id, request.UserId);

        return true;
    }
}
