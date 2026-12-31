using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Profile.Commands;
using ProhvatApp.Domain.Entities;
using Xunit;

namespace ProhvatApp.Application.Tests.Profile;

public class LookingForCompanyTests
{
    [Fact]
    public async Task SetLookingForCompany_ShouldFindNearbyMatchesAndNotifyThem()
    {
        var gf = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var currentUserId = Guid.NewGuid();
        var nearRiderId = Guid.NewGuid();
        var farRiderId = Guid.NewGuid();

        var usersList = new List<User>
        {
            new()
            {
                Id = currentUserId,
                Name = "Alex",
                Username = "rider_alex",
                Email = "alex@prohvat.app"
            },
            new()
            {
                Id = nearRiderId,
                Name = "Ivan",
                Username = "ivan_enduro",
                Email = "ivan@prohvat.app",
                IsLookingForCompany = true,
                LookingForCompanyNote = "Лесной хард",
                LookingForCompanySince = DateTime.UtcNow.AddMinutes(-15),
                LastKnownLocation = gf.CreatePoint(new Coordinate(37.65, 55.76)) // ~2 km away
            },
            new()
            {
                Id = farRiderId,
                Name = "Sergey",
                Username = "sergey_snow",
                Email = "sergey@prohvat.app",
                IsLookingForCompany = true,
                LookingForCompanySince = DateTime.UtcNow.AddMinutes(-10),
                LastKnownLocation = gf.CreatePoint(new Coordinate(60.60, 56.83)) // ~1400 km away
            }
        };

        var notifications = new List<Notification>();
        var usersDbSet = usersList.AsQueryable().BuildMockDbSet();
        var notifsDbSet = notifications.AsQueryable().BuildMockDbSet();
        notifsDbSet.Setup(d => d.Add(It.IsAny<Notification>())).Callback<Notification>(n => notifications.Add(n));

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(usersDbSet.Object);
        contextMock.Setup(c => c.Notifications).Returns(notifsDbSet.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var notifierMock = new Mock<IRealtimeNotificationService>();

        var handler = new SetLookingForCompanyCommandHandler(contextMock.Object, notifierMock.Object);
        var result = await handler.Handle(
            new SetLookingForCompanyCommand(currentUserId, true, "Средний темп", 55.7558, 37.6173, 25),
            CancellationToken.None);

        result.IsLookingForCompany.Should().BeTrue();
        result.Note.Should().Be("Средний темп");
        result.NearbyRiders.Should().HaveCount(1);
        result.NearbyRiders[0].UserId.Should().Be(nearRiderId);
        notifications.Should().HaveCount(1);
        notifications[0].UserId.Should().Be(nearRiderId);
        notifications[0].Message.Should().Contain("@rider_alex");

        notifierMock.Verify(
            n => n.SendNotificationAsync(nearRiderId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Guid?>()),
            Times.Once);
    }

    [Fact]
    public async Task SetLookingForCompany_WhenDisabled_ShouldClearFlags()
    {
        var userId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            Name = "Alex",
            Username = "rider_alex",
            IsLookingForCompany = true,
            LookingForCompanyNote = "Катнём",
            LookingForCompanySince = DateTime.UtcNow
        };

        var usersDbSet = new List<User> { user }.AsQueryable().BuildMockDbSet();
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(usersDbSet.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new SetLookingForCompanyCommandHandler(contextMock.Object, new Mock<IRealtimeNotificationService>().Object);
        var result = await handler.Handle(new SetLookingForCompanyCommand(userId, false), CancellationToken.None);

        result.IsLookingForCompany.Should().BeFalse();
        user.IsLookingForCompany.Should().BeFalse();
        user.LookingForCompanyNote.Should().BeNull();
        user.LookingForCompanySince.Should().BeNull();
    }

    [Fact]
    public async Task JoinCompanyRequest_ShouldCreateDirectConversationAndNotifyTarget()
    {
        var senderId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var users = new List<User>
        {
            new() { Id = senderId, Name = "Alex", Username = "rider_alex" },
            new() { Id = targetId, Name = "Ivan", Username = "ivan_enduro" }
        };

        var conversations = new List<Conversation>();
        var participants = new List<ConversationParticipant>();
        var messages = new List<ChatMessage>();
        var notifications = new List<Notification>();

        var convDbSet = conversations.AsQueryable().BuildMockDbSet();
        convDbSet.Setup(d => d.Add(It.IsAny<Conversation>())).Callback<Conversation>(c => conversations.Add(c));

        var partDbSet = participants.AsQueryable().BuildMockDbSet();
        partDbSet.Setup(d => d.Add(It.IsAny<ConversationParticipant>())).Callback<ConversationParticipant>(p => participants.Add(p));

        var msgDbSet = messages.AsQueryable().BuildMockDbSet();
        msgDbSet.Setup(d => d.Add(It.IsAny<ChatMessage>())).Callback<ChatMessage>(m => messages.Add(m));

        var notifDbSet = notifications.AsQueryable().BuildMockDbSet();
        notifDbSet.Setup(d => d.Add(It.IsAny<Notification>())).Callback<Notification>(n => notifications.Add(n));

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(users.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.Conversations).Returns(convDbSet.Object);
        contextMock.Setup(c => c.ConversationParticipants).Returns(partDbSet.Object);
        contextMock.Setup(c => c.ChatMessages).Returns(msgDbSet.Object);
        contextMock.Setup(c => c.Notifications).Returns(notifDbSet.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var notifierMock = new Mock<IRealtimeNotificationService>();
        var handler = new JoinCompanyRequestCommandHandler(contextMock.Object, notifierMock.Object);

        var result = await handler.Handle(new JoinCompanyRequestCommand(senderId, targetId), CancellationToken.None);

        result.TargetUsername.Should().Be("ivan_enduro");
        conversations.Should().HaveCount(1);
        participants.Should().HaveCount(2);
        messages.Should().HaveCount(1);
        messages[0].Text.Should().Contain("Ищу компанию");
        notifications.Should().HaveCount(1);
        notifications[0].UserId.Should().Be(targetId);
        notifierMock.Verify(
            n => n.SendNotificationAsync(targetId, It.IsAny<string>(), It.IsAny<string>(), "/messages", It.IsAny<Guid?>()),
            Times.Once);
    }
}
