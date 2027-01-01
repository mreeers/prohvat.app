using System;
using System.Collections.Generic;
using System.Linq;
using ProhvatApp.Application.Rides.DTOs;

namespace ProhvatApp.Application.Common.Helpers;

public static class HomePrivacyHelper
{
    public const int MinRadiusMeters = 500;
    public const int MaxRadiusMeters = 5000;

    public static bool IsActive(double? lat, double? lng, int radiusMeters)
    {
        if (radiusMeters < MinRadiusMeters || radiusMeters > MaxRadiusMeters)
            return false;
        if (!lat.HasValue || !lng.HasValue)
            return false;
        return lat.Value >= -90 && lat.Value <= 90 && lng.Value >= -180 && lng.Value <= 180;
    }

    public static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusMeters = 6371000.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return earthRadiusMeters * c;
    }

    public static (double Latitude, double Longitude, bool IsMasked) ApplyHomePrivacy(
        double latitude,
        double longitude,
        double? homeLat,
        double? homeLng,
        int radiusMeters,
        Guid userId)
    {
        if (!IsActive(homeLat, homeLng, radiusMeters))
            return (latitude, longitude, false);

        var distance = DistanceMeters(homeLat!.Value, homeLng!.Value, latitude, longitude);
        if (distance > radiusMeters)
            return (latitude, longitude, false);

        double bearing;
        if (distance >= 1)
        {
            bearing = BearingDegrees(homeLat.Value, homeLng.Value, latitude, longitude);
        }
        else
        {
            // Deterministic pseudo-bearing from user id for a stable boundary point.
            var bytes = userId.ToByteArray();
            bearing = ((bytes[0] + bytes[1] * 256) % 360);
        }

        var (maskedLat, maskedLng) = DestinationPoint(homeLat.Value, homeLng.Value, radiusMeters + 1.0, bearing);
        return (maskedLat, maskedLng, true);
    }

    public static List<GpxPointDto> TrimTrackStartEnd(
        IReadOnlyList<GpxPointDto> points,
        double? homeLat,
        double? homeLng,
        int radiusMeters)
    {
        if (points.Count == 0 || !IsActive(homeLat, homeLng, radiusMeters))
            return points.ToList();

        var start = 0;
        var end = points.Count - 1;

        while (start <= end && IsInside(points[start]))
            start++;

        while (end >= start && IsInside(points[end]))
            end--;

        if (start > end)
            return new List<GpxPointDto>();

        return points.Skip(start).Take(end - start + 1).ToList();

        bool IsInside(GpxPointDto pt) =>
            DistanceMeters(homeLat!.Value, homeLng!.Value, pt.Lat, pt.Lng) <= radiusMeters;
    }

    private static (double Latitude, double Longitude) DestinationPoint(
        double lat,
        double lng,
        double distanceMeters,
        double bearingDegrees)
    {
        const double earthRadiusMeters = 6371000.0;
        var angular = distanceMeters / earthRadiusMeters;
        var bearing = ToRadians(bearingDegrees);
        var lat1 = ToRadians(lat);
        var lng1 = ToRadians(lng);

        var lat2 = Math.Asin(
            Math.Sin(lat1) * Math.Cos(angular) +
            Math.Cos(lat1) * Math.Sin(angular) * Math.Cos(bearing));
        var lng2 = lng1 + Math.Atan2(
            Math.Sin(bearing) * Math.Sin(angular) * Math.Cos(lat1),
            Math.Cos(angular) - Math.Sin(lat1) * Math.Sin(lat2));

        return (lat2 * 180.0 / Math.PI, ((lng2 * 180.0 / Math.PI) + 540.0) % 360.0 - 180.0);
    }

    private static double BearingDegrees(double lat1, double lon1, double lat2, double lon2)
    {
        var phi1 = ToRadians(lat1);
        var phi2 = ToRadians(lat2);
        var dLambda = ToRadians(lon2 - lon1);
        var y = Math.Sin(dLambda) * Math.Cos(phi2);
        var x = Math.Cos(phi1) * Math.Sin(phi2) - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(dLambda);
        return (Math.Atan2(y, x) * 180.0 / Math.PI + 360.0) % 360.0;
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
