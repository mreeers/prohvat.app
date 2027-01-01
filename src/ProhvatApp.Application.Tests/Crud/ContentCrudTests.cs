using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Interactions.Commands.DeleteComment;
using ProhvatApp.Application.Rides.Commands;
using ProhvatApp.Application.Spots.Commands;
using ProhvatApp.Application.Vehicles.Commands;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;
using Xunit;

namespace ProhvatApp.Application.Tests.Crud;

public class ContentCrudTests
{
    private static Mock<IApplicationDbContext> CreateContext()
    {
        var mock = new Mock<IApplicationDbContext>();
        mock.Setup(c => c.Rides).Returns(new List<Ride>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.RideMembers).Returns(new List<RideMember>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.RideInvites).Returns(new List<RideInvite>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.RideReviews).Returns(new List<RideReview>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.Conversations).Returns(new List<Conversation>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.ChatMessages).Returns(new List<ChatMessage>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.ConversationParticipants).Returns(new List<ConversationParticipant>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.Comments).Returns(new List<Comment>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.Likes).Returns(new List<Like>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.Spots).Returns(new List<Spot>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.Vehicles).Returns(new List<Vehicle>().AsQueryable().BuildMockDbSet().Object);
        mock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return mock;
    }

    [Fact]
    public async Task UpdateRide_ForeignUser_ThrowsUnauthorizedAccessException()
    {
        var rideId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var intruderId = Guid.NewGuid();
        var ctx = CreateContext();
        var rides = new List<Ride>
        {
            new()
            {
                Id = rideId,
                OrganizerId = ownerId,
                Title = "Old title",
                Description = "Old description",
                EventDate = DateTime.UtcNow.AddDays(1),
                Complexity = ComplexityType.Light,
                MaxMembers = 5
            }
        };
        ctx.Setup(c => c.Rides).Returns(rides.AsQueryable().BuildMockDbSet().Object);

        var handler = new UpdateRideCommandHandler(ctx.Object);

        var act = () => handler.Handle(
            new UpdateRideCommand(rideId, intruderId, "Hacked", "desc", DateTime.UtcNow.AddDays(2), ComplexityType.Hard, 2),
            CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        rides[0].Title.Should().Be("Old title");
    }

    [Fact]
    public async Task UpdateRide_Owner_UpdatesFields()
    {
        var rideId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var ctx = CreateContext();
        var rides = new List<Ride>
        {
            new()
            {
                Id = rideId,
                OrganizerId = ownerId,
                Title = "Old title",
                Description = "Old description",
                EventDate = DateTime.UtcNow.AddDays(1),
                Complexity = ComplexityType.Light,
                MaxMembers = 5
            }
        };
        ctx.Setup(c => c.Rides).Returns(rides.AsQueryable().BuildMockDbSet().Object);

        var newDate = DateTime.UtcNow.AddDays(3);
        var handler = new UpdateRideCommandHandler(ctx.Object);

        var result = await handler.Handle(
            new UpdateRideCommand(rideId, ownerId, "  New title  ", "New desc", newDate, ComplexityType.Hard, 8),
            CancellationToken.None);

        result.Should().BeTrue();
        rides[0].Title.Should().Be("New title");
        rides[0].Description.Should().Be("New desc");
        rides[0].EventDate.Should().Be(newDate);
        rides[0].Complexity.Should().Be(ComplexityType.Hard);
        rides[0].MaxMembers.Should().Be(8);
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteRide_ForeignUser_ThrowsUnauthorizedAccessException()
    {
        var rideId = Guid.NewGuid();
        var ctx = CreateContext();
        var rides = new List<Ride> { new() { Id = rideId, OrganizerId = Guid.NewGuid(), Title = "Ride" } };
        ctx.Setup(c => c.Rides).Returns(rides.AsQueryable().BuildMockDbSet().Object);

        var handler = new DeleteRideCommandHandler(ctx.Object);

        var act = () => handler.Handle(new DeleteRideCommand(rideId, Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteRide_MissingRide_ThrowsKeyNotFoundException()
    {
        var ctx = CreateContext();
        var handler = new DeleteRideCommandHandler(ctx.Object);

        var act = () => handler.Handle(new DeleteRideCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task DeleteRide_Owner_DeletesRideAndRelatedRecords()
    {
        var rideId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var ctx = CreateContext();
        var rides = new List<Ride>
        {
            new()
            {
                Id = rideId,
                OrganizerId = ownerId,
                Title = "Ride",
                StartPoint = new NetTopologySuite.Geometries.Point(37.6, 55.7) { SRID = 4326 }
            }
        };
        var members = new List<RideMember>
        {
            new() { RideId = rideId, UserId = ownerId },
            new() { RideId = rideId, UserId = Guid.NewGuid() }
        };
        ctx.Setup(c => c.Rides).Returns(rides.AsQueryable().BuildMockDbSet().Object);
        ctx.Setup(c => c.RideMembers).Returns(members.AsQueryable().BuildMockDbSet().Object);

        var handler = new DeleteRideCommandHandler(ctx.Object);

        var result = await handler.Handle(new DeleteRideCommand(rideId, ownerId), CancellationToken.None);

        result.Should().BeTrue();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LeaveRide_Member_RemovesMembership()
    {
        var rideId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var ctx = CreateContext();
        var rides = new List<Ride> { new() { Id = rideId, OrganizerId = Guid.NewGuid(), Title = "Ride" } };
        var members = new List<RideMember>
        {
            new() { RideId = rideId, UserId = memberId },
            new() { RideId = rideId, UserId = Guid.NewGuid() }
        };
        ctx.Setup(c => c.Rides).Returns(rides.AsQueryable().BuildMockDbSet().Object);
        ctx.Setup(c => c.RideMembers).Returns(members.AsQueryable().BuildMockDbSet().Object);

        var handler = new LeaveRideCommandHandler(ctx.Object);

        var result = await handler.Handle(new LeaveRideCommand(rideId, memberId), CancellationToken.None);

        result.Should().BeTrue();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LeaveRide_Organizer_ThrowsArgumentException()
    {
        var rideId = Guid.NewGuid();
        var organizerId = Guid.NewGuid();
        var ctx = CreateContext();
        ctx.Setup(c => c.Rides).Returns(
            new List<Ride> { new() { Id = rideId, OrganizerId = organizerId, Title = "Ride" } }
                .AsQueryable().BuildMockDbSet().Object);

        var handler = new LeaveRideCommandHandler(ctx.Object);

        var act = () => handler.Handle(new LeaveRideCommand(rideId, organizerId), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task DeleteSpot_ForeignUser_ThrowsUnauthorizedAccessException()
    {
        var spotId = Guid.NewGuid();
        var ctx = CreateContext();
        var spots = new List<Spot>
        {
            new()
            {
                Id = spotId,
                CreatorId = Guid.NewGuid(),
                Title = "Trail",
                Location = new NetTopologySuite.Geometries.Point(37.6, 55.7) { SRID = 4326 }
            }
        };
        ctx.Setup(c => c.Spots).Returns(spots.AsQueryable().BuildMockDbSet().Object);

        var handler = new DeleteSpotCommandHandler(ctx.Object);

        var act = () => handler.Handle(new DeleteSpotCommand(spotId, Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteSpot_Owner_DeletesSpot()
    {
        var spotId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var ctx = CreateContext();
        var spots = new List<Spot>
        {
            new()
            {
                Id = spotId,
                CreatorId = ownerId,
                Title = "Trail",
                Location = new NetTopologySuite.Geometries.Point(37.6, 55.7) { SRID = 4326 }
            }
        };
        ctx.Setup(c => c.Spots).Returns(spots.AsQueryable().BuildMockDbSet().Object);

        var handler = new DeleteSpotCommandHandler(ctx.Object);

        var result = await handler.Handle(new DeleteSpotCommand(spotId, ownerId), CancellationToken.None);

        result.Should().BeTrue();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteVehicle_ForeignUser_ThrowsUnauthorizedAccessException()
    {
        var vehicleId = Guid.NewGuid();
        var ctx = CreateContext();
        ctx.Setup(c => c.Vehicles).Returns(
            new List<Vehicle> { new() { Id = vehicleId, UserId = Guid.NewGuid(), Brand = "KTM", Model = "EXC" } }
                .AsQueryable().BuildMockDbSet().Object);
        var logRepo = new Mock<IVehicleLogRepository>();

        var handler = new DeleteVehicleCommandHandler(ctx.Object, logRepo.Object);

        var act = () => handler.Handle(new DeleteVehicleCommand(vehicleId, Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        logRepo.Verify(r => r.DeleteByVehicleIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteVehicle_Owner_DeletesVehicleAndLogs()
    {
        var vehicleId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var ctx = CreateContext();
        ctx.Setup(c => c.Vehicles).Returns(
            new List<Vehicle> { new() { Id = vehicleId, UserId = ownerId, Brand = "KTM", Model = "EXC" } }
                .AsQueryable().BuildMockDbSet().Object);
        var logRepo = new Mock<IVehicleLogRepository>();

        var handler = new DeleteVehicleCommandHandler(ctx.Object, logRepo.Object);

        var result = await handler.Handle(new DeleteVehicleCommand(vehicleId, ownerId), CancellationToken.None);

        result.Should().BeTrue();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        logRepo.Verify(r => r.DeleteByVehicleIdAsync(vehicleId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteComment_ForeignUser_ThrowsUnauthorizedAccessException()
    {
        var commentId = Guid.NewGuid();
        var ctx = CreateContext();
        var comments = new List<Comment>
        {
            new() { Id = commentId, UserId = Guid.NewGuid(), Text = "Comment", TargetId = Guid.NewGuid(), TargetType = TargetType.Ride }
        };
        ctx.Setup(c => c.Comments).Returns(comments.AsQueryable().BuildMockDbSet().Object);

        var handler = new DeleteCommentCommandHandler(ctx.Object);

        var act = () => handler.Handle(new DeleteCommentCommand(commentId, Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteComment_Owner_DeletesComment()
    {
        var commentId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var ctx = CreateContext();
        var comments = new List<Comment>
        {
            new() { Id = commentId, UserId = ownerId, Text = "Comment", TargetId = Guid.NewGuid(), TargetType = TargetType.Ride }
        };
        ctx.Setup(c => c.Comments).Returns(comments.AsQueryable().BuildMockDbSet().Object);

        var handler = new DeleteCommentCommandHandler(ctx.Object);

        var result = await handler.Handle(new DeleteCommentCommand(commentId, ownerId), CancellationToken.None);

        result.Should().BeTrue();
        ctx.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
