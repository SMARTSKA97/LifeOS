using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Presentation;

public static class VaultAccessPolicy
{
    public static bool IsAuthorized(IAppCatalog catalog, string appId, string clientId)
    {
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(clientId))
            return false;

        var appDef = catalog.GetAll()
            .FirstOrDefault(a => string.Equals(a.Id, appId.Trim(), StringComparison.OrdinalIgnoreCase));
        return appDef is { IsEnabled: true } &&
               string.Equals(appDef.ClientId, clientId.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

public static class SessionSecurityPolicy
{
    public static async Task<(string? UserId, bool IsLocked)> ResolveActiveSessionAsync(
        string? authenticatedUserId,
        string? sid,
        ISessionStore sessions,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(authenticatedUserId) || string.IsNullOrEmpty(sid))
            return (null, false);

        var state = await sessions.GetSessionStateAsync(sid, authenticatedUserId, cancellationToken);
        if (!state.IsActive)
            return (null, false);

        return (authenticatedUserId, state.IsLocked);
    }

    public static bool IsClientEnabledForAuthorize(IAppCatalog catalog, string? clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return false;

        return catalog.GetAll()
            .Any(a => string.Equals(a.ClientId, clientId.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
