using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using ProhvatApp.Application.Auth.Commands;
using ProhvatApp.Application.Chat.Queries;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Profile.Commands;
using ProhvatApp.Application.Vehicles.Commands;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;
using Xunit;

namespace ProhvatApp.Application.Tests.Security;

public class QaRegressionTests
{
    [Fact]
    public async Task GetChatMessages_NonParticipant_ThrowsUnauthorizedAccessException()
    {
        var convId = Guid.NewGuid();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var intruderId = Guid.NewGuid();

        var participants = new List<ConversationParticipant>
        {
            new() { ConversationId = convId, UserId = aliceId },
            new() { ConversationId = convId, UserId = bobId }
        };
        var messages = new List<ChatMessage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ConversationId = convId,
                SenderId = aliceId,
                Sender = new User { Id = aliceId, Name = "Alice" },
                Text = "Secret message",
                CreatedAt = DateTime.UtcNow
            }
        };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.ConversationParticipants).Returns(participants.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.ChatMessages).Returns(messages.AsQueryable().BuildMockDbSet().Object);

        var handler = new GetChatMessagesQueryHandler(contextMock.Object);

        var act = () => handler.Handle(new GetChatMessagesQuery(convId, intruderId), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task GetChatMessages_Participant_ReturnsMessages()
    {
        var convId = Guid.NewGuid();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();

        var participants = new List<ConversationParticipant>
        {
            new() { ConversationId = convId, UserId = aliceId },
            new() { ConversationId = convId, UserId = bobId }
        };
        var messages = new List<ChatMessage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ConversationId = convId,
                SenderId = aliceId,
                Sender = new User { Id = aliceId, Name = "Alice" },
                Text = "Привет!",
                CreatedAt = DateTime.UtcNow
            }
        };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.ConversationParticipants).Returns(participants.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.ChatMessages).Returns(messages.AsQueryable().BuildMockDbSet().Object);

        var handler = new GetChatMessagesQueryHandler(contextMock.Object);

        var result = await handler.Handle(new GetChatMessagesQuery(convId, bobId), CancellationToken.None);

        result.Should().HaveCount(1);
        result[0].Text.Should().Be("Привет!");
    }

    [Fact]
    public async Task LoginUser_UnknownEmail_ThrowsAuthenticationException()
    {
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(new List<User>().AsQueryable().BuildMockDbSet().Object);

        var handler = new LoginUserCommandHandler(contextMock.Object, new Mock<IJwtProvider>().Object);

        var act = () => handler.Handle(new LoginUserCommand("ghost@prohvat.app", "password"), CancellationToken.None);

        await act.Should().ThrowAsync<AuthenticationException>();
    }

    [Fact]
    public async Task LoginUser_WrongPassword_ThrowsAuthenticationException()
    {
        var users = new List<User>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Email = "alex@prohvat.app",
                Name = "Alex",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("correct-pass")
            }
        };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(users.AsQueryable().BuildMockDbSet().Object);

        var handler = new LoginUserCommandHandler(contextMock.Object, new Mock<IJwtProvider>().Object);

        var act = () => handler.Handle(new LoginUserCommand("alex@prohvat.app", "wrong-pass"), CancellationToken.None);

        await act.Should().ThrowAsync<AuthenticationException>();
    }

    [Fact]
    public async Task RegisterUser_DuplicateEmail_ThrowsInvalidOperationException()
    {
        var users = new List<User>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Email = "alex@prohvat.app",
                Name = "Alex"
            }
        };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(users.AsQueryable().BuildMockDbSet().Object);

        var handler = new RegisterUserCommandHandler(contextMock.Object, new Mock<IJwtProvider>().Object);

        var act = () => handler.Handle(new RegisterUserCommand("Alex 2", "alex@prohvat.app", "password123"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task UpdateVehicleConfig_AnotherUsersVehicle_ThrowsUnauthorizedAccessException()
    {
        var ownerId = Guid.NewGuid();
        var intruderId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();

        var vehicles = new List<Vehicle>
        {
            new() { Id = vehicleId, UserId = ownerId, Brand = "KTM", Model = "EXC 300" }
        };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Vehicles).Returns(vehicles.AsQueryable().BuildMockDbSet().Object);

        var handler = new UpdateVehicleConfigCommandHandler(contextMock.Object);

        var act = () => handler.Handle(new UpdateVehicleConfigCommand(vehicleId, intruderId, "{}"), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task UpdateVehicleConfig_MissingVehicle_ThrowsKeyNotFoundException()
    {
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Vehicles).Returns(new List<Vehicle>().AsQueryable().BuildMockDbSet().Object);

        var handler = new UpdateVehicleConfigCommandHandler(contextMock.Object);

        var act = () => handler.Handle(new UpdateVehicleConfigCommand(Guid.NewGuid(), Guid.NewGuid(), "{}"), CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task JoinCompany_RepeatedDefaultRequest_IsIdempotentAndDoesNotDuplicateGreeting()
    {
        var senderId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var users = new List<User>
        {
            new() { Id = senderId, Name = "Alex", Username = "rider_alex" },
            new() { Id = targetId, Name = "Daria", Username = "daria_enduro" }
        };

        var conversations = new List<Conversation>();
        var participants = new List<ConversationParticipant>();
        var messages = new List<ChatMessage>();
        var notifications = new List<Notification>();

        var existingConv = new Conversation
        {
            Id = Guid.NewGuid(),
            Type = ConversationType.Direct,
            Title = "rider_alex & daria_enduro",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            UpdatedAt = DateTime.UtcNow.AddMinutes(-5)
        };
        existingConv.Participants.Add(new ConversationParticipant { ConversationId = existingConv.Id, UserId = senderId });
        existingConv.Participants.Add(new ConversationParticipant { ConversationId = existingConv.Id, UserId = targetId });
        conversations.Add(existingConv);

        messages.Add(new ChatMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = existingConv.Id,
            SenderId = senderId,
            Text = "Привет! Увидел тебя на карте в режиме «Ищу компанию» — давай катнём вместе!",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5)
        });

        var convDbSet = conversations.AsQueryable().BuildMockDbSet();
        var partDbSet = participants.AsQueryable().BuildMockDbSet();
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

        result.ConversationId.Should().Be(existingConv.Id);
        messages.Should().HaveCount(1);
        notifications.Should().BeEmpty();
        notifierMock.Verify(
            n => n.SendNotificationAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Guid?>()),
            Times.Never);
    }
}
