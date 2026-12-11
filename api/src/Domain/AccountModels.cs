namespace LifeOS.Identity.Domain;

/// <summary>
/// Identifies the security context for a one-time verification code.
/// </summary>
public enum OtpPurpose
{
    Registration,
    PasswordReset
}

/// <summary>
/// Pending registration state held until email ownership is verified via OTP.
/// </summary>
public sealed record PendingRegistration(
    string Name,
    DateTime DateOfBirth,
    string Email,
    string UserName,
    string PasswordHash);

/// <summary>
/// Outbound transactional email message.
/// </summary>
public sealed record MailMessage(string To, string Subject, string HtmlBody, string? DebugCode = null);

/// <summary>
/// Domain validation rules for LifeOS identity accounts.
/// </summary>
public static class AccountRules
{
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 32;
    public const int MinPasswordLength = 15;
    public const int MaxPasswordLength = 128;
    public const int MaxNameLength = 100;
    public const int MaxEmailLength = 254;
    public const int OtpLength = 6;
    public const int MaxOtpAttempts = 5;

    public static bool IsValidUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username)) return false;
        var trimmed = username.Trim();
        return trimmed.Length is >= MinUsernameLength and <= MaxUsernameLength &&
               trimmed.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');
    }

    public static bool IsValidName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var trimmed = name.Trim();
        return trimmed.Length is >= 1 and <= MaxNameLength &&
               trimmed.IndexOfAny(['<', '>']) < 0;
    }

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var trimmed = email.Trim();
        if (trimmed.Length > MaxEmailLength) return false;
        var at = trimmed.IndexOf('@');
        if (at <= 0 || at == trimmed.Length - 1) return false;
        var domain = trimmed[(at + 1)..];
        return domain.Contains('.', StringComparison.Ordinal) &&
               !domain.StartsWith('.') &&
               !domain.EndsWith('.') &&
               !trimmed.Any(char.IsWhiteSpace);
    }

    public static bool IsValidDateOfBirth(DateTime dateOfBirth, DateTime utcNow) =>
        dateOfBirth.Year >= 1900 && dateOfBirth.Date <= utcNow.Date;

    public static bool IsValidPassword(string? password) =>
        !string.IsNullOrEmpty(password) &&
        password.Length is >= MinPasswordLength and <= MaxPasswordLength;
}
