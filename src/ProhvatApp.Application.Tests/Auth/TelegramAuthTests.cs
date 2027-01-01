using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using ProhvatApp.Application.Auth.Commands;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using Xunit;

namespace ProhvatApp.Application.Tests.Auth;

public class TelegramAuthTests
{
    private const string TestBotToken = "123456789:TEST_TOKEN_FOR_UNIT_TESTS";

    private static string BuildSignedInitData(long tgId, string firstName, string? username, DateTimeOffset authDate, string token = TestBotToken)
    {
        var userJson = JsonSerializer.Serialize(new
        {
            id = tgId,
            first_name = firstName,
            username
        });

        var pairs = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["auth_date"] = authDate.ToUnixTimeSeconds().ToString(),
            ["query_id"] = "AAHdF6IQAAAAAN0XohDhrOrc",
            ["user"] = userJson
        };

        var dataCheckString = string.Join("\n", pairs.Select(kv => $"{kv.Key}={kv.Value}"));
        var secretKey = HMACSHA256.HashData(Encoding.UTF8.GetBytes("WebAppData"), Encoding.UTF8.GetBytes(token));
        var hashBytes = HMACSHA256.HashData(secretKey, Encoding.UTF8.GetBytes(dataCheckString));
        var hashHex = Convert.ToHexString(hashBytes).ToLowerInvariant();

        var query = string.Join("&", pairs.Select(kv => $"{kv.Key}={WebUtility.UrlEncode(kv.Value)}"));
        return $"{query}&hash={hashHex}";
    }

    [Fact]
    public void ValidateInitData_ShouldAcceptValidSignature()
    {
        var initData = BuildSignedInitData(99887766, "Alex", "rider_tg", DateTimeOffset.UtcNow);
        var user = TelegramInitDataValidator.ValidateInitData(initData, TestBotToken);

        user.Should().NotBeNull();
        user!.Id.Should().Be(99887766);
        user.FirstName.Should().Be("Alex");
        user.Username.Should().Be("rider_tg");
    }

    [Fact]
    public void ValidateInitData_ShouldRejectTamperedOrExpiredPayload()
    {
        var valid = BuildSignedInitData(11223344, "Alex", "rider_tg", DateTimeOffset.UtcNow);
        var tampered = valid.Replace("Alex", "Mallory");
        TelegramInitDataValidator.ValidateInitData(tampered, TestBotToken).Should().BeNull();

        var expired = BuildSignedInitData(11223344, "Alex", "rider_tg", DateTimeOffset.UtcNow.AddHours(-48));
        TelegramInitDataValidator.ValidateInitData(expired, TestBotToken).Should().BeNull();
    }

    [Fact]
    public async Task TelegramAuthCommand_ShouldCreateUserOnFirstLoginAndReuseOnSecond()
    {
        var users = new List<User>();
        var usersDbSet = users.AsQueryable().BuildMockDbSet();
        usersDbSet.Setup(d => d.Add(It.IsAny<User>())).Callback<User>(u => users.Add(u));

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Users).Returns(usersDbSet.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var jwtMock = new Mock<IJwtProvider>();
        jwtMock.Setup(j => j.GenerateToken(It.IsAny<User>())).Returns("fake.jwt.token");

        var botMock = new Mock<ITelegramBotService>();
        botMock.SetupGet(b => b.IsConfigured).Returns(true);
        botMock.SetupGet(b => b.BotToken).Returns(TestBotToken);

        var handler = new TelegramAuthCommandHandler(contextMock.Object, jwtMock.Object, botMock.Object);
        var initData = BuildSignedInitData(55667788, "Daria", "daria_tg", DateTimeOffset.UtcNow);

        var first = await handler.Handle(new TelegramAuthCommand(initData), CancellationToken.None);
        first.Token.Should().Be("fake.jwt.token");
        users.Should().HaveCount(1);
        users[0].TelegramId.Should().Be(55667788);

        var second = await handler.Handle(new TelegramAuthCommand(initData), CancellationToken.None);
        second.Token.Should().Be("fake.jwt.token");
        users.Should().HaveCount(1);
    }
}
