using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LifeOS.Identity.Infrastructure;

public sealed class LocalIdentitySetup(
    IdentityDatabase database,
    UserManager<ApplicationUser> users,
    IOpenIddictApplicationManager applications,
    IOptions<LifeOsOptions> options)
{
    public async Task EnsureReadyAsync(CancellationToken cancellationToken = default)
    {
        if (!await database.Database.CanConnectAsync(cancellationToken))
            throw new InvalidOperationException("The LifeOS identity database is unavailable. Run the Flyway migrations.");

        var settings = options.Value;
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

        foreach (var app in settings.Apps)
        {
            if (string.IsNullOrWhiteSpace(app.ClientId) ||
                string.IsNullOrWhiteSpace(app.ClientSecret) ||
                app.RedirectUris.Count == 0)
                continue;

            var descriptor = new OpenIddictApplicationDescriptor
            {
                ClientId = app.ClientId,
                ClientSecret = app.ClientSecret,
                ClientType = ClientTypes.Confidential,
                DisplayName = app.DisplayName,
                Permissions =
                {
                    Permissions.Endpoints.Authorization,
                    Permissions.Endpoints.Token,
                    Permissions.Endpoints.EndSession,
                    Permissions.GrantTypes.AuthorizationCode,
                    Permissions.ResponseTypes.Code
                }
            };

            foreach (var uri in app.RedirectUris)
                descriptor.RedirectUris.Add(new Uri(uri, UriKind.Absolute));
            foreach (var postLogout in app.PostLogoutRedirectUris)
                descriptor.PostLogoutRedirectUris.Add(new Uri(postLogout, UriKind.Absolute));

            var existing = await applications.FindByClientIdAsync(app.ClientId, cancellationToken);
            if (existing is null)
                await applications.CreateAsync(descriptor, cancellationToken);
            else if (!await applications.ValidateClientSecretAsync(existing, app.ClientSecret, cancellationToken))
                await applications.UpdateAsync(existing, descriptor, cancellationToken);
        }
    }
}
