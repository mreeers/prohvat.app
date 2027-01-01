using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MockQueryable.Moq;
using Moq;
using NetTopologySuite.Geometries;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Rides.Commands;
using ProhvatApp.Application.Rides.Commands.UploadRideGpx;
using ProhvatApp.Application.Rides.DTOs;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;
using Xunit;

namespace ProhvatApp.Application.Tests.Sprint2;

public class Sprint2FeaturesTests
{
    private const string BotToken = "123456:TEST_BOT_TOKEN_FOR_UNIT_TESTS";

    private static Dictionary<string, string> BuildSignedWidgetFields(
        long telegramId,
        string firstName,
        long authDateUnix)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["id"] = telegramId.ToString(),
            ["first_name"] = firstName,
            ["last_name"] = "Rider",
            ["username"] = "rider_alex",
            ["photo_url"] = "https://t.me/i/userpic/320/test.jpg",
            ["auth_date"] = authDateUnix.ToString()
        };

        var dataCheckString = string.Join(
            "\n",
            fields.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value}"));
        var secret = SHA256.HashData(Encoding.UTF8.GetBytes(BotToken));
        var hash = HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(dataCheckString));
        fields["hash"] = Convert.ToHexString(hash).ToLowerInvariant();
        return fields;
    }

    [Fact]
    public void TelegramLoginWidget_ValidSignature_ReturnsUser()
    {
        var authDate = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var fields = BuildSignedWidgetFields(777001, "Alex", authDate);

        var user = TelegramLoginWidgetValidator.Validate(fields, BotToken);

        user.Should().NotBeNull();
        user!.Id.Should().Be(777001);
        user.FirstName.Should().Be("Alex");
        user.Username.Should().Be("rider_alex");
    }

    [Fact]
    public void TelegramLoginWidget_ForgedPayload_ReturnsNull()
    {
        var authDate = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var fields = BuildSignedWidgetFields(777002, "Alex", authDate);
        fields["first_name"] = "Hacker";

        var user = TelegramLoginWidgetValidator.Validate(fields, BotToken);

        user.Should().BeNull();
    }

    [Fact]
    public void TelegramLoginWidget_ExpiredAuthDate_ReturnsNull()
    {
        var expiredAuthDate = DateTimeOffset.UtcNow.AddHours(-25).ToUnixTimeSeconds();
        var fields = BuildSignedWidgetFields(777003, "Alex", expiredAuthDate);

        var user = TelegramLoginWidgetValidator.Validate(fields, BotToken);

        user.Should().BeNull();
    }

    [Fact]
    public void TelegramLoginWidget_WrongBotToken_ReturnsNull()
    {
        var authDate = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var fields = BuildSignedWidgetFields(777004, "Alex", authDate);

        var user = TelegramLoginWidgetValidator.Validate(fields, "999:ANOTHER_BOT_TOKEN");

        user.Should().BeNull();
    }

    [Fact]
    public void HomePrivacy_InsideRadius_ShiftsPointToBoundary()
    {
        var homeLat = 55.7500;
        var homeLng = 37.6000;
        var userId = Guid.Parse("11111111-2222-3333-4444-555555555555");

        var result = HomePrivacyHelper.ApplyHomePrivacy(55.75005, 37.60005, homeLat, homeLng, 1000, userId);

        result.IsMasked.Should().BeTrue();
        result.Latitude.Should().NotBe(55.75005);
        result.Longitude.Should().NotBe(37.60005);
        var distance = HomePrivacyHelper.DistanceMeters(homeLat, homeLng, result.Latitude, result.Longitude);
        distance.Should().BeGreaterThanOrEqualTo(1000);
    }

    [Fact]
    public void HomePrivacy_OutsideRadius_DoesNotChangePoint()
    {
        var userId = Guid.NewGuid();

        var result = HomePrivacyHelper.ApplyHomePrivacy(55.8000, 37.7000, 55.7500, 37.6000, 1000, userId);

        result.IsMasked.Should().BeFalse();
        result.Latitude.Should().Be(55.8000);
        result.Longitude.Should().Be(37.7000);
    }

    [Fact]
    public void HomePrivacy_TrimTrackStartEnd_RemovesHomePoints()
    {
        var points = new List<GpxPointDto>
        {
            new() { Lat = 55.75005, Lng = 37.60005 },
            new() { Lat = 55.75020, Lng = 37.60010 },
            new() { Lat = 55.77000, Lng = 37.61000 },
            new() { Lat = 55.78000, Lng = 37.62000 },
            new() { Lat = 55.75010, Lng = 37.60002 }
        };

        var trimmed = HomePrivacyHelper.TrimTrackStartEnd(points, 55.7500, 37.6000, 1000);

        trimmed.Should().HaveCount(2);
        trimmed.Should().NotContain(p => HomePrivacyHelper.DistanceMeters(55.7500, 37.6000, p.Lat, p.Lng) <= 1000);
    }

    [Fact]
    public async Task UploadRideGpx_OrganizerWithHomeZone_TrimsHomePointsBeforeUpload()
    {
        var organizerId = Guid.NewGuid();
        var rideId = Guid.NewGuid();
        var homeLat = 55.7500;
        var homeLng = 37.6000;

        var ride = new Ride
        {
            Id = rideId,
            OrganizerId = organizerId,
            Title = "Home zone test",
            StartPoint = new Point(homeLng, homeLat) { SRID = 4326 }
        };
        var organizer = new User
        {
            Id = organizerId,
            Name = "Alex",
            Username = "rider_alex",
            HomePrivacyLat = homeLat,
            HomePrivacyLng = homeLng,
            HomePrivacyRadiusMeters = 1000
        };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Rides).Returns(new List<Ride> { ride }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.Users).Returns(new List<User> { organizer }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        byte[] uploadedBytes = Array.Empty<byte>();
        var fileService = new Mock<IFileService>();
        fileService
            .Setup(f => f.UploadFileAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback<Stream, string, string>((stream, _, _) =>
            {
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                uploadedBytes = ms.ToArray();
            })
            .ReturnsAsync("/s3/live-track-trimmed.gpx");

        var allPoints = new List<GpxPointDto>
        {
            new() { Lat = 55.75005, Lng = 37.60005 },
            new() { Lat = 55.75020, Lng = 37.60010 },
            new() { Lat = 55.77000, Lng = 37.61000 },
            new() { Lat = 55.78000, Lng = 37.62000 },
            new() { Lat = 55.75010, Lng = 37.60002 }
        };
        var gpxXml = GpxHelper.BuildGpx("Home zone test", allPoints);
        using var inputStream = new MemoryStream(Encoding.UTF8.GetBytes(gpxXml));

        var handler = new UploadRideGpxCommandHandler(contextMock.Object, fileService.Object);
        var result = await handler.Handle(
            new UploadRideGpxCommand(rideId, organizerId, inputStream, "track.gpx", "application/gpx+xml"),
            CancellationToken.None);

        result.Points.Should().HaveCount(2);
        result.Points.Should().NotContain(p => HomePrivacyHelper.DistanceMeters(homeLat, homeLng, p.Lat, p.Lng) <= 1000);
        var uploadedText = Encoding.UTF8.GetString(uploadedBytes);
        uploadedText.Should().NotContain("55.750050");
        uploadedText.Should().NotContain("55.750100");
        uploadedText.Should().Contain("55.780000");
    }

    [Fact]
    public async Task CheckInRide_MemberOnSite_SavesStatus()
    {
        var rideId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var ride = new Ride { Id = rideId, OrganizerId = Guid.NewGuid(), Title = "Ride" };
        var membership = new RideMember { RideId = rideId, UserId = memberId, Status = MemberStatus.Approved };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Rides).Returns(new List<Ride> { ride }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.RideMembers).Returns(new List<RideMember> { membership }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new CheckInRideCommandHandler(contextMock.Object);
        var result = await handler.Handle(
            new CheckInRideCommand(rideId, memberId, RideCheckInStatus.OnSite),
            CancellationToken.None);

        result.Status.Should().Be("OnSite");
        result.CheckedInAt.Should().NotBeNull();
        membership.CheckInStatus.Should().Be(RideCheckInStatus.OnSite);
        membership.CheckedInAt.Should().NotBeNull();
    }

    [Fact]
    public async Task CheckInRide_MemberLate10_SavesStatus()
    {
        var rideId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var ride = new Ride { Id = rideId, OrganizerId = Guid.NewGuid(), Title = "Ride" };
        var membership = new RideMember { RideId = rideId, UserId = memberId, Status = MemberStatus.Approved };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Rides).Returns(new List<Ride> { ride }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.RideMembers).Returns(new List<RideMember> { membership }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new CheckInRideCommandHandler(contextMock.Object);
        var result = await handler.Handle(
            new CheckInRideCommand(rideId, memberId, RideCheckInStatus.Late10),
            CancellationToken.None);

        result.Status.Should().Be("Late10");
        membership.CheckInStatus.Should().Be(RideCheckInStatus.Late10);
    }

    [Fact]
    public async Task CheckInRide_NonMember_ThrowsUnauthorizedAccessException()
    {
        var rideId = Guid.NewGuid();
        var ride = new Ride { Id = rideId, OrganizerId = Guid.NewGuid(), Title = "Ride" };

        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Rides).Returns(new List<Ride> { ride }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.RideMembers).Returns(new List<RideMember>().AsQueryable().BuildMockDbSet().Object);

        var handler = new CheckInRideCommandHandler(contextMock.Object);

        var act = () => handler.Handle(
            new CheckInRideCommand(rideId, Guid.NewGuid(), RideCheckInStatus.OnSite),
            CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task CheckInRide_OrganizerWithoutMembershipRow_CreatesMembership()
    {
        var rideId = Guid.NewGuid();
        var organizerId = Guid.NewGuid();
        var ride = new Ride { Id = rideId, OrganizerId = organizerId, Title = "Ride" };

        var membersMock = new List<RideMember>().AsQueryable().BuildMockDbSet();
        var contextMock = new Mock<IApplicationDbContext>();
        contextMock.Setup(c => c.Rides).Returns(new List<Ride> { ride }.AsQueryable().BuildMockDbSet().Object);
        contextMock.Setup(c => c.RideMembers).Returns(membersMock.Object);
        contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new CheckInRideCommandHandler(contextMock.Object);
        var result = await handler.Handle(
            new CheckInRideCommand(rideId, organizerId, RideCheckInStatus.OnSite),
            CancellationToken.None);

        result.Status.Should().Be("OnSite");
        membersMock.Verify(m => m.Add(It.Is<RideMember>(rm => rm.UserId == organizerId && rm.CheckInStatus == RideCheckInStatus.OnSite)), Times.Once);
    }
}
