using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Sos.DTOs;

namespace ProhvatApp.Application.Sos.Commands;

public record ProcessIncomingSmsSosCommand(string RawText, string? SenderPhone = null) : IRequest<SosSignalDto>;

public class ProcessIncomingSmsSosCommandHandler : IRequestHandler<ProcessIncomingSmsSosCommand, SosSignalDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IMediator _mediator;

    public ProcessIncomingSmsSosCommandHandler(IApplicationDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<SosSignalDto> Handle(ProcessIncomingSmsSosCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RawText))
            throw new ArgumentException("Пустой текст SMS.");

        var trimmed = request.RawText.Trim();
        var parts = trimmed.Split('_', 6, StringSplitOptions.TrimEntries);

        if (parts.Length < 5 || !string.Equals(parts[0], "SOS", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Неверный формат SMS. Ожидается: SOS_<UserId>_<Lat>_<Lng>_<ProblemCode>");

        if (!Guid.TryParse(parts[1], out var userId))
            throw new ArgumentException($"Некорректный идентификатор пользователя: {parts[1]}");

        var latText = parts[2].Replace(',', '.');
        var lngText = parts[3].Replace(',', '.');

        if (!double.TryParse(latText, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) || lat < -90 || lat > 90)
            throw new ArgumentException($"Некорректная широта: {parts[2]}");

        if (!double.TryParse(lngText, NumberStyles.Float, CultureInfo.InvariantCulture, out var lng) || lng < -180 || lng > 180)
            throw new ArgumentException($"Некорректная долгота: {parts[3]}");

        var rawCodePart = parts[4];
        string rawCode;
        string? extraComment = parts.Length >= 6 && !string.IsNullOrWhiteSpace(parts[5]) ? parts[5].Trim() : null;

        // Handle "SOS_<id>_<lat>_<lng>_<CODE> <extra comment>"
        var spaceIdx = rawCodePart.IndexOf(' ');
        if (spaceIdx > 0)
        {
            rawCode = rawCodePart[..spaceIdx].Trim();
            var tail = rawCodePart[(spaceIdx + 1)..].Trim();
            if (!string.IsNullOrWhiteSpace(tail))
                extraComment = string.IsNullOrWhiteSpace(extraComment) ? tail : $"{tail} {extraComment}";
        }
        else
        {
            rawCode = rawCodePart.Trim();
        }

        var problemCode = SosProblemCodes.Normalize(rawCode);
        var problemLabel = SosProblemCodes.GetLabel(problemCode);

        var userExists = await _context.Users.AnyAsync(u => u.Id == userId, cancellationToken);
        if (!userExists)
            throw new KeyNotFoundException($"Пользователь с ID {userId} не найден.");

        var phoneSuffix = string.IsNullOrWhiteSpace(request.SenderPhone) ? string.Empty : $" (тел: {request.SenderPhone.Trim()})";
        var message = string.IsNullOrWhiteSpace(extraComment)
            ? $"[Офлайн SMS] {problemLabel}{phoneSuffix}"
            : $"[Офлайн SMS] {extraComment}{phoneSuffix}";

        var command = new CreateSosSignalCommand(
            userId,
            lat,
            lng,
            message,
            problemCode,
            RideId: null,
            Source: "SMS");

        return await _mediator.Send(command, cancellationToken);
    }
}
