using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Moq;
using ProhvatApp.Infrastructure.Services;
using Xunit;

namespace ProhvatApp.Application.Tests.Caching;

public class RedisCacheServiceTests
{
    private sealed class FakeDistributedCache : IDistributedCache
    {
        public Dictionary<string, byte[]> Store { get; } = new();
        public bool ThrowOnAccess { get; set; }

        public byte[]? Get(string key)
        {
            if (ThrowOnAccess) throw new InvalidOperationException("Redis unavailable");
            return Store.TryGetValue(key, out var value) ? value : null;
        }

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
            => Task.FromResult(Get(key));

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            if (ThrowOnAccess) throw new InvalidOperationException("Redis unavailable");
            Store[key] = value;
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }

        public void Refresh(string key)
        {
            if (ThrowOnAccess) throw new InvalidOperationException("Redis unavailable");
        }

        public Task RefreshAsync(string key, CancellationToken token = default)
        {
            Refresh(key);
            return Task.CompletedTask;
        }

        public void Remove(string key)
        {
            if (ThrowOnAccess) throw new InvalidOperationException("Redis unavailable");
            Store.Remove(key);
        }

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            Remove(key);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task GetOrCreate_MissThenHit_CallsFactoryOnce_AndReturnsCachedValue()
    {
        var distributed = new FakeDistributedCache();
        var logger = new Mock<ILogger<RedisCacheService>>();
        var service = new RedisCacheService(distributed, logger.Object);
        var factoryCalls = 0;

        Task<string> Factory(CancellationToken _)
        {
            factoryCalls++;
            return Task.FromResult("db-value");
        }

        var first = await service.GetOrCreateAsync("test:key", Factory, TimeSpan.FromMinutes(5));
        var second = await service.GetOrCreateAsync("test:key", Factory, TimeSpan.FromMinutes(5));

        first.Should().Be("db-value");
        second.Should().Be("db-value");
        factoryCalls.Should().Be(1);
        distributed.Store.Should().ContainKey("test:key");
    }

    [Fact]
    public async Task GetAsync_WhenRedisThrows_LogsWarningAndReturnsDefault()
    {
        var distributed = new FakeDistributedCache { ThrowOnAccess = true };
        var logger = new Mock<ILogger<RedisCacheService>>();
        var service = new RedisCacheService(distributed, logger.Object);

        var result = await service.GetAsync<string>("broken:key");
        await service.SetAsync("broken:key", "value", TimeSpan.FromMinutes(1));

        result.Should().BeNull();
        logger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("Redis cache")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenRedisThrows_FallsBackToFactoryWithoutFailure()
    {
        var distributed = new FakeDistributedCache { ThrowOnAccess = true };
        var logger = new Mock<ILogger<RedisCacheService>>();
        var service = new RedisCacheService(distributed, logger.Object);

        var result = await service.GetOrCreateAsync(
            "fallback:key",
            _ => Task.FromResult("db-fallback"),
            TimeSpan.FromMinutes(1));

        result.Should().Be("db-fallback");
        logger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }
}
