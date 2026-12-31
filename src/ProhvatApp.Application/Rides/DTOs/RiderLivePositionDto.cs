using System;

namespace ProhvatApp.Application.Rides.DTOs;

public class RiderLivePositionDto
{
    public Guid RideId { get; set; }
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string UserFullName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string? VehicleName { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? SpeedKmh { get; set; }
    public double? Heading { get; set; }
    public double? Accuracy { get; set; }
    public DateTime UpdatedAt { get; set; }
}
