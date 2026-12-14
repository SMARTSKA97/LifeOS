using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace LifeOS.Identity.Infrastructure;

internal sealed class RedisOtpStore(
    IConnectionMultiplexer redis,
    MemoryOtpStore fallback,
    ILogger<RedisOtpStore> logger) : IOtpStore
{
    private bool UseFallback => !redis.IsConnected;
    private IDatabase Db => redis.GetDatabase();

    public async Task<bool> TryAcquireCooldownAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (UseFallback) return await fallback.TryAcquireCooldownAsync(key, ttl, cancellationToken);
        try
        {
            return await Db.StringSetAsync(key, "1", ttl, When.NotExists);
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Redis unavailable for cooldown check; using in-memory fallback.");
            return await fallback.TryAcquireCooldownAsync(key, ttl, cancellationToken);
        }
    }

    public async Task StoreOtpAsync(string otpKey, string attemptsKey, string otpHash, TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (UseFallback)
        {
            await fallback.StoreOtpAsync(otpKey, attemptsKey, otpHash, ttl, cancellationToken);
            return;
        }
        try
        {
            await Db.StringSetAsync(otpKey, otpHash, ttl);
            await Db.KeyDeleteAsync(attemptsKey);
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Redis unavailable for StoreOtpAsync; using in-memory fallback.");
            await fallback.StoreOtpAsync(otpKey, attemptsKey, otpHash, ttl, cancellationToken);
        }
    }

    private const string VerifyOtpLua = """
        local attempts = redis.call('INCR', KEYS[2])
        if attempts == 1 then
            redis.call('EXPIRE', KEYS[2], 600)
        end
        if attempts > tonumber(ARGV[2]) then
            redis.call('DEL', KEYS[1])
            return 2
        end
        local stored = redis.call('GET', KEYS[1])
        if not stored or stored ~= ARGV[1] then
            return 1
        end
        redis.call('DEL', KEYS[2])
        if tonumber(ARGV[3]) == 1 then
            redis.call('DEL', KEYS[1])
        end
        return 0
        """;

    public async Task<OtpVerificationStatus> VerifyOtpAsync(
        string otpKey,
        string attemptsKey,
        string expectedHash,
        int maxAttempts,
        bool consumeOnSuccess,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (UseFallback)
            return await fallback.VerifyOtpAsync(otpKey, attemptsKey, expectedHash, maxAttempts, consumeOnSuccess, cancellationToken);

        try
        {
            var code = (int)await Db.ScriptEvaluateAsync(
                VerifyOtpLua,
                [(RedisKey)otpKey, (RedisKey)attemptsKey],
                [expectedHash, maxAttempts, consumeOnSuccess ? 1 : 0]);

            return code switch
            {
                0 => OtpVerificationStatus.Valid,
                2 => OtpVerificationStatus.TooManyAttempts,
                _ => OtpVerificationStatus.InvalidOrExpired
            };
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Redis unavailable for VerifyOtpAsync; using in-memory fallback.");
            return await fallback.VerifyOtpAsync(otpKey, attemptsKey, expectedHash, maxAttempts, consumeOnSuccess, cancellationToken);
        }
    }

    public async Task StorePendingRegistrationAsync(string email, PendingRegistration pending, TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (UseFallback)
        {
            await fallback.StorePendingRegistrationAsync(email, pending, ttl, cancellationToken);
            return;
        }
        try
        {
            await Db.StringSetAsync($"reg-data:{email}", JsonSerializer.Serialize(pending), ttl);
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Redis unavailable for StorePendingRegistrationAsync; using in-memory fallback.");
            await fallback.StorePendingRegistrationAsync(email, pending, ttl, cancellationToken);
        }
    }

    public async Task<PendingRegistration?> GetPendingRegistrationAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (UseFallback)
            return await fallback.GetPendingRegistrationAsync(email, cancellationToken);

        try
        {
            var raw = await Db.StringGetAsync($"reg-data:{email}");
            return raw.IsNullOrEmpty ? null : JsonSerializer.Deserialize<PendingRegistration>(raw.ToString());
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Redis unavailable for GetPendingRegistrationAsync; using in-memory fallback.");
            return await fallback.GetPendingRegistrationAsync(email, cancellationToken);
        }
    }

    public async Task RemovePendingRegistrationAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (UseFallback)
        {
            await fallback.RemovePendingRegistrationAsync(email, cancellationToken);
            return;
        }
        try
        {
            await Db.KeyDeleteAsync($"reg-data:{email}");
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Redis unavailable for RemovePendingRegistrationAsync; using in-memory fallback.");
            await fallback.RemovePendingRegistrationAsync(email, cancellationToken);
        }
    }

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}

public sealed class MemoryOtpStore(IMemoryCache cache) : IOtpStore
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
