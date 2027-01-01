using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProhvatApp.Application.Auth.Commands;
using ProhvatApp.Application.Auth.DTOs;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ITelegramBotService _telegramBotService;

    public AuthController(IMediator mediator, ITelegramBotService telegramBotService)
    {
        _mediator = mediator;
        _telegramBotService = telegramBotService;
    }

    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResultDto>> Register([FromBody] RegisterDto request)
    {
        var command = new RegisterUserCommand(request.Name, request.Email, request.Password);
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResultDto>> Login([FromBody] LoginDto request)
    {
        var command = new LoginUserCommand(request.Email, request.Password);
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("telegram/config")]
    [AllowAnonymous]
    public IActionResult GetTelegramConfig()
    {
        return Ok(new
        {
            Enabled = _telegramBotService.IsConfigured,
            BotUsername = _telegramBotService.BotUsername,
            WebAppUrl = _telegramBotService.WebAppUrl
        });
    }

    [HttpPost("telegram")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResultDto>> TelegramLogin([FromBody] TelegramInitDataRequest request)
    {
        try
        {
            var result = await _mediator.Send(new TelegramAuthCommand(request.InitData));
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(503, new { Error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { Error = ex.Message });
        }
    }

    [HttpPost("telegram/widget")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResultDto>> TelegramWidgetLogin([FromBody] Dictionary<string, JsonElement>? data)
    {
        if (data == null || data.Count == 0)
            return Unauthorized(new { Error = "Пустые данные Telegram Login Widget." });

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in data)
        {
            fields[kv.Key] = kv.Value.ValueKind == JsonValueKind.String
                ? (kv.Value.GetString() ?? string.Empty)
                : kv.Value.GetRawText();
        }

        try
        {
            var result = await _mediator.Send(new TelegramWidgetAuthCommand(fields));
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(503, new { Error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { Error = ex.Message });
        }
    }

    [HttpPut("change-password")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        await _mediator.Send(new ChangePasswordCommand(userId, request.CurrentPassword, request.NewPassword));
        return Ok(new { Message = "Пароль обновлён." });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto request)
    {
        await _mediator.Send(new ForgotPasswordCommand(request.Email ?? string.Empty));
        return Ok(new
        {
            Message = "Если аккаунт с таким email существует, мы отправили инструкцию по сбросу пароля."
        });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto request)
    {
        await _mediator.Send(new ResetPasswordCommand(request.Token ?? string.Empty, request.NewPassword ?? string.Empty));
        return Ok(new { Message = "Пароль успешно изменён. Теперь вы можете войти." });
    }

    [HttpPost("telegram/link")]
    [Authorize]
    public async Task<IActionResult> LinkTelegram([FromBody] TelegramInitDataRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        try
        {
            var tgUsername = await _mediator.Send(new LinkTelegramCommand(userId, request.InitData));
            return Ok(new { Linked = true, TelegramUsername = tgUsername });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { Error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { Error = ex.Message });
        }
    }
}

public class TelegramInitDataRequest
{
    public string InitData { get; set; } = string.Empty;
}
