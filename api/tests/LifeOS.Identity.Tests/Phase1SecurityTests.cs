using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using LifeOS.Identity.Infrastructure;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace LifeOS.Identity.Tests;

public sealed class Phase1SecurityTests
{
    [Theory]
    [InlineData("javascript:alert(1)", false, false)]
    [InlineData("file:///etc/passwd", false, false)]
    [InlineData("http://169.254.169.254/latest/meta-data", false, false)]
    [InlineData("http://10.0.0.5/hook", false, false)]
    [InlineData("https://169.254.169.254/hook", false, false)]
    [InlineData("http://example.com/callback", false, false)]
    [InlineData("//evil.com/phish", true, false)]
    [InlineData("/insights", true, true)]
    [InlineData("/insights", false, false)]
    [InlineData("http://localhost:4400/signin-lifeos", false, true)]
    [InlineData("https://finplanner.ska97homelab.uk/signin-lifeos", false, true)]
    public void L10_SafeAppUrl_Enforces_Https_Loopback_And_Ssrf_Guards(string url, bool allowRelative, bool expected)
    {
        Assert.Equal(expected, EfAppCatalog.IsSafeAppUrl(url, allowRelative));
    }

    [Fact]
    public async Task L07_Otp_Consumption_Is_Atomic_Under_Concurrency()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var store = new MemoryOtpStore(cache);
        await store.StoreOtpAsync("otp:user", "att:user", "hash-123", TimeSpan.FromMinutes(5));

        var results = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ =>
                store.VerifyOtpAsync("otp:user", "att:user", "hash-123", maxAttempts: 5, consumeOnSuccess: true)));

        Assert.Equal(1, results.Count(r => r == OtpVerificationStatus.Valid));
    }
}
