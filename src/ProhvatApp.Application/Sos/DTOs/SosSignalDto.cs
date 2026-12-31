using System;
using System.Collections.Generic;

namespace ProhvatApp.Application.Sos.DTOs;

public class SosSignalDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string UserFullName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string ProblemCode { get; set; } = SosProblemCodes.Other;
    public string ProblemLabel { get; set; } = SosProblemCodes.GetLabel(SosProblemCodes.Other);
    public string Message { get; set; } = string.Empty;
    public string Source { get; set; } = "App";
    public Guid? RideId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}

public static class SosProblemCodes
{
    public const string Injury = "INJURY";
    public const string Stuck = "STUCK";
    public const string Breakdown = "BREAKDOWN";
    public const string Fuel = "FUEL";
    public const string Lost = "LOST";
    public const string Other = "OTHER";

    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        [Injury] = "Травма",
        [Stuck] = "Застрял / Утопил",
        [Breakdown] = "Поломка",
        [Fuel] = "Нет топлива",
        [Lost] = "Потерялся",
        [Other] = "Нужна помощь"
    };

    private static readonly Dictionary<string, string> NumericAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["1"] = Injury,
        ["2"] = Stuck,
        ["3"] = Breakdown,
        ["4"] = Fuel,
        ["5"] = Lost,
        ["6"] = Other
    };

    public static string Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Other;

        var trimmed = code.Trim().ToUpperInvariant();

        if (NumericAliases.TryGetValue(trimmed, out var alias))
            return alias;

        if (Labels.ContainsKey(trimmed))
            return trimmed;

        return Other;
    }

    public static string GetLabel(string? code)
    {
        var normalized = Normalize(code);
        return Labels.TryGetValue(normalized, out var label) ? label : Labels[Other];
    }
}
