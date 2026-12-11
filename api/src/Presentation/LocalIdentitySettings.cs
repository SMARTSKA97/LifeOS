using System.Net;

namespace LifeOS.Identity.Presentation;

internal sealed record LocalIdentitySettings(string? ClientSecret, string? DemoPassword, string Assets, bool Combined)
{
    public static readonly IPAddress IssuerAddress = IPAddress.Loopback;
    public const string Portal = "http://localhost:5150";
    public int IssuerPort => Combined ? 5152 : 5151;
    public Uri Issuer => new($"http://127.0.0.1:{IssuerPort}/");
    public string ClientId => Combined ? "finplanner-local-stack" : "finplanner";

    public static LocalIdentitySettings Load(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException("This LifeOS identity host is configured for local development.");

        var assets = builder.Configuration["LifeOS:PortalAssets"] ?? "../../../ui/dist/lifeos/browser";
        return new LocalIdentitySettings(
            builder.Configuration["LifeOS:ClientSecret"],
            builder.Configuration["LifeOS:DemoPassword"],
            Path.GetFullPath(assets, builder.Environment.ContentRootPath),
            builder.Configuration.GetValue<bool>("LifeOS:Combined"));
    }

}
