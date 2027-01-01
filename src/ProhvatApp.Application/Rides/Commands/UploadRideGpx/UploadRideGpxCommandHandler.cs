using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Rides.Commands.UploadRideGpx;

public class UploadRideGpxCommandHandler : IRequestHandler<UploadRideGpxCommand, UploadRideGpxResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileService _fileService;
    private readonly IAchievementEvaluator? _achievementEvaluator;

    public UploadRideGpxCommandHandler(
        IApplicationDbContext context,
        IFileService fileService,
        IAchievementEvaluator? achievementEvaluator = null)
    {
        _context = context;
        _fileService = fileService;
        _achievementEvaluator = achievementEvaluator;
    }

    public async Task<UploadRideGpxResult> Handle(UploadRideGpxCommand request, CancellationToken cancellationToken)
    {
        var ride = await _context.Rides.FirstOrDefaultAsync(r => r.Id == request.RideId, cancellationToken);
        if (ride == null)
        {
            throw new KeyNotFoundException($"Ride with id {request.RideId} not found");
        }

        if (ride.OrganizerId != request.UserId)
        {
            throw new UnauthorizedAccessException("Only the ride organizer can upload GPX tracks");
        }

        using var memoryStream = new MemoryStream();
        await request.FileStream.CopyToAsync(memoryStream, cancellationToken);
        var bytes = memoryStream.ToArray();

        var gpxXml = Encoding.UTF8.GetString(bytes);
        var (points, distanceKm) = GpxHelper.ParseGpx(gpxXml);

        var organizer = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == ride.OrganizerId, cancellationToken);

        var uploadBytes = bytes;
        var resultPoints = points;
        var resultDistance = distanceKm;

        if (organizer != null && HomePrivacyHelper.IsActive(organizer.HomePrivacyLat, organizer.HomePrivacyLng, organizer.HomePrivacyRadiusMeters))
        {
            var trimmed = HomePrivacyHelper.TrimTrackStartEnd(
                points,
                organizer.HomePrivacyLat,
                organizer.HomePrivacyLng,
                organizer.HomePrivacyRadiusMeters);

            if (trimmed.Count != points.Count)
            {
                resultPoints = trimmed;
                resultDistance = Math.Round(GpxHelper.CalculateTotalDistanceKm(trimmed), 2);
                var sanitizedXml = GpxHelper.BuildGpx(
                    System.IO.Path.GetFileNameWithoutExtension(request.FileName),
                    trimmed);
                uploadBytes = Encoding.UTF8.GetBytes(sanitizedXml);
            }
        }

        using var uploadStream = new MemoryStream(uploadBytes);
        var fileUrl = await _fileService.UploadFileAsync(uploadStream, request.FileName, request.ContentType);

        ride.GpxTrackPath = fileUrl;
        await _context.SaveChangesAsync(cancellationToken);

        if (_achievementEvaluator != null)
        {
            try { await _achievementEvaluator.EvaluateGpxTrackAsync(request.UserId, resultDistance, cancellationToken); }
            catch { }
        }

        return new UploadRideGpxResult(fileUrl, resultDistance, resultPoints);
    }
}
