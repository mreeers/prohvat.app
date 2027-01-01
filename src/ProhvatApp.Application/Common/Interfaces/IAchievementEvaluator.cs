using System;
using System.Threading;
using System.Threading.Tasks;

namespace ProhvatApp.Application.Common.Interfaces;

public interface IAchievementEvaluator
{
    Task EvaluateRideCreatedAsync(Guid userId, CancellationToken cancellationToken = default);
    Task EvaluateGarageAsync(Guid userId, CancellationToken cancellationToken = default);
    Task EvaluateGpxTrackAsync(Guid userId, double distanceKm, CancellationToken cancellationToken = default);
    Task EvaluateVehicleLogAsync(Guid userId, string title, string content, CancellationToken cancellationToken = default);
}
