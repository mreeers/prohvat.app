using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MediatR;
using MockQueryable.Moq;
using Moq;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Sos.Commands;
using ProhvatApp.Application.Sos.DTOs;
using ProhvatApp.Domain.Entities;
using Xunit;

namespace ProhvatApp.Application.Tests.Sos;

public class ProcessIncomingSmsSosCommandTests
{
    private readonly Mock<IApplicationDbContext> _contextMock;
    private readonly Mock<IMediator> _mediatorMock;
    private readonly ProcessIncomingSmsSosCommandHandler _handler;

    public ProcessIncomingSmsSosCommandTests()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _mediatorMock = new Mock<IMediator>();
        _handler = new ProcessIncomingSmsSosCommandHandler(_contextMock.Object, _mediatorMock.Object);
    }

    [Fact]
    public async Task Handle_ShouldParseCompactGuidAndProblemCode()
    {
        var userId = Guid.NewGuid();
        var users = new List<User>
        {
            new() { Id = userId, Name = "Alex", Email = "alex@prohvat.app", Username = "rider_alex" }
        }.AsQueryable().BuildMockDbSet();

        _contextMock.Setup(c => c.Users).Returns(users.Object);

        CreateSosSignalCommand? captured = null;
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<CreateSosSignalCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<SosSignalDto>, CancellationToken>((req, _) => captured = req as CreateSosSignalCommand)
            .ReturnsAsync(new SosSignalDto { Id = Guid.NewGuid(), UserId = userId, Source = "SMS", ProblemCode = "INJURY" });

        var sms = $"SOS_{userId:N}_55.75580_37.61730_INJURY";
        var result = await _handler.Handle(new ProcessIncomingSmsSosCommand(sms, "+79991234567"), CancellationToken.None);

        result.Should().NotBeNull();
        captured.Should().NotBeNull();
        captured!.UserId.Should().Be(userId);
        captured.Latitude.Should().BeApproximately(55.75580, 0.00001);
        captured.Longitude.Should().BeApproximately(37.61730, 0.00001);
        captured.ProblemCode.Should().Be("INJURY");
        captured.Source.Should().Be("SMS");
        captured.Message.Should().Contain("[Офлайн SMS]");
        captured.Message.Should().Contain("+79991234567");
    }

    [Fact]
    public async Task Handle_ShouldParseStandardGuidNumericCodeAndExtraComment()
    {
        var userId = Guid.NewGuid();
        var users = new List<User>
        {
            new() { Id = userId, Name = "Ivan", Email = "ivan@prohvat.app", Username = "ivan_enduro" }
        }.AsQueryable().BuildMockDbSet();

        _contextMock.Setup(c => c.Users).Returns(users.Object);

        CreateSosSignalCommand? captured = null;
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<CreateSosSignalCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<SosSignalDto>, CancellationToken>((req, _) => captured = req as CreateSosSignalCommand)
            .ReturnsAsync(new SosSignalDto { Id = Guid.NewGuid(), UserId = userId, Source = "SMS", ProblemCode = "STUCK" });

        var sms = $"SOS_{userId}_56.8389_60.6057_2_Застрял в болоте";
        await _handler.Handle(new ProcessIncomingSmsSosCommand(sms), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.UserId.Should().Be(userId);
        captured.Latitude.Should().BeApproximately(56.8389, 0.00001);
        captured.Longitude.Should().BeApproximately(60.6057, 0.00001);
        captured.ProblemCode.Should().Be("STUCK");
        captured.Source.Should().Be("SMS");
        captured.Message.Should().Contain("Застрял в болоте");
    }

    [Theory]
    [InlineData("")]
    [InlineData("HELLO WORLD")]
    [InlineData("SOS_not-a-guid_55.75_37.61_INJURY")]
    [InlineData("SOS_11111111-1111-1111-1111-111111111111_99.0_37.61_INJURY")]
    [InlineData("SOS_11111111-1111-1111-1111-111111111111_55.75_190.0_INJURY")]
    public async Task Handle_ShouldThrowArgumentException_ForInvalidSmsPayload(string rawSms)
    {
        var act = () => _handler.Handle(new ProcessIncomingSmsSosCommand(rawSms), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
