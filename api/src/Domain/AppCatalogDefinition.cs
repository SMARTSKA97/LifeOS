namespace LifeOS.Identity.Domain;

/// <summary>
/// Configurable metadata and OIDC registration for an onboarded LifeOS application.
/// </summary>
public sealed class OnboardedAppDefinition
{
    public string Id { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string? ClientSecret { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "App";
    public string Icon { get; set; } = "pi-box";
    public string Tone { get; set; } = "mint";
    public string Status { get; set; } = "Available";
    public string LaunchUrl { get; set; } = "/";
    public string? SettingsRoute { get; set; }
    public string? BackChannelLogoutUri { get; set; }
    public string? WebhookUrl { get; set; }
    public List<string> RedirectUris { get; set; } = [];
    public List<string> PostLogoutRedirectUris { get; set; } = [];
    public Dictionary<string, bool> ConfigKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// Runtime catalog of onboarded applications and their allowed per-user config keys.
/// </summary>
public interface IAppCatalog
{
    IReadOnlyList<OnboardedAppDefinition> GetAll();
    bool IsKnownApp(string appId);
    bool IsAllowedConfigKey(string appId, string key, out bool isSecret);
}
