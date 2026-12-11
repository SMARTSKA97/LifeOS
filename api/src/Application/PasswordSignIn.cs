namespace LifeOS.Identity.Application;

/// <summary>
/// Validates and executes a password-based sign-in attempt using username or email.
/// </summary>
public sealed class PasswordSignIn(IUserAccountStore accounts)
{
    public Task<bool> ExecuteAsync(string? identifier, string? password, CancellationToken cancellationToken = default)
    {
        var trimmed = identifier?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) || string.IsNullOrEmpty(password)
            ? Task.FromResult(false)
            : accounts.TrySignInAsync(trimmed, password, cancellationToken);
    }

    public Task<SignInStatus> ExecuteWithStatusAsync(string? identifier, string? password, CancellationToken cancellationToken = default)
    {
        var trimmed = identifier?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) || string.IsNullOrEmpty(password)
            ? Task.FromResult(SignInStatus.InvalidCredentials)
            : accounts.SignInWithTwoFactorCheckAsync(trimmed, password, cancellationToken);
    }
}
