using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public sealed class ManageSecurity(
    IPasscodeStore passcodes,
    ISessionStore sessions,
    ITwoFactorStore twoFactor,
    IUserPreferencesStore preferences)
{
    public Task<bool> HasPasscodeAsync(string userId, CancellationToken cancellationToken = default) =>
        passcodes.HasPasscodeAsync(userId, cancellationToken);

    public async Task<Result> SetPasscodeAsync(string userId, string? passcode, CancellationToken cancellationToken = default)
    {
        var trimmed = passcode?.Trim() ?? string.Empty;
        if (trimmed.Length != 6 || !trimmed.All(char.IsAsciiDigit))
            return Result.Failure("Security.InvalidPasscode", "Passcode must be a 6-digit number.");

        await passcodes.SetPasscodeAsync(userId, trimmed, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> LockSessionAsync(string userId, string sessionId, CancellationToken cancellationToken = default)
    {
        if (!await passcodes.HasPasscodeAsync(userId, cancellationToken))
            return Result.Failure("Security.PasscodeNotSet", "Set a 6-digit screen-lock passcode before locking.");

        await sessions.SetLockedAsync(sessionId, userId, locked: true, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> UnlockSessionAsync(
        string userId, string sessionId, string? passcode, CancellationToken cancellationToken = default)
    {
        var trimmed = passcode?.Trim() ?? string.Empty;
        if (trimmed.Length != 6 || !trimmed.All(char.IsAsciiDigit))
            return Result.Failure("Security.InvalidPasscode", "Enter your 6-digit passcode.");

        if (!await passcodes.VerifyPasscodeAsync(userId, trimmed, cancellationToken))
            return Result.Failure("Security.WrongPasscode", "Incorrect passcode.");

        await sessions.SetLockedAsync(sessionId, userId, locked: false, cancellationToken);
        return Result.Success();
    }

    public Task<TwoFactorSetupInfo> GetTwoFactorInfoAsync(
        string userId, string issuerName, CancellationToken cancellationToken = default) =>
        twoFactor.GetSetupInfoAsync(userId, issuerName, cancellationToken);

    public Task<Result<IReadOnlyList<string>>> EnableTwoFactorAsync(
        string userId, string? code, CancellationToken cancellationToken = default)
    {
        var normalized = (code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
        if (normalized.Length != 6 || !normalized.All(char.IsAsciiDigit))
            return Task.FromResult(Result<IReadOnlyList<string>>.Failure("TwoFactor.InvalidCode", "Enter the 6-digit authenticator code."));

        return twoFactor.EnableAsync(userId, normalized, cancellationToken);
    }

    public Task<Result> DisableTwoFactorAsync(
        string userId, string? code, CancellationToken cancellationToken = default)
    {
        var normalized = (code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
        if (string.IsNullOrWhiteSpace(normalized))
            return Task.FromResult(Result.Failure("TwoFactor.InvalidCode", "Enter a verification or recovery code."));

        return twoFactor.DisableAsync(userId, normalized, cancellationToken);
    }

    public Task<UserPreferencesModel> GetPreferencesAsync(string userId, CancellationToken cancellationToken = default) =>
        preferences.GetAsync(userId, cancellationToken);

    public async Task<Result> SavePreferencesAsync(
        string userId, UserPreferencesModel model, CancellationToken cancellationToken = default)
    {
        if (model.LockTimeoutMinutes is < 0 or > 120)
            return Result.Failure("Preferences.InvalidTimeout", "Lock timeout must be between 0 and 120 minutes.");

        await preferences.SaveAsync(userId, model, cancellationToken);
        return Result.Success();
    }
}
