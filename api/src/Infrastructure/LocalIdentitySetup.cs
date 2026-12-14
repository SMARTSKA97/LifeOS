using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace LifeOS.Identity.Infrastructure;

public sealed class LocalIdentitySetup(
    IdentityDatabase database,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    IOpenIddictApplicationManager applications,
    EfAppCatalog appCatalog,
    IOptions<LifeOsOptions> options)
{
    public async Task EnsureReadyAsync(CancellationToken cancellationToken = default)
    {
        if (!await database.Database.CanConnectAsync(cancellationToken))
            throw new InvalidOperationException("The LifeOS identity database is unavailable. Run the Flyway migrations.");

        var settings = options.Value;
        if (!await roles.RoleExistsAsync("Admin"))
            await roles.CreateAsync(new IdentityRole("Admin"));

        var demo = settings.DemoUser;
        if (demo.Enabled && !string.IsNullOrWhiteSpace(demo.Password) && await users.FindByIdAsync(demo.Subject) is null)
        {
            var created = await users.CreateAsync(
                new ApplicationUser
                {
                    Id = demo.Subject,
                    UserName = demo.UserName,
                    Name = demo.Name,
                    Email = demo.Email,
                    EmailConfirmed = !string.IsNullOrWhiteSpace(demo.Email)
                },
                demo.Password);
            if (!created.Succeeded)
                throw new InvalidOperationException(string.Join(" ", created.Errors.Select(error => error.Description)));
        }

        var admin = settings.AdminSeed;
        if (admin.Enabled && !string.IsNullOrWhiteSpace(admin.Password))
        {
            var existingAdmin = await users.FindByNameAsync(admin.UserName);
            if (existingAdmin is null && !string.IsNullOrWhiteSpace(admin.Email))
                existingAdmin = await users.FindByEmailAsync(admin.Email);

            if (existingAdmin is null)
            {
                existingAdmin = new ApplicationUser
                {
                    UserName = admin.UserName,
                    Name = admin.Name,
                    Email = admin.Email,
                    EmailConfirmed = !string.IsNullOrWhiteSpace(admin.Email)
                };
                var created = await users.CreateAsync(existingAdmin, admin.Password);
                if (!created.Succeeded)
                    throw new InvalidOperationException(string.Join(" ", created.Errors.Select(e => e.Description)));
            }

            if (!await users.IsInRoleAsync(existingAdmin, "Admin"))
                await users.AddToRoleAsync(existingAdmin, "Admin");
        }

        if (!await database.OnboardedApps.AnyAsync(cancellationToken) && settings.Apps.Count > 0)
        {
            var now = DateTime.UtcNow;
            var order = 0;
            foreach (var app in settings.Apps)
            {
                database.OnboardedApps.Add(new OnboardedAppEntity
                {
                    Id = app.Id,
                    ClientId = string.IsNullOrWhiteSpace(app.ClientId) ? app.Id : app.ClientId,
                    DisplayName = app.DisplayName,
                    Description = app.Description,
                    Category = app.Category,
                    Icon = app.Icon,
                    Tone = app.Tone,
                    Status = app.Status,
                    LaunchUrl = app.LaunchUrl,
                    SettingsRoute = app.SettingsRoute,
                    BackChannelLogoutUri = app.BackChannelLogoutUri,
                    WebhookUrl = app.WebhookUrl,
                    RedirectUrisJson = JsonSerializer.Serialize(app.RedirectUris),
                    PostLogoutRedirectUrisJson = JsonSerializer.Serialize(app.PostLogoutRedirectUris),
                    ConfigKeysJson = JsonSerializer.Serialize(app.ConfigKeys),
                    IsEnabled = app.IsEnabled,
                    SortOrder = ++order,
                    CreatedUtc = now,
                    UpdatedUtc = now
                });
            }
            await database.SaveChangesAsync(cancellationToken);
            appCatalog.InvalidateCache();
        }
        else if (settings.Apps.Count > 0)
        {
            var changed = false;
            foreach (var cfg in settings.Apps.Where(a => a.LaunchUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)))
            {
                var existing = await database.OnboardedApps.FirstOrDefaultAsync(x => x.Id == cfg.Id, cancellationToken);
                if (existing is not null &&
                    (!existing.LaunchUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) ||
                     (string.Equals(cfg.Status, "Available", StringComparison.OrdinalIgnoreCase) &&
                      !string.Equals(existing.Status, "Available", StringComparison.OrdinalIgnoreCase))))
                {
                    existing.Status = cfg.Status;
                    existing.LaunchUrl = cfg.LaunchUrl;
                    existing.RedirectUrisJson = JsonSerializer.Serialize(cfg.RedirectUris);
                    existing.PostLogoutRedirectUrisJson = JsonSerializer.Serialize(cfg.PostLogoutRedirectUris);
                    existing.ConfigKeysJson = JsonSerializer.Serialize(cfg.ConfigKeys);
                    existing.IsEnabled = cfg.IsEnabled;
                    existing.UpdatedUtc = DateTime.UtcNow;
                    changed = true;
                }
            }
            if (changed)
            {
                await database.SaveChangesAsync(cancellationToken);
                appCatalog.InvalidateCache();
            }
        }

        var secretByClient = settings.Apps
            .Where(a => !string.IsNullOrWhiteSpace(a.ClientId) && !string.IsNullOrWhiteSpace(a.ClientSecret))
            .ToDictionary(a => a.ClientId, a => a.ClientSecret!, StringComparer.OrdinalIgnoreCase);

        foreach (var app in appCatalog.GetAllIncludingDisabled())
        {
            if (!app.IsEnabled)
            {
                await EfAppCatalog.DeleteOpenIddictClientAsync(applications, app.ClientId, cancellationToken);
                continue;
            }

            if (string.IsNullOrWhiteSpace(app.ClientId) || app.RedirectUris.Count == 0)
                continue;

            var secret = !string.IsNullOrWhiteSpace(app.ClientSecret)
                ? app.ClientSecret
                : secretByClient.GetValueOrDefault(app.ClientId);

            if (string.IsNullOrWhiteSpace(secret))
                continue;

            await EfAppCatalog.SyncOpenIddictClientAsync(applications, app, secret, settings.AllowedScopes, cancellationToken);
        }
    }
}
