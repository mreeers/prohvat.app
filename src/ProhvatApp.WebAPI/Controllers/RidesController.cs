using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Rides.Commands;
using ProhvatApp.Application.Rides.Commands.UploadRideGpx;
using ProhvatApp.Application.Rides.DTOs;
using ProhvatApp.Application.Rides.Queries;
using ProhvatApp.Application.Rides.Queries.GetFeed;
using ProhvatApp.Application.Rides.Queries.GetMembers;
using ProhvatApp.Application.Rides.Queries.GetMyRides;
using ProhvatApp.Application.Rides.Queries.GetRideById;
using ProhvatApp.Domain.Enums;
using ProhvatApp.WebAPI.Hubs;

namespace ProhvatApp.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RidesController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IRideLiveTracker _liveTracker;
    private readonly IHubContext<ProhvatHub> _hubContext;

    public RidesController(
        IMediator mediator,
        IRideLiveTracker liveTracker,
        IHubContext<ProhvatHub> hubContext)
    {
        _mediator = mediator;
        _liveTracker = liveTracker;
        _hubContext = hubContext;
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetRide(Guid id)
    {
        Guid? currentUserId = null;
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(userIdStr, out var parsedUserId))
        {
            currentUserId = parsedUserId;
        }

        var ride = await _mediator.Send(new GetRideByIdQuery(id, currentUserId));
        if (ride == null) return NotFound();
        return Ok(ride);
    }

    [Authorize]
    [HttpGet("{id:guid}/live")]
    public async Task<IActionResult> GetLivePositions(Guid id)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var ride = await _mediator.Send(new GetRideByIdQuery(id, userId));
        if (ride == null)
            return NotFound();

        if (ride.OrganizerId != userId)
        {
            var isMember = await _mediator.Send(new GetRideMembershipQuery(id, userId));
            if (!isMember)
                return Forbid();
        }

        var positions = _liveTracker.GetActivePositions(id);
        return Ok(positions);
    }

    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateRide(Guid id, [FromBody] UpdateRideRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var command = new UpdateRideCommand(
            id,
            userId,
            request.Title,
            request.Description,
            request.EventDate,
            (ComplexityType)request.Complexity,
            request.MaxMembers);

        try
        {
            await _mediator.Send(command);
            return Ok(new { Id = id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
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

    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteRide(Guid id)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        try
        {
            await _mediator.Send(new DeleteRideCommand(id, userId));
            await _hubContext.Clients.Group($"RideLive_{id}").SendAsync("RideStatusChanged", new
            {
                RideId = id,
                Status = (int)RideStatus.Failed
            });
            return Ok(new { Deleted = true, Id = id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [Authorize]
    [HttpPost("{id:guid}/leave")]
    public async Task<IActionResult> LeaveRide(Guid id)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        try
        {
            await _mediator.Send(new LeaveRideCommand(id, userId));
            return Ok(new { Left = true, Id = id });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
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

    [Authorize]
    [HttpPost("{id:guid}/checkin")]
    public async Task<IActionResult> CheckInRide(Guid id, [FromBody] CheckInRideRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        if (!Enum.TryParse<RideCheckInStatus>(request.Status, true, out var status))
            return BadRequest(new { Error = "Некорректный статус чек-ина. Доступно: None, OnSite, Late10, Late30." });

        try
        {
            var result = await _mediator.Send(new CheckInRideCommand(id, userId, status));
            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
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

    [Authorize]
    [HttpPost("{id:guid}/start")]
    public async Task<IActionResult> StartRide(Guid id)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        try
        {
            await _mediator.Send(new CompleteRideCommand(id, userId, RideStatus.InProgress, null));
            await _hubContext.Clients.Group($"RideLive_{id}").SendAsync("RideStatusChanged", new
            {
                RideId = id,
                Status = (int)RideStatus.InProgress
            });
            return Ok(new { RideId = id, Status = RideStatus.InProgress });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [Authorize]
    [HttpPost("{id:guid}/live/save-track")]
    public async Task<IActionResult> SaveLiveTrack(Guid id, [FromBody] SaveLiveTrackRequest? request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var points = request?.Points != null && request.Points.Count >= 2
            ? request.Points
            : new List<GpxPointDto>(_liveTracker.GetRiderTrail(id, userId));

        if (points.Count < 2)
        {
            return BadRequest(new { Error = "Недостаточно точек маршрута для сохранения GPX (нужно минимум 2)." });
        }

        var ride = await _mediator.Send(new GetRideByIdQuery(id, userId));
        if (ride == null) return NotFound();

        var gpxXml = _liveTracker.BuildGpxFromPoints(ride.Title, points);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(gpxXml));

        try
        {
            var result = await _mediator.Send(new UploadRideGpxCommand(
                id,
                userId,
                stream,
                $"live-track-{id:N}.gpx",
                "application/gpx+xml"));
            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("bounds")]
    public async Task<IActionResult> GetRidesInBounds([FromQuery] double minLat, [FromQuery] double minLng, [FromQuery] double maxLat, [FromQuery] double maxLng, [FromQuery] SeasonType? season)
    {
        var query = new GetRidesInBoundsQuery(minLat, minLng, maxLat, maxLng, season);
        var rides = await _mediator.Send(query);
        return Ok(rides);
    }

    [HttpGet("feed")]
    public async Task<IActionResult> GetRidesFeed([FromQuery] Guid? cityId, [FromQuery] SeasonType? season, [FromQuery] int limit = 20)
    {
        var query = new GetRidesFeedQuery(cityId, season, limit);
        var rides = await _mediator.Send(query);
        return Ok(rides);
    }

    [Authorize]
    [HttpGet("my")]
    public async Task<IActionResult> GetMyRides()
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await _mediator.Send(new GetMyRidesQuery(userId));
        return Ok(result);
    }

    [Authorize]
    [HttpPost]
    [EnableRateLimiting("write")]
    public async Task<IActionResult> CreateRide([FromBody] CreateRideRequest request)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var command = new CreateRideCommand(
            userId,
            request.Title,
            request.Description,
            request.TargetCategoryId,
            request.EventDate,
            (ComplexityType)request.Complexity,
            (SeasonType)request.Season,
            request.Latitude,
            request.Longitude,
            request.CityId,
            request.MaxMembers,
            request.GpxTrackPath
        );

        var id = await _mediator.Send(command);
        return Ok(new { Id = id });
    }

    [Authorize]
    [HttpPost("{id}/gpx")]
    public async Task<IActionResult> UploadGpx(Guid id, IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file provided" });
        }

        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        try
        {
            using var stream = file.OpenReadStream();
            var command = new UploadRideGpxCommand(id, userId, stream, file.FileName, file.ContentType ?? "application/gpx+xml");
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [Authorize]
    [HttpPost("{id}/join")]
    public async Task<IActionResult> JoinRide(Guid id)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var command = new JoinRideCommand(id, userId);

        try
        {
            await _mediator.Send(command);
            return Ok();
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [Authorize]
    [HttpGet("{id}/membership")]
    public async Task<IActionResult> CheckMembership(Guid id)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var isMember = await _mediator.Send(new GetRideMembershipQuery(id, userId));
        return Ok(new { isMember });
    }

    [AllowAnonymous]
    [HttpGet("{id}/members")]
    public async Task<IActionResult> GetMembers(Guid id)
    {
        var members = await _mediator.Send(new GetRideMembersQuery(id));
        return Ok(members);
    }

    [Authorize]
    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateRideStatusRequest request)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var command = new CompleteRideCommand(id, userId, (RideStatus)request.Status, request.Report);
        try
        {
            await _mediator.Send(command);
            await _hubContext.Clients.Group($"RideLive_{id}").SendAsync("RideStatusChanged", new
            {
                RideId = id,
                Status = request.Status
            });
            return Ok();
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}

public class UpdateRideStatusRequest
{
    public int Status { get; set; }
    public string? Report { get; set; }
}

public class UpdateRideRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime EventDate { get; set; }
    public int Complexity { get; set; }
    public int MaxMembers { get; set; } = 10;
}

public class SaveLiveTrackRequest
{
    public List<GpxPointDto>? Points { get; set; }
}

public class CheckInRideRequest
{
    public string Status { get; set; } = "OnSite";
}

public class CreateRideRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid TargetCategoryId { get; set; }
    public DateTime EventDate { get; set; }
    public int Complexity { get; set; }
    public int Season { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public Guid? CityId { get; set; }
    public int MaxMembers { get; set; } = 10;
    public string? GpxTrackPath { get; set; }
}
