using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

/// <summary>
/// Checks whether an email address or username is available for registration.
/// </summary>
public sealed class AccountAvailability(IUserAccountStore accounts)
{
    public async Task<bool> IsEmailAvailableAsync(string? email, CancellationToken cancellationToken = default)
    {
        if (!AccountRules.IsValidEmail(email)) return false;
        return !await accounts.EmailExistsAsync(email!.Trim().ToLowerInvariant(), cancellationToken);
    }

    public async Task<bool> IsUserNameAvailableAsync(string? username, CancellationToken cancellationToken = default)
    {
        if (!AccountRules.IsValidUsername(username)) return false;
        return !await accounts.UserNameExistsAsync(username!.Trim(), cancellationToken);
    }
}
