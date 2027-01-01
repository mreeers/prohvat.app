using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Sos.Commands;
using ProhvatApp.Application.Sos.DTOs;
using ProhvatApp.Application.Sos.Queries;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SosController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IConfiguration _configuration;

    public SosController(IMediator mediator, IConfiguration configuration)
    {
        _mediator = mediator;
        _configuration = configuration;
    }

    [HttpGet("active")]
    [AllowAnonymous]
    public async Task<IActionResult> GetActiveSignals(CancellationToken cancellationToken)
    {
        var signals = await _mediator.Send(new GetActiveSosSignalsQuery(), cancellationToken);
        return Ok(signals);
    }

    [HttpGet("config")]
    [AllowAnonymous]
    public IActionResult GetConfig()
    {
        var phone = _configuration["Sos:SystemPhoneNumber"] ?? "+79000000000";
        return Ok(new { SystemPhoneNumber = phone });
    }

    [HttpPost]
    [EnableRateLimiting("sos")]
    public async Task<IActionResult> CreateSosSignal([FromBody] CreateSosSignalRequest request, CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var command = new CreateSosSignalCommand(
            userId,
            request.Latitude,
            request.Longitude,
            request.Message,
            request.ProblemCode ?? SosProblemCodes.Other,
            request.RideId,
            "App");

        try
        {
            var result = await _mediator.Send(command, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("{id:guid}/resolve")]
    public async Task<IActionResult> ResolveSosSignal(Guid id, CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var resolved = await _mediator.Send(new ResolveSosSignalCommand(id, userId), cancellationToken);
        if (!resolved)
            return NotFound();

        return Ok(new { Resolved = true, Id = id });
    }

    [HttpPost("sms")]
    [AllowAnonymous]
    public async Task<IActionResult> ReceiveSmsWebhook(CancellationToken cancellationToken)
    {
        var configuredSecret = _configuration["Sos:SmsWebhookSecret"];
        var providedSecret = Request.Headers["X-Sos-Webhook-Key"].ToString();
        if (string.IsNullOrWhiteSpace(providedSecret))
            providedSecret = Request.Query["key"].ToString();

        if (string.IsNullOrWhiteSpace(configuredSecret) ||
            !string.Equals(configuredSecret, providedSecret, StringComparison.Ordinal))
        {
            return Unauthorized(new { Error = "Invalid webhook key." });
        }

        string? rawText = null;
        string? senderPhone = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            rawText = FirstNonEmpty(form["text"], form["message"], form["body"], form["Text"], form["Message"], form["Body"]);
            senderPhone = FirstNonEmpty(form["from"], form["phone"], form["sender"], form["From"], form["Phone"], form["Sender"]);
        }
        else
        {
            IncomingSmsSosRequest? body;
            try
            {
                body = await Request.ReadFromJsonAsync<IncomingSmsSosRequest>(cancellationToken: cancellationToken);
            }
            catch
            {
                return BadRequest(new { Error = "Invalid JSON payload." });
            }

            if (body != null)
            {
                rawText = FirstNonEmpty(body.Text, body.Message, body.Body);
                senderPhone = FirstNonEmpty(body.From, body.Phone, body.Sender);
            }
        }

        if (string.IsNullOrWhiteSpace(rawText))
            return BadRequest(new { Error = "SMS text is required." });

        try
        {
            var result = await _mediator.Send(new ProcessIncomingSmsSosCommand(rawText, senderPhone), cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { Error = ex.Message });
        }
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var v in values)
        {
            if (!string.IsNullOrWhiteSpace(v))
                return v.Trim();
        }
        return null;
    }
}

public class CreateSosSignalRequest
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ProblemCode { get; set; }
    public Guid? RideId { get; set; }
}

public class IncomingSmsSosRequest
{
    public string? Text { get; set; }
    public string? Message { get; set; }
    public string? Body { get; set; }
    public string? From { get; set; }
    public string? Phone { get; set; }
    public string? Sender { get; set; }
}
