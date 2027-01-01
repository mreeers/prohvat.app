using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Social.Commands;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;
using Xunit;

namespace ProhvatApp.Application.Tests.Sprint3;

public class Sprint3FeaturesTests
{
    [Fact]
    public async Task CreateContentReport_ValidRequest_SavesReport()
    {
        var reporterId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var reportsMock = new List<ContentReport>().AsQueryable().BuildMockDbSet();
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.ContentReports).Returns(reportsMock.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new CreateContentReportCommandHandler(contextMock.Object);

        var reportId = await handler.Handle(
            new CreateContentReportCommand(reporterId, ContentReportTargetType.Ride, targetId, "  Спам  ", "  details  "),
            CancellationToken.None);

        reportId.Should().NotBe(Guid.Empty);
        reportsMock.Verify(
            d => d.Add(It.Is<ContentReport>(r =>
                r.Id == reportId &&
                r.ReporterUserId == reporterId &&
                r.TargetType == ContentReportTargetType.Ride &&
                r.TargetId == targetId &&
                r.Reason == "Спам" &&
                r.Details == "details" &&
                !r.IsResolved)),
            Times.Once);
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateContentReport_EmptyReason_ThrowsArgumentException()
    {
        var reportsMock = new List<ContentReport>().AsQueryable().BuildMockDbSet();
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.ContentReports).Returns(reportsMock.Object);

        var handler = new CreateContentReportCommandHandler(contextMock.Object);

        var act = () => handler.Handle(
            new CreateContentReportCommand(Guid.NewGuid(), ContentReportTargetType.Spot, Guid.NewGuid(), "   "),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateContentReport_ReportSelf_ThrowsArgumentException()
    {
        var reporterId = Guid.NewGuid();
        var reportsMock = new List<ContentReport>().AsQueryable().BuildMockDbSet();
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.ContentReports).Returns(reportsMock.Object);

        var handler = new CreateContentReportCommandHandler(contextMock.Object);

        var act = () => handler.Handle(
            new CreateContentReportCommand(reporterId, ContentReportTargetType.User, reporterId, "Спам"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
