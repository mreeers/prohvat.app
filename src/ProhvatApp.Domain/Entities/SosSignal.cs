using System;
using NetTopologySuite.Geometries;

namespace ProhvatApp.Domain.Entities;

public class SosSignal
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid? RideId { get; set; }
    public Ride? Ride { get; set; }
    public Point Location { get; set; } = null!;
    public string ProblemCode { get; set; } = "OTHER";
    public string Message { get; set; } = string.Empty;
    public string Source { get; set; } = "App";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}
