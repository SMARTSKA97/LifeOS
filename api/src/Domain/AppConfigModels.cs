namespace LifeOS.Identity.Domain;

/// <summary>
/// Masked representation of a per-app user configuration entry safe to return to browser UIs.
/// </summary>
public sealed record MaskedAppConfigItem(
    string AppId,
    string Key,
    string MaskedValue,
    bool IsSecret,
    DateTime UpdatedUtc);

/// <summary>
/// Decrypted per-app configuration entry returned only to the owning app's backend.
/// </summary>
public sealed record DecryptedAppConfigItem(
    string AppId,
    string Key,
    string Value,
    DateTime UpdatedUtc);

/// <summary>
/// Helpers for masking sensitive configuration values.
/// </summary>
public static class SecretMasker
{
    public static string MaskValue(string value, bool isSecret)
    {
        if (!isSecret) return value;
        if (value.Length <= 4) return "••••";
        return new string('•', Math.Min(12, value.Length - 4)) + value[^4..];
    }
}
