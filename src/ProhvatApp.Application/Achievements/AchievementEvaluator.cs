using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;

namespace ProhvatApp.Application.Achievements;

public static class AchievementIds
{
    public static readonly Guid IronButt = Guid.Parse("f0000001-0000-0000-0000-000000000001");
    public static readonly Guid Drowned = Guid.Parse("f0000002-0000-0000-0000-000000000002");
    public static readonly Guid FirstIce = Guid.Parse("f0000003-0000-0000-0000-000000000003");
    public static readonly Guid SummitConqueror = Guid.Parse("f0000004-0000-0000-0000-000000000004");
    public static readonly Guid GarageKing = Guid.Parse("f0000005-0000-0000-0000-000000000005");
    public static readonly Guid PackLeader = Guid.Parse("f0000006-0000-0000-0000-000000000006");
}

public class AchievementEvaluator : IAchievementEvaluator
{
    private static readonly string[] DrownedKeywords =
    {
        "утопил", "затопил", "гидроудар", "глубокий брод"
    };

    private readonly IApplicationDbContext _context;
    private readonly IRealtimeNotificationService _notifications;

    public AchievementEvaluator(IApplicationDbContext context, IRealtimeNotificationService notifications)
    {
        _context = context;
        _notifications = notifications;
    }

    public Task EvaluateRideCreatedAsync(Guid userId, CancellationToken cancellationToken = default)
        => AwardIfEligibleAsync(
            userId,
            AchievementIds.PackLeader,
            "Лидер стаи",
            "Вы организовали покатушку и собрали райдеров на выезд!",
            cancellationToken);

    public async Task EvaluateGarageAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var configs = await _context.Vehicles
            .AsNoTracking()
            .Where(v => v.UserId == userId)
            .Select(v => v.TechnicalConfigJson)
            .ToListAsync(cancellationToken);

        if (configs.Count(HasMeaningfulConfig) >= 2)
        {
            await AwardIfEligibleAsync(
                userId,
                AchievementIds.GarageKing,
                "Царь гаража",
                "В вашем гараже 2+ единицы техники с настроенным тюнинг-конфигом.",
                cancellationToken);
        }
    }

    public async Task EvaluateGpxTrackAsync(Guid userId, double distanceKm, CancellationToken cancellationToken = default)
    {
        if (distanceKm >= 150)
        {
            await AwardIfEligibleAsync(
                userId,
                AchievementIds.IronButt,
                "Железная задница",
                "Пройдено более 150 км за один рейд!",
                cancellationToken);
        }
    }

    public async Task EvaluateVehicleLogAsync(Guid userId, string title, string content, CancellationToken cancellationToken = default)
    {
        var text = $"{title} {content}";
        if (DrownedKeywords.Any(keyword => text.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            await AwardIfEligibleAsync(
                userId,
                AchievementIds.Drowned,
                "Утопленник",
                "Техника пережила брод или гидроудар — и снова в строю!",
                cancellationToken);
        }
    }

    private async Task AwardIfEligibleAsync(
        Guid userId,
        Guid achievementId,
        string title,
        string message,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
            return;

        var alreadyEarned = await _context.UserAchievements
            .AnyAsync(ua => ua.UserId == userId && ua.AchievementId == achievementId, cancellationToken);
        if (alreadyEarned)
            return;

        _context.UserAchievements.Add(new UserAchievement
        {
            UserId = userId,
            AchievementId = achievementId,
            EarnedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _notifications.SendNotificationAsync(
                userId,
                "🏆 Новое достижение",
                $"Получена награда «{title}»: {message}");
        }
        catch
        {
            // Achievement is saved; notification failure must not break the user's action.
        }
    }

    private static bool HasMeaningfulConfig(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return false;
        var trimmed = json.Trim();
        return trimmed != "{}" && trimmed != "[]" && !string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase);
    }
}
