using System.Text.Json;
using LifeOS.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LifeOS.Identity.Infrastructure;

public sealed record UpsertOnboardedAppRequest(
    string? Id,
    string? ClientId,
    string? ClientSecret,
    string? DisplayName,
    string? Description,
    string? Category,
    string? Icon,
    string? Tone,
    string? Status,
    string? LaunchUrl,
    string? SettingsRoute,
    string? BackChannelLogoutUri,
    List<string>? RedirectUris,
    List<string>? PostLogoutRedirectUris,
    Dictionary<string, bool>? ConfigKeys,
    bool IsEnabled = true,
    int SortOrder = 0);

public sealed class EfAppCatalog(
    IServiceScopeFactory scopeFactory,
    IMemoryCache cache,
    IOptions<LifeOsOptions> options) : IAppCatalog
{
    private const string CacheKey = "lifeos:app-catalog:all";

    public IReadOnlyList<OnboardedAppDefinition> GetAll() =>
        GetAllIncludingDisabled().Where(a => a.IsEnabled).ToList();

    public IReadOnlyList<OnboardedAppDefinition> GetAllIncludingDisabled()
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyList<OnboardedAppDefinition>? cached) && cached is not null)
            return cached;

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
        var rows = db.OnboardedApps
            .AsNoTracking()
            .OrderBy(a => a.SortOrder)
            .ThenBy(a => a.DisplayName)
            .ToList();

        var result = rows.Count > 0
            ? rows.Select(ToDefinition).ToList()
            : options.Value.Apps.ToList();

        cache.Set(CacheKey, (IReadOnlyList<OnboardedAppDefinition>)result, TimeSpan.FromMinutes(10));
        return result;
    }

    public bool IsKnownApp(string appId) =>
        GetAllIncludingDisabled().Any(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase));

    public bool IsAllowedConfigKey(string appId, string key, out bool isSecret)
    {
        isSecret = false;
        var app = GetAllIncludingDisabled().FirstOrDefault(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase));
        return app is not null && app.ConfigKeys.TryGetValue(key, out isSecret);
    }

    public void InvalidateCache() => cache.Remove(CacheKey);

    public async Task<Result<OnboardedAppDefinition>> UpsertAsync(
        UpsertOnboardedAppRequest request, CancellationToken cancellationToken = default)
    {
        var id = (request.Id ?? string.Empty).Trim().ToLowerInvariant();
        var clientId = (string.IsNullOrWhiteSpace(request.ClientId) ? id : request.ClientId).Trim().ToLowerInvariant();
        var displayName = (request.DisplayName ?? string.Empty).Trim();

        if (id.Length is < 2 or > 64 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            return Result<OnboardedAppDefinition>.Failure("App.InvalidId", "App ID must be 2–64 lowercase letters, digits, hyphens, or underscores.");

        if (displayName.Length is < 2 or > 120)
            return Result<OnboardedAppDefinition>.Failure("App.InvalidName", "Display name must be between 2 and 120 characters.");

        var launchUrl = string.IsNullOrWhiteSpace(request.LaunchUrl) ? "/" : request.LaunchUrl.Trim();
        if (!IsSafeAppUrl(launchUrl, allowRelative: true))
            return Result<OnboardedAppDefinition>.Failure("App.UnsafeUrl", "Launch URL must be a relative route or a safe HTTPS (or localhost HTTP) URL.");

        var backChannelUri = string.IsNullOrWhiteSpace(request.BackChannelLogoutUri) ? null : request.BackChannelLogoutUri.Trim();
        if (backChannelUri is not null && !IsSafeAppUrl(backChannelUri, allowRelative: false))
            return Result<OnboardedAppDefinition>.Failure("App.UnsafeUrl", "Back-channel logout URI must be a safe HTTPS (or localhost HTTP) URL.");

        var rawRedirects = (request.RedirectUris ?? []).Select(u => u.Trim()).Where(u => u.Length > 0).ToList();
        if (rawRedirects.Any(u => !IsSafeAppUrl(u, allowRelative: false)))
            return Result<OnboardedAppDefinition>.Failure("App.UnsafeUrl", "All redirect URIs must be safe HTTPS (or localhost HTTP) URLs.");

        var rawPostLogouts = (request.PostLogoutRedirectUris ?? []).Select(u => u.Trim()).Where(u => u.Length > 0).ToList();
        if (rawPostLogouts.Any(u => !IsSafeAppUrl(u, allowRelative: false)))
            return Result<OnboardedAppDefinition>.Failure("App.UnsafeUrl", "All post-logout redirect URIs must be safe HTTPS (or localhost HTTP) URLs.");

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
        var existing = await db.OnboardedApps.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        var now = DateTime.UtcNow;

        var redirectUris = rawRedirects.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var postLogoutUris = rawPostLogouts.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var configKeys = request.ConfigKeys ?? new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        string? previousClientId = null;
        if (existing is null)
        {
            existing = new OnboardedAppEntity
            {
                Id = id,
                ClientId = clientId,
                DisplayName = displayName,
                Description = request.Description?.Trim() ?? string.Empty,
                Category = string.IsNullOrWhiteSpace(request.Category) ? "App" : request.Category.Trim(),
                Icon = string.IsNullOrWhiteSpace(request.Icon) ? "pi-box" : request.Icon.Trim(),
                Tone = string.IsNullOrWhiteSpace(request.Tone) ? "mint" : request.Tone.Trim(),
                Status = string.IsNullOrWhiteSpace(request.Status) ? "Available" : request.Status.Trim(),
                LaunchUrl = string.IsNullOrWhiteSpace(request.LaunchUrl) ? "/" : request.LaunchUrl.Trim(),
                SettingsRoute = string.IsNullOrWhiteSpace(request.SettingsRoute) ? null : request.SettingsRoute.Trim(),
                BackChannelLogoutUri = string.IsNullOrWhiteSpace(request.BackChannelLogoutUri) ? null : request.BackChannelLogoutUri.Trim(),
                RedirectUrisJson = JsonSerializer.Serialize(redirectUris),
                PostLogoutRedirectUrisJson = JsonSerializer.Serialize(postLogoutUris),
                ConfigKeysJson = JsonSerializer.Serialize(configKeys),
                IsEnabled = request.IsEnabled,
                SortOrder = request.SortOrder,
                CreatedUtc = now,
                UpdatedUtc = now
            };
            db.OnboardedApps.Add(existing);
        }
        else
        {
            previousClientId = existing.ClientId;
            existing.ClientId = clientId;
            existing.DisplayName = displayName;
            existing.Description = request.Description?.Trim() ?? string.Empty;
            existing.Category = string.IsNullOrWhiteSpace(request.Category) ? "App" : request.Category.Trim();
            existing.Icon = string.IsNullOrWhiteSpace(request.Icon) ? "pi-box" : request.Icon.Trim();
            existing.Tone = string.IsNullOrWhiteSpace(request.Tone) ? "mint" : request.Tone.Trim();
            existing.Status = string.IsNullOrWhiteSpace(request.Status) ? "Available" : request.Status.Trim();
            existing.LaunchUrl = string.IsNullOrWhiteSpace(request.LaunchUrl) ? "/" : request.LaunchUrl.Trim();
            existing.SettingsRoute = string.IsNullOrWhiteSpace(request.SettingsRoute) ? null : request.SettingsRoute.Trim();
            existing.BackChannelLogoutUri = string.IsNullOrWhiteSpace(request.BackChannelLogoutUri) ? null : request.BackChannelLogoutUri.Trim();
            existing.RedirectUrisJson = JsonSerializer.Serialize(redirectUris);
            existing.PostLogoutRedirectUrisJson = JsonSerializer.Serialize(postLogoutUris);
            existing.ConfigKeysJson = JsonSerializer.Serialize(configKeys);
            existing.IsEnabled = request.IsEnabled;
            existing.SortOrder = request.SortOrder;
            existing.UpdatedUtc = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        var def = ToDefinition(existing);

        var appManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        if (!string.IsNullOrWhiteSpace(previousClientId) &&
            !string.Equals(previousClientId, def.ClientId, StringComparison.OrdinalIgnoreCase))
        {
            await DeleteOpenIddictClientAsync(appManager, previousClientId, cancellationToken);
        }

        var secret = !string.IsNullOrWhiteSpace(request.ClientSecret)
            ? request.ClientSecret.Trim()
            : options.Value.Apps.FirstOrDefault(a => string.Equals(a.ClientId, clientId, StringComparison.OrdinalIgnoreCase))?.ClientSecret;

        if (!def.IsEnabled)
        {
            await DeleteOpenIddictClientAsync(appManager, def.ClientId, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(secret) && def.RedirectUris.Count > 0)
        {
            await SyncOpenIddictClientAsync(appManager, def, secret, options.Value.AllowedScopes, cancellationToken);
        }
        else if (def.RedirectUris.Count > 0)
        {
            await UpdateOpenIddictClientMetadataAsync(appManager, def, options.Value.AllowedScopes, cancellationToken);
        }

        InvalidateCache();
        return Result<OnboardedAppDefinition>.Success(def);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
        var existing = await db.OnboardedApps.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (existing is null) return false;

        var clientId = existing.ClientId;
        db.OnboardedApps.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);

        var appManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        await DeleteOpenIddictClientAsync(appManager, clientId, cancellationToken);
        InvalidateCache();
        return true;
    }

    public static bool IsSafeAppUrl(string? url, bool allowRelative)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        var trimmed = url.Trim();
        if (allowRelative && trimmed.StartsWith('/') && !trimmed.StartsWith("//") && !trimmed.Contains('\\'))
            return !trimmed.Any(char.IsControl);

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return false;

        var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        var isLocalHttp = string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) && uri.IsLoopback;
        if (!isHttps && !isLocalHttp)
            return false;

        if (System.Net.IPAddress.TryParse(uri.Host, out var ip) && !System.Net.IPAddress.IsLoopback(ip))
        {
            var bytes = ip.GetAddressBytes();
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                (bytes[0] == 10 || bytes[0] == 0 || (bytes[0] == 169 && bytes[1] == 254) ||
                 (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                 (bytes[0] == 192 && bytes[1] == 168)))
            {
                return false;
            }
        }

        return true;
    }

    internal static async Task DeleteOpenIddictClientAsync(
        IOpenIddictApplicationManager applications,
        string clientId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clientId)) return;
        var existing = await applications.FindByClientIdAsync(clientId, cancellationToken);
        if (existing is not null)
            await applications.DeleteAsync(existing, cancellationToken);
    }

    internal static async Task UpdateOpenIddictClientMetadataAsync(
        IOpenIddictApplicationManager applications,
        OnboardedAppDefinition app,
        IEnumerable<string> allowedScopes,
        CancellationToken cancellationToken)
    {
        var existing = await applications.FindByClientIdAsync(app.ClientId, cancellationToken);
        if (existing is null) return;

        var descriptor = new OpenIddictApplicationDescriptor();
        await applications.PopulateAsync(descriptor, existing, cancellationToken);
        descriptor.DisplayName = app.DisplayName;
        descriptor.RedirectUris.Clear();
        foreach (var uri in app.RedirectUris)
            descriptor.RedirectUris.Add(new Uri(uri, UriKind.Absolute));
        descriptor.PostLogoutRedirectUris.Clear();
        foreach (var postLogout in app.PostLogoutRedirectUris)
            descriptor.PostLogoutRedirectUris.Add(new Uri(postLogout, UriKind.Absolute));
        foreach (var scope in allowedScopes)
        {
            if (!string.Equals(scope, Scopes.OpenId, StringComparison.OrdinalIgnoreCase))
                descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        }
        await applications.UpdateAsync(existing, descriptor, cancellationToken);
    }

    internal static async Task SyncOpenIddictClientAsync(
        IOpenIddictApplicationManager applications,
        OnboardedAppDefinition app,
        string clientSecret,
        IEnumerable<string> allowedScopes,
        CancellationToken cancellationToken)
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = app.ClientId,
            ClientSecret = clientSecret,
            ClientType = ClientTypes.Confidential,
            DisplayName = app.DisplayName,
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.EndSession,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.ResponseTypes.Code,
                Permissions.Scopes.Profile,
                Permissions.Scopes.Email
            }
        };

        foreach (var scope in allowedScopes)
        {
            if (!string.Equals(scope, Scopes.OpenId, StringComparison.OrdinalIgnoreCase))
                descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        }

        foreach (var uri in app.RedirectUris)
            descriptor.RedirectUris.Add(new Uri(uri, UriKind.Absolute));
        foreach (var postLogout in app.PostLogoutRedirectUris)
            descriptor.PostLogoutRedirectUris.Add(new Uri(postLogout, UriKind.Absolute));

        var existing = await applications.FindByClientIdAsync(app.ClientId, cancellationToken);
        if (existing is null)
            await applications.CreateAsync(descriptor, cancellationToken);
        else
            await applications.UpdateAsync(existing, descriptor, cancellationToken);
    }

    private static OnboardedAppDefinition ToDefinition(OnboardedAppEntity e) => new()
    {
        Id = e.Id,
        ClientId = e.ClientId,
        DisplayName = e.DisplayName,
        Description = e.Description,
        Category = e.Category,
        Icon = e.Icon,
        Tone = e.Tone,
        Status = e.Status,
        LaunchUrl = e.LaunchUrl,
        SettingsRoute = e.SettingsRoute,
        BackChannelLogoutUri = e.BackChannelLogoutUri,
        WebhookUrl = e.WebhookUrl,
        RedirectUris = DeserializeList(e.RedirectUrisJson),
        PostLogoutRedirectUris = DeserializeList(e.PostLogoutRedirectUrisJson),
        ConfigKeys = DeserializeDict(e.ConfigKeysJson),
        IsEnabled = e.IsEnabled,
        SortOrder = e.SortOrder
    };

    private static List<string> DeserializeList(string json)
    {
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch { return []; }
    }

    private static Dictionary<string, bool> DeserializeDict(string json)
    {
        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, bool>>(json);
            return raw is null
                ? new(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, bool>(raw, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }
}
