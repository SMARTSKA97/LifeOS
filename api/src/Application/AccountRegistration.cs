using System.Security.Cryptography;
using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public sealed record InitiateRegistrationRequest(
    string? Name,
    DateTime DateOfBirth,
    string? Email,
    string? UserName,
    string? Password,
    string? Confirmation);

public sealed record CompleteRegistrationRequest(string? Email, string? Otp);

/// <summary>
/// Validates registration details, caches hashed pending registration, and emails a verification OTP.
/// </summary>
public sealed class InitiateRegistration(
    IUserAccountStore accounts,
    IOtpStore otpStore,
    IOtpHasher otpHasher,
    IEmailSender emailSender)
{
    private static readonly TimeSpan CooldownWindow = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan RegistrationLifetime = TimeSpan.FromMinutes(10);

    public async Task<Result<string>> ExecuteAsync(InitiateRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        if (!AccountRules.IsValidName(request.Name))
            return Result<string>.Failure("Auth.InvalidName", "Name is required (1–100 characters, no < or >).");

        if (!AccountRules.IsValidDateOfBirth(request.DateOfBirth, DateTime.UtcNow))
            return Result<string>.Failure("Auth.InvalidDob", "Please enter a valid date of birth.");

        if (!AccountRules.IsValidEmail(request.Email))
            return Result<string>.Failure("Auth.InvalidEmail", "Please enter a valid email address.");

        if (!AccountRules.IsValidUsername(request.UserName))
            return Result<string>.Failure("Auth.InvalidUsername",
                "Use 3–32 letters, digits, dots, underscores or hyphens for the username.");

        if (!AccountRules.IsValidPassword(request.Password))
            return Result<string>.Failure("Auth.InvalidPassword", "Use a password of 15–128 characters.");

        if (!string.Equals(request.Password, request.Confirmation, StringComparison.Ordinal))
            return Result<string>.Failure("Auth.PasswordMismatch", "The passwords do not match.");

        var name = request.Name!.Trim();
        var email = request.Email!.Trim().ToLowerInvariant();
        var username = request.UserName!.Trim();

        if (await accounts.EmailExistsAsync(email, cancellationToken))
            return Result<string>.Failure("Auth.EmailTaken", "An account with this email already exists.");

        if (await accounts.UserNameExistsAsync(username, cancellationToken))
            return Result<string>.Failure("Auth.UsernameTaken", "This username is already taken.");

        var passwordError = await accounts.ValidatePasswordAsync(username, email, request.Password!, cancellationToken);
        if (passwordError is not null)
            return Result<string>.Failure("Auth.WeakPassword", passwordError);

        if (!await otpStore.TryAcquireCooldownAsync($"reg-cool:{email}", CooldownWindow, cancellationToken))
            return Result<string>.Failure("Auth.TooSoon", "A code was just sent. Please wait a moment before asking for another.");

        var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var pending = new PendingRegistration(
            name,
            DateTime.SpecifyKind(request.DateOfBirth.Date, DateTimeKind.Utc),
            email,
            username,
            accounts.HashPassword(username, email, request.Password!));

        await otpStore.StorePendingRegistrationAsync(email, pending, RegistrationLifetime, cancellationToken);
        await otpStore.StoreOtpAsync(
            $"reg-otp:{email}",
            $"reg-otp-attempts:{email}",
            otpHasher.Hash(OtpPurpose.Registration, email, otp),
            RegistrationLifetime,
            cancellationToken);

        await emailSender.SendAsync(
            new MailMessage(email, "Verify your email — LifeOS", EmailTemplates.RegistrationOtp(name, otp), otp),
            cancellationToken);

        return Result<string>.Success("Verification code sent to your email.");
    }
}

/// <summary>
/// Verifies the registration OTP and creates the confirmed user account.
/// </summary>
public sealed class CompleteRegistration(
    IUserAccountStore accounts,
    IOtpStore otpStore,
    IOtpHasher otpHasher)
{
    public async Task<Result<PendingRegistration>> ExecuteAsync(
        CompleteRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!AccountRules.IsValidEmail(request.Email))
            return Result<PendingRegistration>.Failure("Auth.InvalidEmail", "Please enter a valid email address.");

        var otp = request.Otp?.Trim() ?? string.Empty;
        if (otp.Length != AccountRules.OtpLength || !otp.All(char.IsAsciiDigit))
            return Result<PendingRegistration>.Failure("Auth.InvalidOtp", "Enter the 6-digit verification code.");

        var email = request.Email!.Trim().ToLowerInvariant();
        var verification = await otpStore.VerifyOtpAsync(
            $"reg-otp:{email}",
            $"reg-otp-attempts:{email}",
            otpHasher.Hash(OtpPurpose.Registration, email, otp),
            AccountRules.MaxOtpAttempts,
            consumeOnSuccess: true,
            cancellationToken);

        if (verification == OtpVerificationStatus.TooManyAttempts)
            return Result<PendingRegistration>.Failure("Auth.TooManyAttempts",
                "Too many incorrect attempts. Please register again to get a new code.");

        if (verification == OtpVerificationStatus.InvalidOrExpired)
            return Result<PendingRegistration>.Failure("Auth.InvalidOtp", "Invalid or expired verification code.");

        var pending = await otpStore.GetPendingRegistrationAsync(email, cancellationToken);
        if (pending is null)
            return Result<PendingRegistration>.Failure("Auth.RegistrationExpired",
                "Registration session expired. Please register again.");

        var created = await accounts.CreateVerifiedUserAsync(pending, cancellationToken);
        if (created.IsFailure)
            return Result<PendingRegistration>.Failure(created.Error!);

        await otpStore.RemovePendingRegistrationAsync(email, cancellationToken);
        return Result<PendingRegistration>.Success(pending);
    }
}
