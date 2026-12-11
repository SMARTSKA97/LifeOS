using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Identity.Infrastructure;

internal sealed class DataProtectedAppConfigStore(
    IdentityDatabase database,
    IDataProtectionProvider dataProtection,
    IAppCatalog catalog) : IAppConfigStore
{
    private readonly IDataProtector _protector = dataProtection.CreateProtector("LifeOS.AppConfig.v1");

    public async Task<IReadOnlyList<MaskedAppConfigItem>> GetMaskedAsync(
        string userId, string appId, CancellationToken cancellationToken = default)
    {
        var rows = await database.UserAppConfigs
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.AppId == appId)
            .OrderBy(c => c.ConfigKey)
            .ToListAsync(cancellationToken);

        var items = new List<MaskedAppConfigItem>(rows.Count);
        foreach (var row in rows)
        {
            var plain = UnprotectSafely(row.ProtectedValue);
            catalog.IsAllowedConfigKey(appId, row.ConfigKey, out var isSecret);
            items.Add(new MaskedAppConfigItem(
                row.AppId,
                row.ConfigKey,
                plain is null ? "••••" : SecretMasker.MaskValue(plain, isSecret),
                isSecret,
                row.UpdatedUtc));
        }
        return items;
    }

    public async Task<IReadOnlyList<DecryptedAppConfigItem>> GetDecryptedAsync(
        string userId, string appId, CancellationToken cancellationToken = default)
    {
        var rows = await database.UserAppConfigs
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.AppId == appId)
            .OrderBy(c => c.ConfigKey)
            .ToListAsync(cancellationToken);

        var items = new List<DecryptedAppConfigItem>(rows.Count);
        foreach (var row in rows)
        {
            var plain = UnprotectSafely(row.ProtectedValue);
            if (plain is not null)
                items.Add(new DecryptedAppConfigItem(row.AppId, row.ConfigKey, plain, row.UpdatedUtc));
        }
        return items;
    }

    public async Task UpsertAsync(
        string userId, string appId, string key, string value, CancellationToken cancellationToken = default)
    {
        var existing = await database.UserAppConfigs
            .FirstOrDefaultAsync(c => c.UserId == userId && c.AppId == appId && c.ConfigKey == key, cancellationToken);

        var protectedValue = _protector.Protect(value);
        if (existing is null)
        {
            database.UserAppConfigs.Add(new UserAppConfigEntity
            {
                Id = $"cfg-{Guid.NewGuid():N}",
                UserId = userId,
                AppId = appId,
                ConfigKey = key,
                ProtectedValue = protectedValue,
                UpdatedUtc = DateTime.UtcNow
            });
        }
        else
        {
            existing.ProtectedValue = protectedValue;
            existing.UpdatedUtc = DateTime.UtcNow;
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        string userId, string appId, string key, CancellationToken cancellationToken = default)
    {
        var existing = await database.UserAppConfigs
            .FirstOrDefaultAsync(c => c.UserId == userId && c.AppId == appId && c.ConfigKey == key, cancellationToken);
        if (existing is null)
            return false;

        database.UserAppConfigs.Remove(existing);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    private string? UnprotectSafely(string protectedValue)
    {
        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch
        {
            return null;
        }
    }
}
