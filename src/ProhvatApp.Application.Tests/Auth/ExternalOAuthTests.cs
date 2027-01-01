using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using ProhvatApp.Application.Auth.Commands;
using ProhvatApp.Application.Auth.Services;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using Xunit;

namespace ProhvatApp.Application.Tests.Auth;

public class ExternalOAuthTests
{
    private static Mock<IApplicationDbContext> CreateContext(
        List<User> users,
        List<ExternalLogin> logins)
    {
        var usersMock = users.AsQueryable().BuildMockDbSet();
        usersMock.Setup(d => d.Add(It.IsAny<User>())).Callback<User>(u => users.Add(u));

        var loginsMock = logins.AsQueryable().BuildMockDbSet();
        loginsMock.Setup(d => d.Add(It.IsAny<ExternalLogin>())).Callback<ExternalLogin>(l => logins.Add(l));
        loginsMock.Setup(d => d.Remove(It.IsAny<ExternalLogin>())).Callback<ExternalLogin>(l => logins.Remove(l));

        var context = new Mock<IApplicationDbContext>();
        context.Setup(c => c.Users).Returns(usersMock.Object);
        context.Setup(c => c.ExternalLogins).Returns(loginsMock.Object);
        context.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return context;
    }

    private static ExternalAuthUserInfo VkUser(string id = "vk-100") => new(
        "vk",
        id,
        "rider_vk",
        "vk@example.com",
        "VK Rider",
        "https://example.com/avatar.jpg");

    [Fact]
    public async Task CompleteExternalLogin_FirstLogin_CreatesUserAndLogin_SecondLoginReusesAccount()
    {
        var users = new List<User>();
        var logins = new List<ExternalLogin>();
        var context = CreateContext(users, logins);
        var flowStore = new InMemoryOAuthFlowStore();
        var handler = new CompleteExternalLoginCommandHandler(context.Object, flowStore);

        var first = await handler.Handle(
            new CompleteExternalLoginCommand("vk", VkUser()),
            CancellationToken.None);

        first.UserId.Should().NotBeEmpty();
        first.ExchangeCode.Should().NotBeNullOrWhiteSpace();
        first.ReturnUrl.Should().Be("/");
        users.Should().ContainSingle();
        logins.Should().ContainSingle();
        var createdUser = users[0];
        createdUser.PasswordHash.Should().BeEmpty();
        createdUser.Username.Should().NotBeNullOrWhiteSpace();
        createdUser.Email.Should().Be("vk@example.com");
        logins[0].UserId.Should().Be(createdUser.Id);
        logins[0].Provider.Should().Be("vk");
        logins[0].ProviderUserId.Should().Be("vk-100");

        var second = await handler.Handle(
            new CompleteExternalLoginCommand("vk", VkUser()),
            CancellationToken.None);

        second.UserId.Should().Be(first.UserId);
        users.Should().ContainSingle();
        logins.Should().ContainSingle();
        second.ExchangeCode.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task CompleteExternalLogin_LinkToExistingUser_LinksProvider()
    {
        var existingUser = new User
        {
            Id = Guid.NewGuid(),
            Username = "alex",
            Name = "Alex",
            Email = "alex@prohvat.app",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("0102")
        };
        var users = new List<User> { existingUser };
        var logins = new List<ExternalLogin>();
        var context = CreateContext(users, logins);
        var handler = new CompleteExternalLoginCommandHandler(context.Object, new InMemoryOAuthFlowStore());

        var info = new ExternalAuthUserInfo("yandex", "ya-777", "alex_ya", "alex@prohvat.app", "Alex Yandex");
        var result = await handler.Handle(
            new CompleteExternalLoginCommand("yandex", info, LinkToUserId: existingUser.Id),
            CancellationToken.None);

        result.UserId.Should().Be(existingUser.Id);
        result.ReturnUrl.Should().Be("/settings");
        users.Should().ContainSingle();
        logins.Should().ContainSingle();
        logins[0].UserId.Should().Be(existingUser.Id);
        logins[0].Provider.Should().Be("yandex");
        logins[0].ProviderUserId.Should().Be("ya-777");
    }

    [Fact]
    public async Task CompleteExternalLogin_LinkOccupiedProviderAccount_ThrowsInvalidOperationException()
    {
        var targetUser = new User { Id = Guid.NewGuid(), Username = "target", Name = "Target", Email = "target@prohvat.app" };
        var otherUser = new User { Id = Guid.NewGuid(), Username = "other", Name = "Other", Email = "other@prohvat.app" };
        var users = new List<User> { targetUser, otherUser };
        var logins = new List<ExternalLogin>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = otherUser.Id,
                Provider = "vk",
                ProviderUserId = "occupied-vk",
                LinkedAt = DateTime.UtcNow
            }
        };
        var context = CreateContext(users, logins);
        var handler = new CompleteExternalLoginCommandHandler(context.Object, new InMemoryOAuthFlowStore());

