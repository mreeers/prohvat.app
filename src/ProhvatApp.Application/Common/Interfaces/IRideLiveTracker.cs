using System;
using System.Collections.Generic;
using ProhvatApp.Application.Rides.DTOs;

namespace ProhvatApp.Application.Common.Interfaces;

public interface IRideLiveTracker
{
    void UpdatePosition(RiderLivePositionDto position);
    IReadOnlyList<RiderLivePositionDto> GetActivePositions(Guid rideId, TimeSpan? maxAge = null);
    IReadOnlyList<GpxPointDto> GetRiderTrail(Guid rideId, Guid userId);
    bool RemoveRider(Guid rideId, Guid userId);
    string BuildGpxFromPoints(string rideTitle, IReadOnlyList<GpxPointDto> points);
}
