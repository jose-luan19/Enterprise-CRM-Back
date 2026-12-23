using System.Security.Cryptography;
using System.Text.Json;
using Application.Interfaces.Store;
using Application.Models.Authentication.External;
using Microsoft.Extensions.Caching.Distributed;

namespace Infrastructure.Identity.Stores;

public sealed class ExternalRegistrationStore(
    IDistributedCache cache) : IExternalRegistrationStore
{
    private const string CacheKeyPrefix = "external-registration:";
    private static readonly TimeSpan RegistrationLifetime =
        TimeSpan.FromMinutes(10);

    public async Task<string> CreateAsync(
        ExternalRegistrationData data,
        CancellationToken cancellationToken = default)
    {
        var registrationId = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));

        var cacheKey = $"{CacheKeyPrefix}{registrationId}";

        var serializedData = JsonSerializer.Serialize(data);

        await cache.SetStringAsync(
            cacheKey,
            serializedData,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = RegistrationLifetime
            },
            cancellationToken);

        return registrationId;
    }

    public async Task<ExternalRegistrationData?> ConsumeAsync(
        string registrationId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(registrationId) ||
            registrationId.Length != 64 ||
            !registrationId.All(Uri.IsHexDigit))
        {
            return null;
        }

        var cacheKey = $"{CacheKeyPrefix}{registrationId}";

        var serializedData = await cache.GetStringAsync(
            cacheKey,
            cancellationToken);

        if (serializedData is null)
            return null;

        await cache.RemoveAsync(cacheKey, cancellationToken);

        return JsonSerializer.Deserialize<ExternalRegistrationData>(
            serializedData);
    }
}
