using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security;
using System.Text;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Rides.DTOs;

namespace ProhvatApp.Application.Rides.Services;

public class InMemoryRideLiveTracker : IRideLiveTracker
{
    private const int MaxTrailPoints = 2000;
    private const double MinTrailStepMeters = 5.0;
    private static readonly TimeSpan DefaultMaxAge = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, RiderLivePositionDto>> _rideRiders = new();
    private readonly ConcurrentDictionary<(Guid RideId, Guid UserId), List<GpxPointDto>> _trails = new();

    public void UpdatePosition(RiderLivePositionDto position)
    {
        var riders = _rideRiders.GetOrAdd(position.RideId, _ => new ConcurrentDictionary<Guid, RiderLivePositionDto>());
        riders[position.UserId] = position;

        var trailKey = (position.RideId, position.UserId);
        var trail = _trails.GetOrAdd(trailKey, _ => new List<GpxPointDto>());
        lock (trail)
        {
            if (trail.Count == 0 ||
                DistanceMeters(trail[^1].Lat, trail[^1].Lng, position.Latitude, position.Longitude) >= MinTrailStepMeters)
            {
                if (trail.Count >= MaxTrailPoints)
                {
                    trail.RemoveAt(0);
                }
                trail.Add(new GpxPointDto
                {
                    Lat = position.Latitude,
                    Lng = position.Longitude
                });
            }
        }
    }

    public IReadOnlyList<RiderLivePositionDto> GetActivePositions(Guid rideId, TimeSpan? maxAge = null)
    {
        if (!_rideRiders.TryGetValue(rideId, out var riders))
        {
            return Array.Empty<RiderLivePositionDto>();
        }

        var cutoff = DateTime.UtcNow - (maxAge ?? DefaultMaxAge);
        var active = new List<RiderLivePositionDto>();

        foreach (var kvp in riders)
        {
            if (kvp.Value.UpdatedAt < cutoff)
            {
                riders.TryRemove(kvp.Key, out _);
            }
            else
            {
                active.Add(kvp.Value);
            }
        }

        if (riders.IsEmpty)
        {
            _rideRiders.TryRemove(rideId, out _);
        }

        return active.OrderBy(r => r.Username).ToList();
    }

    public IReadOnlyList<GpxPointDto> GetRiderTrail(Guid rideId, Guid userId)
    {
        if (!_trails.TryGetValue((rideId, userId), out var trail))
        {
            return Array.Empty<GpxPointDto>();
        }

        lock (trail)
        {
            return trail.ToList();
        }
    }

    public bool RemoveRider(Guid rideId, Guid userId)
    {
        var removed = false;
        if (_rideRiders.TryGetValue(rideId, out var riders))
        {
            removed = riders.TryRemove(userId, out _);
            if (riders.IsEmpty)
            {
                _rideRiders.TryRemove(rideId, out _);
            }
        }

        _trails.TryRemove((rideId, userId), out _);
        return removed;
    }

    public string BuildGpxFromPoints(string rideTitle, IReadOnlyList<GpxPointDto> points)
    {
        var safeTitle = SecurityElement.Escape(string.IsNullOrWhiteSpace(rideTitle) ? "PROHVAT Live Track" : rideTitle.Trim()) ?? "PROHVAT Live Track";
        var sb = new StringBuilder();
        sb.AppendLine(@"<?xml version=""1.0"" encoding=""UTF-8""?>");
        sb.AppendLine(@"<gpx version=""1.1"" creator=""PROHVAT.APP"" xmlns=""http://www.topografix.com/GPX/1/1"">");
        sb.AppendLine("  <trk>");
        sb.Append("    <name>").Append(safeTitle).AppendLine("</name>");
        sb.AppendLine("    <trkseg>");

        foreach (var pt in points)
        {
            var lat = pt.Lat.ToString("F6", CultureInfo.InvariantCulture);
            var lng = pt.Lng.ToString("F6", CultureInfo.InvariantCulture);
            if (pt.Ele.HasValue)
            {
                var ele = pt.Ele.Value.ToString("F1", CultureInfo.InvariantCulture);
                sb.AppendLine($@"      <trkpt lat=""{lat}"" lon=""{lng}""><ele>{ele}</ele></trkpt>");
            }
            else
            {
                sb.AppendLine($@"      <trkpt lat=""{lat}"" lon=""{lng}"" />");
            }
        }

        sb.AppendLine("    </trkseg>");
        sb.AppendLine("  </trk>");
        sb.AppendLine("</gpx>");
        return sb.ToString();
    }

    private static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusMeters = 6371000.0;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return earthRadiusMeters * c;
    }
}