        var act = () => handler.Handle(
            new CompleteExternalLoginCommand("vk", VkUser("occupied-vk"), LinkToUserId: targetUser.Id),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        logins.Should().ContainSingle();
        context.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnlinkProvider_WithPassword_Succeeds()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "alex",
            Email = "alex@prohvat.app",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("0102")
        };
        var vkLogin = new ExternalLogin
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Provider = "vk",
            ProviderUserId = "vk-1",
            LinkedAt = DateTime.UtcNow
        };
        var users = new List<User> { user };
        var logins = new List<ExternalLogin> { vkLogin };
        var context = CreateContext(users, logins);
        var handler = new UnlinkProviderCommandHandler(context.Object);

        await handler.Handle(new UnlinkProviderCommand(user.Id, "vk"), CancellationToken.None);

        logins.Should().BeEmpty();
        context.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnlinkProvider_WithSecondProviderAndNoPassword_Succeeds()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "rider",
            Email = "rider@oauth.prohvat.app",
            PasswordHash = string.Empty
        };
        var vkLogin = new ExternalLogin { Id = Guid.NewGuid(), UserId = user.Id, Provider = "vk", ProviderUserId = "vk-2", LinkedAt = DateTime.UtcNow };
        var yandexLogin = new ExternalLogin { Id = Guid.NewGuid(), UserId = user.Id, Provider = "yandex", ProviderUserId = "ya-2", LinkedAt = DateTime.UtcNow };
        var users = new List<User> { user };
        var logins = new List<ExternalLogin> { vkLogin, yandexLogin };
        var context = CreateContext(users, logins);
        var handler = new UnlinkProviderCommandHandler(context.Object);

        await handler.Handle(new UnlinkProviderCommand(user.Id, "vk"), CancellationToken.None);

        logins.Should().ContainSingle(l => l.Provider == "yandex");
        context.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnlinkProvider_LastLoginMethodWithoutPassword_ThrowsArgumentException()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "rider",
            Email = "rider@oauth.prohvat.app",
            PasswordHash = string.Empty
        };
        var vkLogin = new ExternalLogin
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Provider = "vk",
            ProviderUserId = "vk-3",
            LinkedAt = DateTime.UtcNow
        };
        var users = new List<User> { user };
        var logins = new List<ExternalLogin> { vkLogin };
        var context = CreateContext(users, logins);
        var handler = new UnlinkProviderCommandHandler(context.Object);

        var act = () => handler.Handle(new UnlinkProviderCommand(user.Id, "vk"), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        logins.Should().ContainSingle();
        context.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnlinkTelegram_LastLoginMethodWithoutPassword_ThrowsArgumentException()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "tg_rider",
            Email = "tg_1@telegram.prohvat.app",
            PasswordHash = string.Empty,
            TelegramId = 123456,
            TelegramUsername = "tg_rider"
        };
        var users = new List<User> { user };
        var logins = new List<ExternalLogin>();
        var context = CreateContext(users, logins);
        var handler = new UnlinkProviderCommandHandler(context.Object);

        var act = () => handler.Handle(new UnlinkProviderCommand(user.Id, "telegram"), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        user.TelegramId.Should().Be(123456);
        context.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExchangeOAuthCode_WorksOnce_RejectsReuse()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "oauth_user",
            Name = "OAuth User",
            Email = "oauth@prohvat.app",
            PasswordHash = string.Empty
        };
        var users = new List<User> { user };
        var logins = new List<ExternalLogin>();
        var context = CreateContext(users, logins);
        var jwtMock = new Mock<IJwtProvider>();
        jwtMock.Setup(j => j.GenerateToken(It.IsAny<User>())).Returns("jwt-token");
        var flowStore = new InMemoryOAuthFlowStore();
        var exchangeCode = flowStore.CreateExchangeCode(user.Id, "/settings");

        var handler = new ExchangeOAuthCodeCommandHandler(context.Object, jwtMock.Object, flowStore);
        var first = await handler.Handle(new ExchangeOAuthCodeCommand(exchangeCode), CancellationToken.None);

        first.Token.Should().Be("jwt-token");
        first.Name.Should().Be("OAuth User");
        first.Email.Should().Be("oauth@prohvat.app");
        first.ReturnUrl.Should().Be("/settings");

        var reuse = () => handler.Handle(new ExchangeOAuthCodeCommand(exchangeCode), CancellationToken.None);
        await reuse.Should().ThrowAsync<InvalidOperationException>();
    }
}
