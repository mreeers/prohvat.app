using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using ProhvatApp.Application.Rides.DTOs;

namespace ProhvatApp.Application.Common.Helpers;

public static class GpxHelper
{
    public static (List<GpxPointDto> Points, double TotalDistanceKm) ParseGpx(string gpxContent)
    {
        var points = new List<GpxPointDto>();
        if (string.IsNullOrWhiteSpace(gpxContent))
        {
            return (points, 0);
        }

        try
        {
            var doc = XDocument.Parse(gpxContent);
            XNamespace ns = doc.Root?.GetDefaultNamespace() ?? XNamespace.None;

            var trkpts = doc.Descendants(ns + "trkpt");
            if (!trkpts.Any())
            {
                // Fallback to searching without namespace or wpt
                trkpts = doc.Descendants().Where(e => e.Name.LocalName == "trkpt" || e.Name.LocalName == "wpt");
            }

            foreach (var pt in trkpts)
            {
                var latAttr = pt.Attribute("lat")?.Value;
                var lonAttr = pt.Attribute("lon")?.Value;

                if (double.TryParse(latAttr, NumberStyles.Any, CultureInfo.InvariantCulture, out var lat) &&
                    double.TryParse(lonAttr, NumberStyles.Any, CultureInfo.InvariantCulture, out var lon))
                {
                    double? ele = null;
                    var eleElem = pt.Elements().FirstOrDefault(e => e.Name.LocalName == "ele");
                    if (eleElem != null && double.TryParse(eleElem.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedEle))
                    {
                        ele = parsedEle;
                    }

                    points.Add(new GpxPointDto
                    {
                        Lat = lat,
                        Lng = lon,
                        Ele = ele
                    });
                }
            }

            double totalKm = CalculateTotalDistanceKm(points);

            return (points, Math.Round(totalKm, 2));
        }
        catch
        {
            return (points, 0);
        }
    }

    public static double CalculateTotalDistanceKm(IEnumerable<GpxPointDto>? points)
    {
        if (points == null) return 0;
        var list = points.ToList();
        double totalKm = 0;
        for (int i = 1; i < list.Count; i++)
        {
            totalKm += CalculateDistanceKm(list[i - 1].Lat, list[i - 1].Lng, list[i].Lat, list[i].Lng);
        }
        return totalKm;
    }

    public static string BuildGpx(string title, IEnumerable<GpxPointDto> points)
    {
        var safeTitle = System.Security.SecurityElement.Escape(string.IsNullOrWhiteSpace(title) ? "PROHVAT Track" : title.Trim())
            ?? "PROHVAT Track";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<gpx version=\"1.1\" creator=\"PROHVAT.APP\" xmlns=\"http://www.topografix.com/GPX/1/1\">");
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
                sb.AppendLine($"      <trkpt lat=\"{lat}\" lon=\"{lng}\"><ele>{ele}</ele></trkpt>");
            }
            else
            {
                sb.AppendLine($"      <trkpt lat=\"{lat}\" lon=\"{lng}\" />");
            }
        }
        sb.AppendLine("    </trkseg>");
        sb.AppendLine("  </trk>");
        sb.AppendLine("</gpx>");
        return sb.ToString();
    }

    private static double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        var r = 6371; // Earth radius in km
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return r * c;
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
