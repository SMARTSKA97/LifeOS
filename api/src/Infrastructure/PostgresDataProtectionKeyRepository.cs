using System.Collections.Concurrent;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LifeOS.Identity.Infrastructure;

internal sealed class PostgresDataProtectionKeyRepository(
    IServiceScopeFactory scopeFactory,
    ILogger<PostgresDataProtectionKeyRepository> logger) : IXmlRepository
{
    private readonly ConcurrentBag<XElement> _fallbackKeys = [];

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
            return db.DataProtectionKeys
                .AsNoTracking()
                .OrderBy(k => k.CreatedUtc)
                .Select(k => XElement.Parse(k.Xml))
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Could not read DataProtectionKeys from PostgreSQL (ensure Flyway migration V5 is applied). Using in-memory fallback.");
            return _fallbackKeys.ToList();
        }
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
            db.DataProtectionKeys.Add(new DataProtectionKeyEntity
            {
                Id = $"dpk-{Guid.NewGuid():N}",
                FriendlyName = friendlyName,
                Xml = element.ToString(SaveOptions.DisableFormatting),
                CreatedUtc = DateTime.UtcNow
            });
            db.SaveChanges();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Could not persist DataProtectionKey to PostgreSQL (ensure Flyway migration V5 is applied). Storing in memory.");
            _fallbackKeys.Add(element);
        }
    }
}
