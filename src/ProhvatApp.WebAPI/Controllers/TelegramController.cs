using System;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TelegramController : ControllerBase
{
    private readonly ITelegramBotService _telegramBotService;
    private readonly ITelegramUpdateHandler _updateHandler;
    private readonly IApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public TelegramController(
        ITelegramBotService telegramBotService,
        ITelegramUpdateHandler updateHandler,
        IApplicationDbContext context,
        IConfiguration configuration)
    {
        _telegramBotService = telegramBotService;
        _updateHandler = updateHandler;
        _context = context;
        _configuration = configuration;
    }

    [HttpPost("webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook([FromBody] JsonElement update, CancellationToken cancellationToken)
    {
        if (!_telegramBotService.IsConfigured)
        {
            return StatusCode(503, new { Error = "Telegram bot is not configured." });
        }

        var configuredSecret = (_configuration["Telegram:WebhookSecret"] ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(configuredSecret))
        {
            return StatusCode(503, new { Error = "Telegram webhook secret is not configured." });
        }

        var providedSecret = Request.Headers["X-Telegram-Bot-Api-Secret-Token"].ToString();
        if (!string.Equals(configuredSecret, providedSecret, StringComparison.Ordinal))
        {
            return Unauthorized();
        }

        await _updateHandler.HandleUpdateAsync(update, cancellationToken);
        return Ok();
    }

    [HttpPut("notifications")]
    [Authorize]
    public async Task<IActionResult> SetNotifications([FromBody] TelegramNotificationsRequest request, CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null)
            return NotFound();

        user.TelegramNotificationsEnabled = request.Enabled;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new { Enabled = user.TelegramNotificationsEnabled });
    }
}

public class TelegramNotificationsRequest
{
    public bool Enabled { get; set; }
}
