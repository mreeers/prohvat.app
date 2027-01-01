using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Social.Commands;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/social")]
[Authorize]
public class SocialController : ControllerBase
{
    private readonly IApplicationDbContext _context;
    private readonly IMediator _mediator;
    private readonly ITelegramBotService _telegramBotService;
    private readonly IConfiguration _configuration;

    public SocialController(
        IApplicationDbContext context,
        IMediator mediator,
        ITelegramBotService telegramBotService,
        IConfiguration configuration)
    {
        _context = context;
        _mediator = mediator;
        _telegramBotService = telegramBotService;
        _configuration = configuration;
    }

    [HttpPost("reports")]
    [EnableRateLimiting("write")]
    public async Task<IActionResult> CreateReport([FromBody] CreateReportRequest request, CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        if (!Enum.TryParse<ContentReportTargetType>(request.TargetType, true, out var targetType))
            return BadRequest(new { Error = "Некорректный тип объекта жалобы. Доступно: User, Ride, Spot, Comment." });

        try
        {
            var reportId = await _mediator.Send(
                new CreateContentReportCommand(userId, targetType, request.TargetId, request.Reason, request.Details),
                cancellationToken);

            var adminChatIdRaw = _configuration["Telegram:AdminChatId"];
            if (_telegramBotService.IsConfigured &&
                !string.IsNullOrWhiteSpace(adminChatIdRaw) &&
                long.TryParse(adminChatIdRaw.Trim(), out var adminChatId))
            {
                var details = string.IsNullOrWhiteSpace(request.Details) ? string.Empty : $"\n{request.Details.Trim()}";
                var text =
                    $"🚩 Новая жалоба #{reportId:N}\n" +
                    $"Тип: {targetType}\n" +
                    $"Объект: {request.TargetId}\n" +
                    $"Причина: {request.Reason.Trim()}{details}";
                await _telegramBotService.SendMessageAsync(adminChatId, text, cancellationToken: cancellationToken);
            }

            return Ok(new { Id = reportId });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> GetNotifications(CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var notifications = await _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(30)
            .Select(n => new
            {
                n.Id,
                n.Message,
                n.Link,
                n.IsRead,
                n.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(notifications);
    }

    [HttpPut("notifications/{id}/read")]
    public async Task<IActionResult> MarkNotificationRead(Guid id, CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);

        if (notification == null)
            return NotFound();

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return Ok(new { Id = notification.Id, IsRead = notification.IsRead });
    }
}

public class CreateReportRequest
{
    public string TargetType { get; set; } = string.Empty;
    public Guid TargetId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Details { get; set; }
}
