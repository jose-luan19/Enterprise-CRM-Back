using System.Collections.Concurrent;
using System.Text;
using Application.Models.Authentication.External;
using Infrastructure.Identity.Stores;
using Microsoft.Extensions.Caching.Distributed;

namespace UnitTests.Infrastructure.Identity.Stores;

public sealed class ExternalRegistrationStoreTests
{
    [Fact]
    public async Task CreateAndConsume_RoundTripsDataAndConsumesItOnce()
    {
        var cache = new TestDistributedCache();
        var store = new ExternalRegistrationStore(cache);
        var data = new ExternalRegistrationData("Northwind", "DOC-123");

        var registrationId = await store.CreateAsync(data, TestContext.Current.CancellationToken);
        var result = await store.ConsumeAsync(registrationId, TestContext.Current.CancellationToken);

        Assert.Equal(64, registrationId.Length);
        Assert.All(registrationId, character => Assert.True(Uri.IsHexDigit(character)));
        Assert.Equal(data, result);
        Assert.Null(await store.ConsumeAsync(registrationId, TestContext.Current.CancellationToken));
        Assert.Equal(TimeSpan.FromMinutes(10), cache.LastOptions?.AbsoluteExpirationRelativeToNow);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-hex")]
    [InlineData("000000000000000000000000000000000000000000000000000000000000000Z")]
    public async Task Consume_InvalidRegistrationId_ReturnsNullWithoutCacheAccess(string? registrationId)
    {
        var cache = new TestDistributedCache();
        var store = new ExternalRegistrationStore(cache);

        var result = await store.ConsumeAsync(registrationId!, TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Equal(0, cache.GetCount);
    }

    [Fact]
    public async Task Consume_UnknownValidRegistrationId_ReturnsNull()
    {
        var store = new ExternalRegistrationStore(new TestDistributedCache());

        var result = await store.ConsumeAsync(new string('A', 64), TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    private sealed class TestDistributedCache : IDistributedCache
    {
        private readonly ConcurrentDictionary<string, byte[]> _values = new();

        public DistributedCacheEntryOptions? LastOptions { get; private set; }
        public int GetCount { get; private set; }

        public byte[]? Get(string key) => _values.TryGetValue(key, out var value) ? value : null;

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            GetCount++;
            return Task.FromResult(Get(key));
        }

        public void Refresh(string key) { }
        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

        public void Remove(string key) => _values.TryRemove(key, out _);
        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            Remove(key);
            return Task.CompletedTask;
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            LastOptions = options;
            _values[key] = value;
        }

        public Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }
    }
}
