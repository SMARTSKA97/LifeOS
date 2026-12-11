using System.Security.Cryptography;
using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public sealed record ForgotPasswordRequest(string? Email);
public sealed record VerifyOtpRequest(string? Email, string? Otp);
public sealed record ResetPasswordRequest(string? Email, string? Otp, string? NewPassword, string? Confirmation);

/// <summary>
/// Sends a password reset OTP without revealing whether an email is registered.
/// </summary>
public sealed class ForgotPassword(
    IUserAccountStore accounts,
    IOtpStore otpStore,
    IOtpHasher otpHasher,
    IEmailSender emailSender)
{
    private static readonly TimeSpan CooldownWindow = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(10);
    private const string GenericMessage = "If an account exists for that email, a reset code has been sent.";

    public async Task<Result<string>> ExecuteAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (!AccountRules.IsValidEmail(request.Email))
            return Result<string>.Failure("Auth.InvalidEmail", "Please enter a valid email address.");

        var email = request.Email!.Trim().ToLowerInvariant();
        if (!await accounts.EmailExistsAsync(email, cancellationToken))
            return Result<string>.Success(GenericMessage);

        if (!await otpStore.TryAcquireCooldownAsync($"reset-cool:{email}", CooldownWindow, cancellationToken))
            return Result<string>.Success(GenericMessage);

        var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        await otpStore.StoreOtpAsync(
            $"reset-otp:{email}",
            $"reset-otp-attempts:{email}",
            otpHasher.Hash(OtpPurpose.PasswordReset, email, otp),
            OtpLifetime,
            cancellationToken);

        await emailSender.SendAsync(
            new MailMessage(email, "Your password reset code — LifeOS", EmailTemplates.PasswordResetOtp(otp), otp),
            cancellationToken);

        return Result<string>.Success(GenericMessage);
    }
}

/// <summary>
/// Validates a password reset OTP before allowing password entry.
/// </summary>
public sealed class VerifyResetOtp(IOtpStore otpStore, IOtpHasher otpHasher)
{
    public async Task<Result> ExecuteAsync(VerifyOtpRequest request, CancellationToken cancellationToken = default)
    {
        if (!AccountRules.IsValidEmail(request.Email))
            return Result.Failure("Auth.InvalidEmail", "Please enter a valid email address.");

        var otp = request.Otp?.Trim() ?? string.Empty;
        if (otp.Length != AccountRules.OtpLength || !otp.All(char.IsAsciiDigit))
            return Result.Failure("Auth.InvalidOtp", "Invalid or expired verification code.");

        var email = request.Email!.Trim().ToLowerInvariant();
        var status = await otpStore.VerifyOtpAsync(
            $"reset-otp:{email}",
            $"reset-otp-attempts:{email}",
            otpHasher.Hash(OtpPurpose.PasswordReset, email, otp),
            AccountRules.MaxOtpAttempts,
            consumeOnSuccess: false,
            cancellationToken);

        return status switch
        {
            OtpVerificationStatus.Valid => Result.Success(),
            OtpVerificationStatus.TooManyAttempts => Result.Failure("Auth.TooManyAttempts",
                "Too many incorrect attempts. Request a new code."),
            _ => Result.Failure("Auth.InvalidOtp", "Invalid or expired verification code.")
        };
    }
}

/// <summary>
/// Verifies and consumes the reset OTP, updates the password, and revokes existing sessions.
/// </summary>
public sealed class ResetPassword(
    IUserAccountStore accounts,
    IOtpStore otpStore,
    IOtpHasher otpHasher)
{
    public async Task<Result> ExecuteAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (!AccountRules.IsValidEmail(request.Email))
            return Result.Failure("Auth.InvalidEmail", "Please enter a valid email address.");

        if (!AccountRules.IsValidPassword(request.NewPassword))
            return Result.Failure("Auth.InvalidPassword", "Use a password of 15–128 characters.");

        if (!string.Equals(request.NewPassword, request.Confirmation, StringComparison.Ordinal))
            return Result.Failure("Auth.PasswordMismatch", "The passwords do not match.");

        var otp = request.Otp?.Trim() ?? string.Empty;
        if (otp.Length != AccountRules.OtpLength || !otp.All(char.IsAsciiDigit))
            return Result.Failure("Auth.InvalidOtp", "Invalid or expired verification code.");

        var email = request.Email!.Trim().ToLowerInvariant();
        var status = await otpStore.VerifyOtpAsync(
            $"reset-otp:{email}",
            $"reset-otp-attempts:{email}",
            otpHasher.Hash(OtpPurpose.PasswordReset, email, otp),
            AccountRules.MaxOtpAttempts,
            consumeOnSuccess: true,
            cancellationToken);

        if (status == OtpVerificationStatus.TooManyAttempts)
            return Result.Failure("Auth.TooManyAttempts", "Too many incorrect attempts. Request a new code.");

        if (status == OtpVerificationStatus.InvalidOrExpired)
            return Result.Failure("Auth.InvalidOtp", "Invalid or expired verification code.");

        return await accounts.ResetPasswordByEmailAsync(email, request.NewPassword!, cancellationToken);
    }
}
