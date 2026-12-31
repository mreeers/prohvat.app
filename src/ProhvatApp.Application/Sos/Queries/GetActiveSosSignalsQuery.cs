using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Sos.DTOs;

namespace ProhvatApp.Application.Sos.Queries;

public record GetActiveSosSignalsQuery : IRequest<List<SosSignalDto>>;

public class GetActiveSosSignalsQueryHandler : IRequestHandler<GetActiveSosSignalsQuery, List<SosSignalDto>>
{
    private readonly IApplicationDbContext _context;

    public GetActiveSosSignalsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<SosSignalDto>> Handle(GetActiveSosSignalsQuery request, CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddHours(-24);

        var signals = await _context.SosSignals
            .AsNoTracking()
            .Include(s => s.User)
            .Where(s => s.IsActive && s.CreatedAt >= cutoff)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(cancellationToken);

        return signals.Select(s => new SosSignalDto
        {
            Id = s.Id,
            UserId = s.UserId,
            Username = s.User?.Username ?? s.User?.Name ?? "rider",
            UserFullName = s.User?.Name ?? "Райдер",
            AvatarUrl = s.User?.AvatarUrl,
            Latitude = s.Location.Y,
            Longitude = s.Location.X,
            ProblemCode = SosProblemCodes.Normalize(s.ProblemCode),
            ProblemLabel = SosProblemCodes.GetLabel(s.ProblemCode),
            Message = s.Message,
            Source = s.Source,
            RideId = s.RideId,
            IsActive = s.IsActive,
            CreatedAt = s.CreatedAt,
            ResolvedAt = s.ResolvedAt
        }).ToList();
    }
}
