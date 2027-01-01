using System;
using System.Threading;
using System.Threading.Tasks;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Common.Helpers;

public static class CacheKeys
{
    public const string CitiesPrefix = "cache:location:cities:";
    public const string VehicleCategories = "cache:vehicles:categories";
    public const string RidesFeedVersion = "cache:rides:feed:version";
    public const string RidesFeedPrefix = "cache:rides:feed:";
}

public static class RideFeedCache
{
    public static TimeSpan Ttl => TimeSpan.FromSeconds(30);

    public static string BuildKey(int version, Guid? cityId, SeasonType? season, int limit)
    {
        var city = cityId?.ToString("N") ?? "all";
        var seasonValue = season.HasValue ? ((int)season.Value).ToString() : "all";
        return $"{CacheKeys.RidesFeedPrefix}v{version}:{city}:{seasonValue}:{limit}";
    }

    public static async Task<int> GetVersionAsync(ICacheService cache, CancellationToken cancellationToken = default)
    {
        var value = await cache.GetAsync<int?>(CacheKeys.RidesFeedVersion, cancellationToken);
        return value ?? 1;
    }

    public static async Task InvalidateAsync(ICacheService? cache, CancellationToken cancellationToken = default)
    {
        if (cache == null)
            return;

        try
        {
            var current = await cache.GetAsync<int?>(CacheKeys.RidesFeedVersion, cancellationToken) ?? 1;
            await cache.SetAsync(CacheKeys.RidesFeedVersion, current + 1, TimeSpan.FromDays(30), cancellationToken);
        }
        catch
        {
            // Cache invalidation must never break ride mutations; 30s TTL bounds staleness.
        }
    }
}
