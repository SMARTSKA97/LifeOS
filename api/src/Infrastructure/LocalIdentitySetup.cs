using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LifeOS.Identity.Infrastructure;

public sealed class LocalIdentitySetup
{
    private readonly IdentityDatabase _database;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IOpenIddictApplicationManager _applications;

    public LocalIdentitySetup(IdentityDatabase database, UserManager<ApplicationUser> users,
        IOpenIddictApplicationManager applications)
    {
        _database = database;
        _users = users;
        _applications = applications;
    }

    public async Task EnsureReadyAsync(string? password, string clientId, string? clientSecret, Uri callback,
        CancellationToken cancellationToken = default)
    {
        if (!await _database.Database.CanConnectAsync(cancellationToken))
            throw new InvalidOperationException("The LifeOS identity database is unavailable. Run the local Flyway migrations.");

        const string subject = "lifeos-local-demo";
        if (!string.IsNullOrWhiteSpace(password) && await _users.FindByIdAsync(subject) is null)
        {
            var created = await _users.CreateAsync(new ApplicationUser { Id = subject, UserName = "lifeos-demo", Name = "LifeOS Demo" }, password);
            if (!created.Succeeded)
                throw new InvalidOperationException(string.Join(" ", created.Errors.Select(error => error.Description)));
        }

        if (string.IsNullOrWhiteSpace(clientSecret))
            return;

        var client = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientSecret = clientSecret,
            ClientType = ClientTypes.Confidential,
            DisplayName = "LifeOS Finance",
            RedirectUris = { callback },
            Permissions =
            {
                Permissions.Endpoints.Authorization, Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode, Permissions.ResponseTypes.Code
            }
        };
        var registration = await _applications.FindByClientIdAsync(clientId, cancellationToken);
        if (registration is null)
            await _applications.CreateAsync(client, cancellationToken);
        else if (!await _applications.ValidateClientSecretAsync(registration, clientSecret, cancellationToken))
            await _applications.UpdateAsync(registration, client, cancellationToken);
    }
}
