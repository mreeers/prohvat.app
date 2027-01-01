using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using MockQueryable.Moq;
using Moq;
using NetTopologySuite.Geometries;
using ProhvatApp.Application.Achievements;
using ProhvatApp.Application.Auth.Commands;
using ProhvatApp.Application.Auth.Security;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Rides.Commands;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;
using Xunit;

namespace ProhvatApp.Application.Tests.Sprint4;

public class Sprint4FeaturesTests
{
    [Fact]
    public async Task ChangePassword_ValidCurrentPassword_UpdatesHash()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "rider@prohvat.app",
            Name = "Rider",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("oldpass")
        };

        var usersMock = new List<User> { user }.AsQueryable().BuildMockDbSet();
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(usersMock.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new ChangePasswordCommandHandler(contextMock.Object);
        await handler.Handle(new ChangePasswordCommand(user.Id, "oldpass", "newpass123"), CancellationToken.None);

        BCrypt.Net.BCrypt.Verify("newpass123", user.PasswordHash).Should().BeTrue();
        BCrypt.Net.BCrypt.Verify("oldpass", user.PasswordHash).Should().BeFalse();
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_ThrowsAuthenticationException()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "rider@prohvat.app",
            Name = "Rider",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("oldpass")
        };
        var originalHash = user.PasswordHash;

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(new List<User> { user }.AsQueryable().BuildMockDbSet().Object);

        var handler = new ChangePasswordCommandHandler(contextMock.Object);
        var act = () => handler.Handle(new ChangePasswordCommand(user.Id, "wrongpass", "newpass123"), CancellationToken.None);

        await act.Should().ThrowAsync<AuthenticationException>();
        user.PasswordHash.Should().Be(originalHash);
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ForgotPassword_KnownEmail_SavesOnlyHashAndSendsResetLink()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "rider@prohvat.app",
            Name = "Rider"
        };
        var tokens = new List<PasswordResetToken>();
        var tokensMock = tokens.AsQueryable().BuildMockDbSet();
        tokensMock.Setup(d => d.Add(It.IsAny<PasswordResetToken>()))
            .Callback<PasswordResetToken>(t => tokens.Add(t));

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(new List<User> { user }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.PasswordResetTokens).Returns(tokensMock.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        string? capturedLink = null;
        var emailMock = new Mock<IEmailService>();
        emailMock.Setup(e => e.SendPasswordResetEmailAsync(
                user.Email, user.Name, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, string, CancellationToken>((_, _, link, _) => capturedLink = link)
            .Returns(Task.CompletedTask);

        var handler = new ForgotPasswordCommandHandler(contextMock.Object, emailMock.Object);
        await handler.Handle(new ForgotPasswordCommand("  RIDER@prohvat.app "), CancellationToken.None);

        tokens.Should().ContainSingle();
        capturedLink.Should().NotBeNull();
        capturedLink!.Should().StartWith("https://prohvat.app/auth/reset-password?token=");
        var rawToken = Uri.UnescapeDataString(capturedLink.Split("token=")[1]);
        tokens[0].TokenHash.Should().Be(PasswordResetTokenHelper.HashToken(rawToken));
        tokens[0].TokenHash.Should().NotBe(rawToken);
        tokens[0].ExpiresAt.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(30), TimeSpan.FromSeconds(10));
        tokens[0].UsedAt.Should().BeNull();
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        emailMock.Verify(e => e.SendPasswordResetEmailAsync(
            user.Email, user.Name, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmail_DoesNothing()
    {
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(new List<User>().AsQueryable().BuildMockDbSet().Object);
        var emailMock = new Mock<IEmailService>();

        var handler = new ForgotPasswordCommandHandler(contextMock.Object, emailMock.Object);
        await handler.Handle(new ForgotPasswordCommand("nobody@prohvat.app"), CancellationToken.None);

        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        emailMock.Verify(e => e.SendPasswordResetEmailAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResetPassword_ValidToken_ChangesPasswordAndMarksTokenUsed()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "rider@prohvat.app",
            Name = "Rider",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("oldpass")
        };
        var rawToken = "valid-reset-token";
        var resetToken = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = PasswordResetTokenHelper.HashToken(rawToken),
            ExpiresAt = DateTime.UtcNow.AddMinutes(10)
        };
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(new List<User> { user }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.PasswordResetTokens)
            .Returns(new List<PasswordResetToken> { resetToken }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new ResetPasswordCommandHandler(contextMock.Object);
        await handler.Handle(new ResetPasswordCommand(rawToken, "newpass123"), CancellationToken.None);

        BCrypt.Net.BCrypt.Verify("newpass123", user.PasswordHash).Should().BeTrue();
        resetToken.UsedAt.Should().NotBeNull();

        // Reusing the same token must fail.
        var reuse = () => handler.Handle(new ResetPasswordCommand(rawToken, "another123"), CancellationToken.None);
        await reuse.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ResetPassword_ExpiredToken_ThrowsInvalidOperationException()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "rider@prohvat.app", Name = "Rider" };
        var rawToken = "expired-reset-token";
        var expired = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = PasswordResetTokenHelper.HashToken(rawToken),
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
        };
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(new List<User> { user }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.PasswordResetTokens)
            .Returns(new List<PasswordResetToken> { expired }.AsQueryable().BuildMockDbSet().Object);

        var handler = new ResetPasswordCommandHandler(contextMock.Object);
        var act = () => handler.Handle(new ResetPasswordCommand(rawToken, "newpass123"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        expired.UsedAt.Should().BeNull();
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AchievementEvaluator_AwardsAllFourAchievements_Idempotently()
    {
        var userId = Guid.NewGuid();
        var earned = new List<UserAchievement>();
        var userAchievementsMock = earned.AsQueryable().BuildMockDbSet();
        userAchievementsMock.Setup(d => d.Add(It.IsAny<UserAchievement>()))
            .Callback<UserAchievement>(ua => earned.Add(ua));

        var vehicles = new List<Vehicle>
        {
            new() { Id = Guid.NewGuid(), UserId = userId, TechnicalConfigJson = "{\"exhaust\":\"Akrapovic\"}" },
            new() { Id = Guid.NewGuid(), UserId = userId, TechnicalConfigJson = "{\"suspension\":\"WP\"}" }
        };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.UserAchievements).Returns(userAchievementsMock.Object);
        contextMock.Setup(c => c.Vehicles).Returns(vehicles.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var notificationsMock = new Mock<IRealtimeNotificationService>();
        notificationsMock.Setup(n => n.SendNotificationAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Guid?>()))
            .Returns(Task.CompletedTask);

        var evaluator = new AchievementEvaluator(contextMock.Object, notificationsMock.Object);

        await evaluator.EvaluateRideCreatedAsync(userId);
        await evaluator.EvaluateGarageAsync(userId);
        await evaluator.EvaluateGpxTrackAsync(userId, 150);
        await evaluator.EvaluateVehicleLogAsync(userId, "Поездка", "Словил гидроудар в луже");

        earned.Should().HaveCount(4);
        earned.Select(e => e.AchievementId).Should().BeEquivalentTo(new[]
        {
            AchievementIds.PackLeader,
            AchievementIds.GarageKing,
            AchievementIds.IronButt,
            AchievementIds.Drowned
        });
        notificationsMock.Verify(n => n.SendNotificationAsync(
            userId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Guid?>()), Times.Exactly(4));

        // Repeat all evaluations — no duplicates, no extra notifications.
        await evaluator.EvaluateRideCreatedAsync(userId);
        await evaluator.EvaluateGarageAsync(userId);
        await evaluator.EvaluateGpxTrackAsync(userId, 200);
        await evaluator.EvaluateVehicleLogAsync(userId, "Затопил технику", "глубокий брод");

        earned.Should().HaveCount(4);
        notificationsMock.Verify(n => n.SendNotificationAsync(
            userId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Guid?>()), Times.Exactly(4));
    }

    [Fact]
    public async Task EvaluateGpxTrack_Under150Km_DoesNotAward()
    {
        var userId = Guid.NewGuid();
        var earned = new List<UserAchievement>();
        var userAchievementsMock = earned.AsQueryable().BuildMockDbSet();
        userAchievementsMock.Setup(d => d.Add(It.IsAny<UserAchievement>()))
            .Callback<UserAchievement>(ua => earned.Add(ua));

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.UserAchievements).Returns(userAchievementsMock.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var evaluator = new AchievementEvaluator(contextMock.Object, new Mock<IRealtimeNotificationService>().Object);
        await evaluator.EvaluateGpxTrackAsync(userId, 149.9);

        earned.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateRide_NotifiesNearbyAndCityRiders_ButNotOrganizerOrFarRiders()
    {
        var cityId = Guid.NewGuid();
        var organizerId = Guid.NewGuid();
        var nearbyRiderId = Guid.NewGuid();
        var cityRiderId = Guid.NewGuid();
        var farRiderId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();

        var geometryFactory = NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory(4326);
        var users = new List<User>
        {
            new() { Id = organizerId, CityId = cityId, LastKnownLocation = geometryFactory.CreatePoint(new Coordinate(37.6173, 55.7558)) },
            new() { Id = nearbyRiderId, CityId = Guid.NewGuid(), LastKnownLocation = geometryFactory.CreatePoint(new Coordinate(37.6173, 55.8000)) },
            new() { Id = cityRiderId, CityId = cityId, LastKnownLocation = null },
            new() { Id = farRiderId, CityId = Guid.NewGuid(), LastKnownLocation = geometryFactory.CreatePoint(new Coordinate(37.6173, 56.8000)) }
        };

        var addedNotifications = new List<Notification>();
        var notificationsMock = addedNotifications.AsQueryable().BuildMockDbSet();
        notificationsMock.Setup(d => d.Add(It.IsAny<Notification>()))
            .Callback<Notification>(n => addedNotifications.Add(n));

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(users.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.Notifications).Returns(notificationsMock.Object);
        contextMock.Setup(c => c.Rides).Returns(new List<Ride>().AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.RideMembers).Returns(new List<RideMember>().AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.Conversations).Returns(new List<Conversation>().AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.ConversationParticipants).Returns(new List<ConversationParticipant>().AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var notifierMock = new Mock<IRealtimeNotificationService>();
        notifierMock.Setup(n => n.SendNotificationAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Guid?>()))
            .Returns(Task.CompletedTask);

        var handler = new CreateRideCommandHandler(contextMock.Object, notifierMock.Object);
        var rideId = await handler.Handle(new CreateRideCommand(
            organizerId,
            "Ночной прохват",
            "Едем кататься",
            categoryId,
            DateTime.UtcNow.AddDays(1),
            ComplexityType.Middle,
            SeasonType.Summer,
            55.7558,
            37.6173,
            cityId), CancellationToken.None);

        addedNotifications.Select(n => n.UserId).Should().BeEquivalentTo(new[] { nearbyRiderId, cityRiderId });
        addedNotifications.Should().NotContain(n => n.UserId == organizerId || n.UserId == farRiderId);
        addedNotifications.Should().OnlyContain(n => n.Link == $"/?rideId={rideId}" && !n.IsRead);

        notifierMock.Verify(n => n.SendNotificationAsync(
            nearbyRiderId,
            It.IsAny<string>(),
            It.IsAny<string>(),
            $"/?rideId={rideId}",
            It.IsAny<Guid?>()), Times.Once);
        notifierMock.Verify(n => n.SendNotificationAsync(
            cityRiderId,
            It.IsAny<string>(),
            It.IsAny<string>(),
            $"/?rideId={rideId}",
            It.IsAny<Guid?>()), Times.Once);
        notifierMock.Verify(n => n.SendNotificationAsync(
            organizerId,
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Guid?>()), Times.Never);
        notifierMock.Verify(n => n.SendNotificationAsync(
            farRiderId,
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Guid?>()), Times.Never);
    }
}
