using System;
using System.Security.Claims;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Profile.Commands;
using ProhvatApp.Application.Profile.Queries;
using ProhvatApp.Application.Interactions.Commands.AddFriend;
using ProhvatApp.Application.Interactions.Queries.GetFriends;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IFileService _fileService;

    public ProfileController(IMediator mediator, IFileService fileService)
    {
        _mediator = mediator;
        _fileService = fileService;
    }

    [HttpGet("{username}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetProfile(string username)
    {
        var query = new GetUserProfileQuery(username);
        var profile = await _mediator.Send(query);
        
        if (profile == null) return NotFound();
        return Ok(profile);
    }

    [HttpPut]
    public async Task<IActionResult> UpdateProfile([FromForm] UpdateProfileApiRequest request)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        
        string? avatarUrl = null;
        if (request.AvatarFile != null && request.AvatarFile.Length > 0)
        {
            avatarUrl = await _fileService.UploadFileAsync(request.AvatarFile.OpenReadStream(), request.AvatarFile.FileName, request.AvatarFile.ContentType);
        }

        var command = new UpdateProfileCommand(
            userId,
            request.Username,
            request.Bio,
            avatarUrl,
            request.CityId
        );
        
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return Ok();
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("location")]
    public async Task<IActionResult> UpdateLocation([FromBody] UpdateLocationApiRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var command = new UpdateLocationCommand(userId, request.Latitude, request.Longitude);
        await _mediator.Send(command);
        return Ok();
    }

    [HttpPost("friends/{addresseeId}")]
    public async Task<IActionResult> AddFriend(Guid addresseeId)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var success = await _mediator.Send(new AddFriendCommand(userId, addresseeId));
        return Ok(new { success });
    }

    [HttpDelete("friends/{addresseeId}")]
    public async Task<IActionResult> RemoveFriend(Guid addresseeId)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var success = await _mediator.Send(new ProhvatApp.Application.Interactions.Commands.RemoveFriend.RemoveFriendCommand(userId, addresseeId));
        return Ok(new { success });
    }

    [HttpGet("{id}/friends")]
    [AllowAnonymous]
    public async Task<IActionResult> GetFriends(Guid id)
    {
        var friends = await _mediator.Send(new GetFriendsQuery(id));
        return Ok(friends);
    }

    [HttpPost("{id}/block")]
    public async Task<IActionResult> BlockUser(Guid id)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var success = await _mediator.Send(new BlockUserCommand(userId, id));
        return Ok(new { Success = success });
    }

    [HttpPost("{id}/unblock")]
    public async Task<IActionResult> UnblockUser(Guid id)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var success = await _mediator.Send(new UnblockUserCommand(userId, id));
        return Ok(new { Success = success });
    }

    [HttpPut("visibility")]
    public async Task<IActionResult> ToggleVisibility([FromBody] ToggleVisibilityApiRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var success = await _mediator.Send(new ToggleMapVisibilityCommand(userId, request.IsVisible));
        return Ok(new { success });
    }

    [HttpGet("privacy-zone")]
    public async Task<IActionResult> GetPrivacyZone()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        try
        {
            var result = await _mediator.Send(new GetPrivacyZoneQuery(userId));
            return Ok(result);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPut("privacy-zone")]
    public async Task<IActionResult> SetPrivacyZone([FromBody] SetPrivacyZoneRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        try
        {
            var result = await _mediator.Send(new SetPrivacyZoneCommand(
                userId,
                request.Latitude,
                request.Longitude,
                request.RadiusMeters));
            return Ok(result);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("active-riders")]
    [AllowAnonymous]
    public async Task<IActionResult> GetActiveRiders()
    {
        var riders = await _mediator.Send(new GetActiveRidersQuery());
        return Ok(riders);
    }

    [HttpPut("looking-for-company")]
    public async Task<IActionResult> SetLookingForCompany([FromBody] SetLookingForCompanyRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var command = new SetLookingForCompanyCommand(
            userId,
            request.IsLookingForCompany,
            request.Note,
            request.Latitude,
            request.Longitude,
            request.RadiusKm ?? 25.0);

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("looking-for-company/nearby")]
    public async Task<IActionResult> GetNearbyLookingForCompany(
        [FromQuery] double? lat,
        [FromQuery] double? lng,
        [FromQuery] double radiusKm = 25.0)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var result = await _mediator.Send(new GetNearbyLookingForCompanyQuery(userId, lat, lng, radiusKm));
        return Ok(result);
    }

    [HttpPost("{targetUserId:guid}/join-company")]
    [EnableRateLimiting("write")]
    public async Task<IActionResult> JoinCompany(Guid targetUserId, [FromBody] JoinCompanyApiRequest? request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        try
        {
            var result = await _mediator.Send(new JoinCompanyRequestCommand(userId, targetUserId, request?.Message));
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
}

public class SetLookingForCompanyRequest
{
    public bool IsLookingForCompany { get; set; }
    public string? Note { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? RadiusKm { get; set; }
}

public class JoinCompanyApiRequest
{
    public string? Message { get; set; }
}

public class UpdateLocationApiRequest
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public class UpdateProfileApiRequest
{
    public string? Username { get; set; }
    public string? Bio { get; set; }
    public IFormFile? AvatarFile { get; set; }
    public string? AvatarUrl { get; set; }
    public Guid? CityId { get; set; }
}

public class ToggleVisibilityApiRequest
{
    public bool IsVisible { get; set; }
}

public class SetPrivacyZoneRequest
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public int RadiusMeters { get; set; }
}
