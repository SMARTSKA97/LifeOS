using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace LifeOS.Identity.Infrastructure;

internal sealed class RedisOtpStore(IConnectionMultiplexer redis) : IOtpStore
{
    private IDatabase Db => redis.GetDatabase();

    public Task<bool> TryAcquireCooldownAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Db.StringSetAsync(key, "1", ttl, When.NotExists);
    }

    public async Task StoreOtpAsync(string otpKey, string attemptsKey, string otpHash, TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Db.StringSetAsync(otpKey, otpHash, ttl);
        await Db.KeyDeleteAsync(attemptsKey);
    }

    public async Task<OtpVerificationStatus> VerifyOtpAsync(
        string otpKey,
        string attemptsKey,
        string expectedHash,
        int maxAttempts,
        bool consumeOnSuccess,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var attempts = (int)await Db.StringIncrementAsync(attemptsKey);
        if (attempts == 1)
            await Db.KeyExpireAsync(attemptsKey, TimeSpan.FromMinutes(10));

        if (attempts > maxAttempts)
        {
            await Db.KeyDeleteAsync(otpKey);
            return OtpVerificationStatus.TooManyAttempts;
        }

        var stored = await Db.StringGetAsync(otpKey);
        if (stored.IsNullOrEmpty || !FixedTimeEquals(stored.ToString(), expectedHash))
            return OtpVerificationStatus.InvalidOrExpired;

        await Db.KeyDeleteAsync(attemptsKey);
        if (consumeOnSuccess)
            await Db.KeyDeleteAsync(otpKey);

        return OtpVerificationStatus.Valid;
    }

    public Task StorePendingRegistrationAsync(string email, PendingRegistration pending, TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Db.StringSetAsync($"reg-data:{email}", JsonSerializer.Serialize(pending), ttl);
    }

    public async Task<PendingRegistration?> GetPendingRegistrationAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var raw = await Db.StringGetAsync($"reg-data:{email}");
        return raw.IsNullOrEmpty ? null : JsonSerializer.Deserialize<PendingRegistration>(raw.ToString());
    }

    public Task RemovePendingRegistrationAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Db.KeyDeleteAsync($"reg-data:{email}");
    }

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}

internal sealed class MemoryOtpStore(IMemoryCache cache) : IOtpStore
{
    private readonly Lock _gate = new();

    public Task<bool> TryAcquireCooldownAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (cache.TryGetValue(key, out _))
                return Task.FromResult(false);

            cache.Set(key, true, ttl);
            return Task.FromResult(true);
        }
    }

    public Task StoreOtpAsync(string otpKey, string attemptsKey, string otpHash, TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            cache.Set(otpKey, otpHash, ttl);
            cache.Remove(attemptsKey);
        }
        return Task.CompletedTask;
    }

    public Task<OtpVerificationStatus> VerifyOtpAsync(
        string otpKey,
        string attemptsKey,
        string expectedHash,
        int maxAttempts,
        bool consumeOnSuccess,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var attempts = cache.GetOrCreate(attemptsKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return 0;
            }) + 1;
            cache.Set(attemptsKey, attempts, TimeSpan.FromMinutes(10));

            if (attempts > maxAttempts)
            {
                cache.Remove(otpKey);
                return Task.FromResult(OtpVerificationStatus.TooManyAttempts);
            }

            if (!cache.TryGetValue<string>(otpKey, out var stored) || string.IsNullOrEmpty(stored) ||
                !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(expectedHash)))
            {
                return Task.FromResult(OtpVerificationStatus.InvalidOrExpired);
            }

            cache.Remove(attemptsKey);
            if (consumeOnSuccess)
                cache.Remove(otpKey);

            return Task.FromResult(OtpVerificationStatus.Valid);
        }
    }

    public Task StorePendingRegistrationAsync(string email, PendingRegistration pending, TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        cache.Set($"reg-data:{email}", pending, ttl);
        return Task.CompletedTask;
    }

    public Task<PendingRegistration?> GetPendingRegistrationAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(cache.TryGetValue<PendingRegistration>($"reg-data:{email}", out var pending) ? pending : null);
    }

    public Task RemovePendingRegistrationAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        cache.Remove($"reg-data:{email}");
        return Task.CompletedTask;
    }
}
