using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ProhvatApp.Infrastructure.Services;

public class MinioFileService : IFileService
{
    private static readonly SemaphoreSlim BucketInitLock = new(1, 1);
    private static volatile bool _bucketInitialized;

    private readonly IAmazonS3 _s3Client;
    private readonly string _bucketName;
    private readonly string _endpointUrl;

    public MinioFileService(IConfiguration configuration)
    {
        var s3Config = new AmazonS3Config
        {
            ServiceURL = configuration["S3Storage:Endpoint"],
            ForcePathStyle = true, // Required for MinIO
            AuthenticationRegion = "us-east-1", // Avoid AWS region/IMDS lookup hangs
            Timeout = TimeSpan.FromSeconds(15),
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };

        _s3Client = new AmazonS3Client(
            configuration["S3Storage:AccessKey"],
            configuration["S3Storage:SecretKey"],
            s3Config
        );

        _bucketName = configuration["S3Storage:BucketName"] ?? "prohvat";
        _endpointUrl = (configuration["S3Storage:PublicEndpoint"] ?? configuration["S3Storage:Endpoint"] ?? "http://localhost:9000").TrimEnd('/');
    }

    public async Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType)
    {
        await EnsureBucketExistsAsync();

        var uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(fileName)}";

        if (fileStream.CanSeek)
        {
            fileStream.Position = 0;
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var putRequest = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = uniqueFileName,
            InputStream = fileStream,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            AutoCloseStream = false,
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        };

        await _s3Client.PutObjectAsync(putRequest, cts.Token);

        return $"{_endpointUrl}/{_bucketName}/{uniqueFileName}";
    }

    private async Task EnsureBucketExistsAsync()
    {
        if (_bucketInitialized)
            return;

        await BucketInitLock.WaitAsync();
        try
        {
            if (_bucketInitialized)
                return;

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var bucketExists = await AmazonS3Util.DoesS3BucketExistV2Async(_s3Client, _bucketName);
            if (!bucketExists)
            {
                await _s3Client.PutBucketAsync(new PutBucketRequest
                {
                    BucketName = _bucketName,
                    UseClientRegion = true
                }, cts.Token);

                var policy = $@"{{
                  ""Version"": ""2012-10-17"",
                  ""Statement"": [
                    {{
                      ""Action"": [""s3:GetObject""],
                      ""Effect"": ""Allow"",
                      ""Principal"": {{""AWS"": [""*""]}},
                      ""Resource"": [""arn:aws:s3:::{_bucketName}/*""]
                    }}
                  ]
                }}";

                await _s3Client.PutBucketPolicyAsync(new PutBucketPolicyRequest
                {
                    BucketName = _bucketName,
                    Policy = policy
                }, cts.Token);
            }

            _bucketInitialized = true;
        }
        finally
        {
            BucketInitLock.Release();
        }
    }
}
