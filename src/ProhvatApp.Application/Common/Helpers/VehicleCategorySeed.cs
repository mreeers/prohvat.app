using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Common.Helpers;

public sealed record VehicleCategorySeedItem(
    Guid Id,
    string Name,
    SeasonType Season,
    MetricType Metric);

public static class VehicleCategorySeedData
{
    public static IReadOnlyList<VehicleCategorySeedItem> RequiredCategories { get; } = new[]
    {
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000001"), "Эндуро / Кросс", SeasonType.Summer, MetricType.Hours),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000002"), "Боевая Классика / Дрифт", SeasonType.Winter, MetricType.Kilometers),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000003"), "Снегоходы", SeasonType.Winter, MetricType.Hours),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000004"), "Дорожный мотоцикл / Стрит", SeasonType.Summer, MetricType.Kilometers),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000005"), "Квадроциклы / ATV", SeasonType.Summer, MetricType.Hours),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000006"), "Сноуборд", SeasonType.Winter, MetricType.Kilometers),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000007"), "Горные лыжи", SeasonType.Winter, MetricType.Kilometers),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000008"), "Велосипед (MTB / Гравий)", SeasonType.Summer, MetricType.Kilometers),
        new VehicleCategorySeedItem(Guid.Parse("11111111-0000-0000-0000-000000000009"), "Ролики", SeasonType.Summer, MetricType.Kilometers),
    };

    /// <summary>
    /// Idempotently adds missing reference categories by name while preserving existing rows.
    /// </summary>
    public static async Task<int> EnsureCategoriesAsync(
        IApplicationDbContext context,
        CancellationToken cancellationToken = default)
    {
        var existingNames = await context.VehicleCategories
            .AsNoTracking()
            .Select(c => c.Name)
            .ToListAsync(cancellationToken);
        var existing = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var category in RequiredCategories)
        {
            if (!existing.Add(category.Name))
                continue;

            context.VehicleCategories.Add(new VehicleCategory
            {
                Id = category.Id,
                Name = category.Name,
                Season = category.Season,
                Metric = category.Metric
            });
            added++;
        }

        if (added > 0)
            await context.SaveChangesAsync(cancellationToken);

        return added;
    }
}
