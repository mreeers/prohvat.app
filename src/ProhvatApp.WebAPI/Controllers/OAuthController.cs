using System;
using System.Security.Claims;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using ProhvatApp.Application.Auth.Commands;
using ProhvatApp.Application.Auth.DTOs;
using ProhvatApp.Application.Auth.Queries;
using ProhvatApp.Application.Auth.Security;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/auth")]
public class OAuthController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IExternalAuthProviderRegistry _providers;
    private readonly ITelegramBotService _telegramBotService;
    private readonly IOAuthStateStore _stateStore;
    private readonly ILogger<OAuthController> _logger;

    public OAuthController(
        IMediator mediator,
        IExternalAuthProviderRegistry providers,
        ITelegramBotService telegramBotService,
        IOAuthStateStore stateStore,
        ILogger<OAuthController> logger)
    {
        _mediator = mediator;
        _providers = providers;
        _telegramBotService = telegramBotService;
        _stateStore = stateStore;
        _logger = logger;
    }

    [HttpGet("providers")]
    [AllowAnonymous]
    public IActionResult GetProviders()
    {
        return Ok(new
        {
            Email = true,
            Telegram = _telegramBotService.IsConfigured,
            Vk = _providers.IsEnabled("vk"),
            Yandex = _providers.IsEnabled("yandex"),
            Sber = _providers.IsEnabled("sber"),
            Max = _providers.IsEnabled("max")
        });
    }

    [HttpGet("oauth/{provider}/start")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Start(
        string provider,
        [FromQuery] string? mode = null,
        [FromQuery] string? returnUrl = null)
    {
        var authProvider = _providers.Find(provider);
        if (authProvider == null || !authProvider.IsEnabled)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { Error = $"Провайдер {provider} не настроен." });

        try
        {
            var codeVerifier = OAuthPkceHelper.GenerateCodeVerifier();
            var codeChallenge = OAuthPkceHelper.CreateCodeChallenge(codeVerifier);
            var state = _stateStore.CreateState(
                authProvider.Name,
                codeVerifier,
                linkToUserId: null,
                returnUrl: SanitizeReturnUrl(returnUrl, "/"));
            var authUrl = await authProvider.BuildAuthorizationUrlAsync(state, codeChallenge, HttpContext.RequestAborted);

            if (string.Equals(mode, "json", StringComparison.OrdinalIgnoreCase))
                return Ok(new { AuthUrl = authUrl, State = state });

            return Redirect(authUrl);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { Error = ex.Message });
        }
    }

    [HttpGet("oauth/{provider}/callback")]
    [AllowAnonymous]
    public async Task<IActionResult> Callback(
        string provider,
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error)
    {
        if (!string.IsNullOrWhiteSpace(error))
            return RedirectToOAuthError("access_denied");

        var stateData = _stateStore.ConsumeState(state ?? string.Empty);
        var authProvider = _providers.Find(provider);
        if (stateData == null ||
            authProvider == null ||
            !string.Equals(stateData.Provider, authProvider.Name, StringComparison.OrdinalIgnoreCase))
        {
            return RedirectToOAuthError("invalid_state");
        }

        if (!authProvider.IsEnabled)
            return RedirectToOAuthError("provider_not_configured");

        if (string.IsNullOrWhiteSpace(code))
            return RedirectToOAuthError("missing_code");

        try
        {
            var userInfo = await authProvider.ExchangeCodeAsync(code, stateData.CodeVerifier, HttpContext.RequestAborted);
            var completion = await _mediator.Send(
                new CompleteExternalLoginCommand(
                    authProvider.Name,
                    userInfo,
                    stateData.LinkToUserId,
                    stateData.ReturnUrl),
                HttpContext.RequestAborted);

            return Redirect($"/auth/oauth-callback?code={Uri.EscapeDataString(completion.ExchangeCode)}");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("уже привязан", StringComparison.OrdinalIgnoreCase))
        {
            return RedirectToOAuthError("link_conflict");
        }
        catch (Exception ex)
        {
            _logger.LogWarning("OAuth callback failed for provider {Provider}: {ErrorType}", authProvider.Name, ex.GetType().Name);
            return RedirectToOAuthError("oauth_failed");
        }
    }

    [HttpPost("oauth/exchange")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResultDto>> Exchange([FromBody] OAuthExchangeDto request)
    {
        try
        {
            var result = await _mediator.Send(new ExchangeOAuthCodeCommand(request.Code ?? string.Empty));
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("linked-providers")]
    [Authorize]
    public async Task<ActionResult<LinkedProvidersResultDto>> GetLinkedProviders()
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _mediator.Send(new GetLinkedProvidersQuery(userId));
        return Ok(result);
    }

    [HttpPost("oauth/{provider}/link-start")]
    [Authorize]
    public async Task<IActionResult> LinkStart(string provider)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var authProvider = _providers.Find(provider);
        if (authProvider == null || !authProvider.IsEnabled)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { Error = $"Провайдер {provider} не настроен." });

        try
        {
            var codeVerifier = OAuthPkceHelper.GenerateCodeVerifier();
            var codeChallenge = OAuthPkceHelper.CreateCodeChallenge(codeVerifier);
            var state = _stateStore.CreateState(
                authProvider.Name,
                codeVerifier,
                linkToUserId: userId,
                returnUrl: "/settings");
            var authUrl = await authProvider.BuildAuthorizationUrlAsync(state, codeChallenge, HttpContext.RequestAborted);
            return Ok(new { AuthUrl = authUrl });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { Error = ex.Message });
        }
    }

    [HttpDelete("linked-providers/{provider}")]
    [Authorize]
    public async Task<IActionResult> UnlinkProvider(string provider)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        try
        {
            await _mediator.Send(new UnlinkProviderCommand(userId, provider));
            return Ok(new { Removed = true });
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

    private bool TryGetUserId(out Guid userId)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(userIdStr, out userId);
    }

    private IActionResult RedirectToOAuthError(string error)
        => Redirect($"/auth/oauth-callback?error={Uri.EscapeDataString(error)}");

    private static string SanitizeReturnUrl(string? candidate, string fallback)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return fallback;
        var trimmed = candidate.Trim();
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//") && !trimmed.StartsWith("/\\"))
            return trimmed;
        return fallback;
    }
}
