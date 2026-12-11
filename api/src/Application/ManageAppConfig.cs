using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

/// <summary>
/// Persistence and encryption gateway for per-app user settings.
/// </summary>
public interface IAppConfigStore
{
    Task<IReadOnlyList<MaskedAppConfigItem>> GetMaskedAsync(string userId, string appId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DecryptedAppConfigItem>> GetDecryptedAsync(string userId, string appId, CancellationToken cancellationToken = default);
    Task UpsertAsync(string userId, string appId, string key, string value, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string userId, string appId, string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// Manages encrypted per-app user configuration (e.g. HealthOS Intervals.icu credentials).
/// </summary>
public sealed class ManageAppConfig(IAppConfigStore store, IAppCatalog catalog)
{
    public Task<Result<IReadOnlyList<MaskedAppConfigItem>>> GetForUserAsync(
        string userId, string appId, CancellationToken cancellationToken = default)
    {
        if (!catalog.IsKnownApp(appId))
            return Task.FromResult(Result<IReadOnlyList<MaskedAppConfigItem>>.Failure("AppConfig.UnknownApp", "Unknown application."));

        return GetInternalAsync();

        async Task<Result<IReadOnlyList<MaskedAppConfigItem>>> GetInternalAsync()
        {
            var items = await store.GetMaskedAsync(userId, appId.ToLowerInvariant(), cancellationToken);
            return Result<IReadOnlyList<MaskedAppConfigItem>>.Success(items);
        }
    }

    public async Task<Result> SetForUserAsync(
        string userId, string appId, string key, string? value, CancellationToken cancellationToken = default)
    {
        if (!catalog.IsAllowedConfigKey(appId, key, out _))
            return Result.Failure("AppConfig.InvalidKey", "This setting key is not supported for the selected application.");

        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length is < 1 or > 512)
            return Result.Failure("AppConfig.InvalidValue", "Value must be between 1 and 512 characters.");

        await store.UpsertAsync(userId, appId.ToLowerInvariant(), key.ToLowerInvariant(), trimmed, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> DeleteForUserAsync(
        string userId, string appId, string key, CancellationToken cancellationToken = default)
    {
        if (!catalog.IsAllowedConfigKey(appId, key, out _))
            return Result.Failure("AppConfig.InvalidKey", "This setting key is not supported for the selected application.");

        await store.DeleteAsync(userId, appId.ToLowerInvariant(), key.ToLowerInvariant(), cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<DecryptedAppConfigItem>>> GetForAppBackendAsync(
        string userId, string appId, CancellationToken cancellationToken = default)
    {
        if (!catalog.IsKnownApp(appId))
            return Result<IReadOnlyList<DecryptedAppConfigItem>>.Failure("AppConfig.UnknownApp", "Unknown application.");

        var items = await store.GetDecryptedAsync(userId, appId.ToLowerInvariant(), cancellationToken);
        return Result<IReadOnlyList<DecryptedAppConfigItem>>.Success(items);
    }
}
