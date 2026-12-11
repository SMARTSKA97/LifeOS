using System.Security.Cryptography;
using System.Text;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Infrastructure;

/// <summary>
/// Computes keyed HMAC-SHA256 digests for one-time codes using a derived sub-key.
/// </summary>
public sealed class HmacOtpHasher : IOtpHasher
{
    private readonly byte[] _subKey;

    public HmacOtpHasher(string? secret)
    {
        var material = string.IsNullOrWhiteSpace(secret)
            ? RandomNumberGenerator.GetBytes(32)
            : Encoding.UTF8.GetBytes("lifeos-otp-v1|" + secret);
        _subKey = SHA256.HashData(material);
    }

    public string Hash(OtpPurpose purpose, string email, string otp)
    {
        using var hmac = new HMACSHA256(_subKey);
        var payload = $"{purpose}|{email.Trim().ToLowerInvariant()}|{otp.Trim()}";
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
    }
}
