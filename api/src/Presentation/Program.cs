using LifeOS.Identity.Infrastructure;
using LifeOS.Identity.Presentation;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
var settings = LocalIdentitySettings.Load(builder);
builder.WebHost.ConfigureKestrel(options => options.Listen(LocalIdentitySettings.IssuerAddress, settings.IssuerPort));
builder.Services.AddLocalIdentityStore(builder.Configuration);
builder.Services.AddIdentityWeb(settings);

var app = builder.Build();
app.UseExceptionHandler();
app.UseLocalIdentityHeaders(settings);
if (Directory.Exists(settings.Assets))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        RequestPath = "/portal-assets",
        FileProvider = new PhysicalFileProvider(settings.Assets)
    });
}
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapIdentityEndpoints(settings);

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<LocalIdentitySetup>()
        .EnsureReadyAsync(settings.DemoPassword, settings.ClientId, settings.ClientSecret,
            new Uri(LocalIdentitySettings.Portal + "/finance/signin-lifeos"));
}

await app.RunAsync();
