using LifeOS.Identity.Infrastructure;
using LifeOS.Identity.Presentation;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
var lifeOsSettings = builder.Configuration.GetSection(LifeOsOptions.SectionName).Get<LifeOsOptions>() ?? new LifeOsOptions();

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
    Uri.TryCreate(lifeOsSettings.IssuerUri, UriKind.Absolute, out var issuerUri) &&
    !issuerUri.IsDefaultPort)
{
    builder.WebHost.ConfigureKestrel(options => options.ListenAnyIP(issuerUri.Port));
}

builder.Services.AddLifeOsIdentityStore(builder.Configuration);
builder.Services.AddIdentityWeb(lifeOsSettings, builder.Environment);

var app = builder.Build();
app.UseExceptionHandler();
app.UseSecurityHeaders();

var assetsPath = Path.GetFullPath(lifeOsSettings.PortalAssets, builder.Environment.ContentRootPath);
if (Directory.Exists(assetsPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        RequestPath = "/portal-assets",
        FileProvider = new PhysicalFileProvider(assetsPath)
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapIdentityEndpoints(assetsPath);

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<LocalIdentitySetup>().EnsureReadyAsync();
}

await app.RunAsync();
