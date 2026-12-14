using LifeOS.Identity.Domain;
using Microsoft.Extensions.Options;

namespace LifeOS.Identity.Infrastructure;

public sealed class LifeOsOptions
{
    public const string SectionName = "LifeOS";

    public string IssuerUri { get; set; } = "http://127.0.0.1:5151/";
    public string PortalUrl { get; set; } = string.Empty;
    public string PortalAssets { get; set; } = "../../../ui/dist/lifeos/browser";
    public string CookieName { get; set; } = "LifeOS.Identity";
    public int SessionHours { get; set; } = 4;
    public bool RequireHttps { get; set; } = true;
    public string? OtpSecret { get; set; }
    public string? AdminBootstrapKey { get; set; }
    public string? SigningCertificatePath { get; set; }
    public string? SigningCertificatePassword { get; set; }
    public List<string> AllowedScopes { get; set; } = ["openid", "profile", "email"];
    public DemoUserOptions DemoUser { get; set; } = new();
    public AdminSeedOptions AdminSeed { get; set; } = new();
    public RateLimitingOptions RateLimiting { get; set; } = new();
    public List<OnboardedAppDefinition> Apps { get; set; } = [];
}

public sealed class AdminSeedOptions
{
    public bool Enabled { get; set; }
    public string UserName { get; set; } = "admin";
    public string Name { get; set; } = "LifeOS Admin";
    public string? Email { get; set; }
    public string? Password { get; set; }
}

public sealed class DemoUserOptions
{
    public bool Enabled { get; set; }
    public string Subject { get; set; } = "lifeos-local-demo";
    public string UserName { get; set; } = "lifeos-demo";
    public string Name { get; set; } = "LifeOS Demo";
    public string? Email { get; set; }
    public string? Password { get; set; }
}

public sealed class RateLimitingOptions
{
    public int WindowMinutes { get; set; } = 1;
    public int LoginPermitLimit { get; set; } = 20;
    public int RegistrationPermitLimit { get; set; } = 5;
    public int OtpPermitLimit { get; set; } = 10;
    public int AvailabilityPermitLimit { get; set; } = 60;
}

internal sealed class ConfiguredAppCatalog(IOptions<LifeOsOptions> options) : IAppCatalog
{
    public IReadOnlyList<OnboardedAppDefinition> GetAll() => options.Value.Apps;

    public bool IsKnownApp(string appId) =>
        options.Value.Apps.Any(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase));

    public bool IsAllowedConfigKey(string appId, string key, out bool isSecret)
    {
        isSecret = false;
        var app = options.Value.Apps.FirstOrDefault(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase));
        return app is not null && app.ConfigKeys.TryGetValue(key, out isSecret);
    }
}
