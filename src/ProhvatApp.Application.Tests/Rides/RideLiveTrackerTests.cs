using System;
using System.Collections.Generic;
using FluentAssertions;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Rides.DTOs;
using ProhvatApp.Application.Rides.Services;
using Xunit;

namespace ProhvatApp.Application.Tests.Rides;

public class RideLiveTrackerTests
{
    [Fact]
    public void UpdateAndGetActivePositions_ShouldIsolateRidesAndStoreTrail()
    {
        var tracker = new InMemoryRideLiveTracker();
        var ride1 = Guid.NewGuid();
        var ride2 = Guid.NewGuid();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        tracker.UpdatePosition(new RiderLivePositionDto
        {
            RideId = ride1,
            UserId = user1,
            Username = "rider_alex",
            Latitude = 55.75580,
            Longitude = 37.61730,
            SpeedKmh = 42.5,
            UpdatedAt = DateTime.UtcNow
        });

        // Moved ~150m north
        tracker.UpdatePosition(new RiderLivePositionDto
        {
            RideId = ride1,
            UserId = user1,
            Username = "rider_alex",
            Latitude = 55.75720,
            Longitude = 37.61730,
            SpeedKmh = 48.0,
            UpdatedAt = DateTime.UtcNow
        });

        tracker.UpdatePosition(new RiderLivePositionDto
        {
            RideId = ride2,
            UserId = user2,
            Username = "ivan_enduro",
            Latitude = 56.83890,
            Longitude = 60.60570,
            UpdatedAt = DateTime.UtcNow
        });

        var ride1Riders = tracker.GetActivePositions(ride1);
        ride1Riders.Should().HaveCount(1);
        ride1Riders[0].Username.Should().Be("rider_alex");
        ride1Riders[0].SpeedKmh.Should().Be(48.0);

        var trail = tracker.GetRiderTrail(ride1, user1);
        trail.Should().HaveCount(2);
    }

    [Fact]
    public void GetActivePositions_ShouldPruneExpiredRiders()
    {
        var tracker = new InMemoryRideLiveTracker();
        var rideId = Guid.NewGuid();
        var staleUser = Guid.NewGuid();
        var activeUser = Guid.NewGuid();

        tracker.UpdatePosition(new RiderLivePositionDto
        {
            RideId = rideId,
            UserId = staleUser,
            Username = "stale_rider",
            Latitude = 55.75,
            Longitude = 37.61,
            UpdatedAt = DateTime.UtcNow.AddMinutes(-10)
        });

        tracker.UpdatePosition(new RiderLivePositionDto
        {
            RideId = rideId,
            UserId = activeUser,
            Username = "active_rider",
            Latitude = 55.76,
            Longitude = 37.62,
            UpdatedAt = DateTime.UtcNow
        });

        var active = tracker.GetActivePositions(rideId, TimeSpan.FromMinutes(5));
        active.Should().HaveCount(1);
        active[0].UserId.Should().Be(activeUser);
    }

    [Fact]
    public void RemoveRider_ShouldRemoveActivePositionAndTrail()
    {
        var tracker = new InMemoryRideLiveTracker();
        var rideId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        tracker.UpdatePosition(new RiderLivePositionDto
        {
            RideId = rideId,
            UserId = userId,
            Username = "rider_alex",
            Latitude = 55.75,
            Longitude = 37.61,
            UpdatedAt = DateTime.UtcNow
        });

        tracker.RemoveRider(rideId, userId).Should().BeTrue();
        tracker.GetActivePositions(rideId).Should().BeEmpty();
        tracker.GetRiderTrail(rideId, userId).Should().BeEmpty();
    }

    [Fact]
    public void BuildGpxFromPoints_ShouldUseInvariantCultureAndParseBack()
    {
        var tracker = new InMemoryRideLiveTracker();
        var points = new List<GpxPointDto>
        {
            new() { Lat = 55.755800, Lng = 37.617300, Ele = 142.5 },
            new() { Lat = 55.765800, Lng = 37.627300 }
        };

        var xml = tracker.BuildGpxFromPoints("Рейд <Эндуро> & Грязь", points);

        xml.Should().Contain(@"lat=""55.755800""");
        xml.Should().Contain(@"lon=""37.617300""");
        xml.Should().NotContain("55,755800");

        var (parsedPoints, distanceKm) = GpxHelper.ParseGpx(xml);
        parsedPoints.Should().HaveCount(2);
        parsedPoints[0].Ele.Should().Be(142.5);
        distanceKm.Should().BeGreaterThan(1.0);
    }
}
