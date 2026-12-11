using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

/// <summary>
/// Result of verifying a one-time code against the OTP store.
/// </summary>
public enum OtpVerificationStatus
{
    Valid,
    InvalidOrExpired,
    TooManyAttempts
}

/// <summary>
/// Gateway for user account persistence, credential verification, and password resets.
/// </summary>
public interface IUserAccountStore
{
    Task<bool> TrySignInAsync(string identifier, string password, CancellationToken cancellationToken = default);
    Task<SignInStatus> SignInWithTwoFactorCheckAsync(string identifier, string password, CancellationToken cancellationToken = default) =>
        TrySignInAsync(identifier, password, cancellationToken)
            .ContinueWith(t => t.Result ? SignInStatus.Succeeded : SignInStatus.InvalidCredentials, cancellationToken);
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> UserNameExistsAsync(string username, CancellationToken cancellationToken = default);
    Task<string?> ValidatePasswordAsync(string username, string email, string password, CancellationToken cancellationToken = default);
    string HashPassword(string username, string email, string password);
    Task<Result> CreateVerifiedUserAsync(PendingRegistration registration, CancellationToken cancellationToken = default);
    Task<Result> ResetPasswordByEmailAsync(string email, string newPassword, CancellationToken cancellationToken = default);
}

/// <summary>
/// Keyed HMAC-SHA256 hasher for one-time verification codes.
/// </summary>
public interface IOtpHasher
{
    string Hash(OtpPurpose purpose, string email, string otp);
}

/// <summary>
/// Store for pending registrations, OTP hashes, cooldowns, and attempt counters.
/// </summary>
public interface IOtpStore
{
    Task<bool> TryAcquireCooldownAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task StoreOtpAsync(string otpKey, string attemptsKey, string otpHash, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task<OtpVerificationStatus> VerifyOtpAsync(
        string otpKey,
        string attemptsKey,
        string expectedHash,
        int maxAttempts,
        bool consumeOnSuccess,
        CancellationToken cancellationToken = default);
    Task StorePendingRegistrationAsync(string email, PendingRegistration pending, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task<PendingRegistration?> GetPendingRegistrationAsync(string email, CancellationToken cancellationToken = default);
    Task RemovePendingRegistrationAsync(string email, CancellationToken cancellationToken = default);
}

/// <summary>
/// Transactional email delivery gateway.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(MailMessage message, CancellationToken cancellationToken = default);
}
