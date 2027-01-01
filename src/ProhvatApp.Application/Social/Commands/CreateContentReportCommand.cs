using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Social.Commands;

public record CreateContentReportCommand(
    Guid ReporterUserId,
    ContentReportTargetType TargetType,
    Guid TargetId,
    string Reason,
    string? Details = null) : IRequest<Guid>;

public class CreateContentReportCommandHandler : IRequestHandler<CreateContentReportCommand, Guid>
{
    private readonly IApplicationDbContext _context;

    public CreateContentReportCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Guid> Handle(CreateContentReportCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("Укажите причину жалобы.");

        if (request.TargetId == Guid.Empty)
            throw new ArgumentException("Не указан объект жалобы.");

        if (request.TargetType == ContentReportTargetType.User && request.TargetId == request.ReporterUserId)
            throw new ArgumentException("Нельзя пожаловаться на самого себя.");

        var report = new ContentReport
        {
            Id = Guid.NewGuid(),
            ReporterUserId = request.ReporterUserId,
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            Reason = request.Reason.Trim(),
            Details = string.IsNullOrWhiteSpace(request.Details) ? null : request.Details.Trim(),
            CreatedAt = DateTime.UtcNow,
            IsResolved = false
        };

        _context.ContentReports.Add(report);
        await _context.SaveChangesAsync(cancellationToken);

        return report.Id;
    }
}
