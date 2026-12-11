using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LifeOS.Identity.Infrastructure;

internal sealed class EfSessionStore(IdentityDatabase db) : ISessionStore
{
    public async Task CreateSessionAsync(
        string sessionId, string userId, string device, string ipAddress, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        db.UserSessions.Add(new UserSessionEntity
        {
            Id = sessionId,
            UserId = userId,
            Device = device.Length > 200 ? device[..200] : device,
            IpAddress = ipAddress.Length > 64 ? ipAddress[..64] : ipAddress,
            CreatedUtc = now,
            LastActiveUtc = now,
            IsLocked = false
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<SessionState> GetSessionStateAsync(
        string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        var row = await db.UserSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken);

        return row is null || row.RevokedUtc is not null
            ? new SessionState(IsActive: false, IsLocked: false)
            : new SessionState(IsActive: true, IsLocked: row.IsLocked);
    }

    public async Task TouchSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        await db.UserSessions
            .Where(s => s.Id == sessionId && s.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.LastActiveUtc, DateTime.UtcNow), cancellationToken);
    }

    public async Task<IReadOnlyList<UserSessionInfo>> ListActiveSessionsAsync(
        string userId, string? currentSessionId, CancellationToken cancellationToken = default)
    {
        var rows = await db.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedUtc == null)
            .OrderByDescending(s => s.LastActiveUtc)
            .ToListAsync(cancellationToken);

        return rows
            .Select(s => new UserSessionInfo(
                s.Id,
                s.Device,
                s.IpAddress,
                s.CreatedUtc,
                s.LastActiveUtc,
                s.IsLocked,
                s.Id == currentSessionId))
            .ToList();
    }

    public async Task SetLockedAsync(
        string sessionId, string userId, bool locked, CancellationToken cancellationToken = default)
    {
        await db.UserSessions
            .Where(s => s.Id == sessionId && s.UserId == userId && s.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.IsLocked, locked), cancellationToken);
    }

    public async Task<bool> RevokeSessionAsync(
        string userId, string sessionId, CancellationToken cancellationToken = default)
    {
        var updated = await db.UserSessions
            .Where(s => s.Id == sessionId && s.UserId == userId && s.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedUtc, DateTime.UtcNow), cancellationToken);
        return updated > 0;
    }

    public async Task<IReadOnlyList<string>> RevokeOtherSessionsAsync(
        string userId, string? currentSessionId, CancellationToken cancellationToken = default)
    {
        var others = await db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedUtc == null && s.Id != currentSessionId)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        if (others.Count > 0)
        {
            await db.UserSessions
                .Where(s => others.Contains(s.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedUtc, DateTime.UtcNow), cancellationToken);
        }

        return others;
    }
}

internal sealed class EfPasscodeStore(IdentityDatabase db, IPasswordHasher<ApplicationUser> hasher) : IPasscodeStore
{
    public Task<bool> HasPasscodeAsync(string userId, CancellationToken cancellationToken = default) =>
        db.UserPasscodes.AsNoTracking().AnyAsync(p => p.UserId == userId, cancellationToken);

    public async Task SetPasscodeAsync(string userId, string passcode, CancellationToken cancellationToken = default)
    {
        var hash = hasher.HashPassword(new ApplicationUser { Id = userId }, passcode);
        var existing = await db.UserPasscodes.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (existing is null)
        {
            db.UserPasscodes.Add(new UserPasscodeEntity
            {
                UserId = userId,
                PasscodeHash = hash,
                UpdatedUtc = DateTime.UtcNow
            });
        }
        else
        {
            existing.PasscodeHash = hash;
            existing.UpdatedUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> VerifyPasscodeAsync(string userId, string passcode, CancellationToken cancellationToken = default)
    {
        var row = await db.UserPasscodes.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (row is null) return false;

        var result = hasher.VerifyHashedPassword(new ApplicationUser { Id = userId }, row.PasscodeHash, passcode);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

internal sealed class AspNetTwoFactorStore(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn) : ITwoFactorStore
{
    public async Task<TwoFactorSetupInfo> GetSetupInfoAsync(
        string userId, string issuerName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await users.FindByIdAsync(userId);
        if (user is null)
            return new TwoFactorSetupInfo(false, null, null, 0);

        var isEnabled = await users.GetTwoFactorEnabledAsync(user);
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user);
        }

        var label = WebUtility.UrlEncode(user.Email ?? user.UserName ?? "lifeos");
        var issuer = WebUtility.UrlEncode(issuerName);
        var uri = $"otpauth://totp/{issuer}:{label}?secret={key}&issuer={issuer}&digits=6";
        var recoveryCount = await users.CountRecoveryCodesAsync(user);

        return new TwoFactorSetupInfo(isEnabled, isEnabled ? null : key, isEnabled ? null : uri, recoveryCount);
    }

    public async Task<Result<IReadOnlyList<string>>> EnableAsync(
        string userId, string code, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await users.FindByIdAsync(userId);
        if (user is null)
            return Result<IReadOnlyList<string>>.Failure("User.NotFound", "User not found.");

        var valid = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code);
        if (!valid)
            return Result<IReadOnlyList<string>>.Failure("TwoFactor.InvalidCode", "Invalid authenticator verification code.");

        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))?.ToList() ?? [];
        return Result<IReadOnlyList<string>>.Success(codes);
    }

    public async Task<Result> DisableAsync(
        string userId, string code, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await users.FindByIdAsync(userId);
        if (user is null)
            return Result.Failure("User.NotFound", "User not found.");

        var validTotp = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code);
        if (!validTotp)
        {
            var validRecovery = await users.RedeemTwoFactorRecoveryCodeAsync(user, code);
            if (!validRecovery.Succeeded)
                return Result.Failure("TwoFactor.InvalidCode", "Invalid verification or recovery code.");
        }

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        return Result.Success();
    }

    public async Task<bool> VerifyTwoFactorSignInAsync(
        string code, bool isRecoveryCode, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = isRecoveryCode
            ? await signIn.TwoFactorRecoveryCodeSignInAsync(code)
            : await signIn.TwoFactorAuthenticatorSignInAsync(code, isPersistent: false, rememberClient: false);
        return result.Succeeded;
    }
}

internal sealed class EfUserPreferencesStore(IdentityDatabase db) : IUserPreferencesStore
{
    public async Task<UserPreferencesModel> GetAsync(string userId, CancellationToken cancellationToken = default)
    {
        var row = await db.UserPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        return row is null
            ? new UserPreferencesModel("system", "UTC", null, 15, DateTime.UtcNow)
            : new UserPreferencesModel(row.Theme, row.TimeZone, row.DefaultApp, row.LockTimeoutMinutes, row.UpdatedUtc);
    }

    public async Task SaveAsync(string userId, UserPreferencesModel preferences, CancellationToken cancellationToken = default)
    {
        var existing = await db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (existing is null)
        {
            db.UserPreferences.Add(new UserPreferenceEntity
            {
                UserId = userId,
                Theme = preferences.Theme,
                TimeZone = preferences.TimeZone,
                DefaultApp = preferences.DefaultApp,
                LockTimeoutMinutes = preferences.LockTimeoutMinutes,
                UpdatedUtc = DateTime.UtcNow
            });
        }
        else
        {
            existing.Theme = preferences.Theme;
            existing.TimeZone = preferences.TimeZone;
            existing.DefaultApp = preferences.DefaultApp;
            existing.LockTimeoutMinutes = preferences.LockTimeoutMinutes;
            existing.UpdatedUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class EfFeedbackStore(IdentityDatabase db) : IFeedbackStore
{
    public async Task<IReadOnlyList<FeedbackItemModel>> ListAsync(
        string? appId, string? status, string? currentUserId, CancellationToken cancellationToken = default)
    {
        var query = db.FeedbackItems.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(appId) && appId != "all")
            query = query.Where(f => f.AppId == appId);
        if (!string.IsNullOrWhiteSpace(status) && status != "All")
            query = query.Where(f => f.Status == status);

        var items = await query.OrderByDescending(f => f.CreatedUtc).Take(100).ToListAsync(cancellationToken);
        var ids = items.Select(i => i.Id).ToList();

        var votes = await db.FeedbackVotes.AsNoTracking()
            .Where(v => ids.Contains(v.FeedbackItemId))
            .ToListAsync(cancellationToken);
        var comments = await db.FeedbackComments.AsNoTracking()
            .Where(c => ids.Contains(c.FeedbackItemId))
            .GroupBy(c => c.FeedbackItemId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);

        return items.Select(i => new FeedbackItemModel(
            i.Id,
            i.AppId,
            i.AuthorName,
            i.Title,
            i.Description,
            i.Category,
            i.Status,
            votes.Count(v => v.FeedbackItemId == i.Id),
            comments.GetValueOrDefault(i.Id, 0),
            currentUserId is not null && votes.Any(v => v.FeedbackItemId == i.Id && v.UserId == currentUserId),
            i.CreatedUtc,
            i.TargetRelease)).ToList();
    }

    public async Task<FeedbackItemModel> CreateAsync(
        string userId, string authorName, string appId, string title, string description, string category,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var entity = new FeedbackItemEntity
        {
            Id = $"fb-{Guid.NewGuid():N}",
            AppId = appId,
            UserId = userId,
            AuthorName = authorName,
            Title = title,
            Description = description,
            Category = category,
            Status = "Open",
            CreatedUtc = now,
            UpdatedUtc = now
        };
        db.FeedbackItems.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return new FeedbackItemModel(entity.Id, entity.AppId, entity.AuthorName, entity.Title,
            entity.Description, entity.Category, entity.Status, 0, 0, false, entity.CreatedUtc);
    }

    public async Task<bool> ToggleVoteAsync(string feedbackItemId, string userId, CancellationToken cancellationToken = default)
    {
        var existing = await db.FeedbackVotes
            .FirstOrDefaultAsync(v => v.FeedbackItemId == feedbackItemId && v.UserId == userId, cancellationToken);
        if (existing is null)
        {
            db.FeedbackVotes.Add(new FeedbackVoteEntity
            {
                FeedbackItemId = feedbackItemId,
                UserId = userId,
                CreatedUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }

        db.FeedbackVotes.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);
        return false;
    }

    public async Task<IReadOnlyList<FeedbackCommentModel>> ListCommentsAsync(
        string feedbackItemId, CancellationToken cancellationToken = default)
    {
        return await db.FeedbackComments
            .AsNoTracking()
            .Where(c => c.FeedbackItemId == feedbackItemId)
            .OrderBy(c => c.CreatedUtc)
            .Select(c => new FeedbackCommentModel(c.Id, c.FeedbackItemId, c.AuthorName, c.Body, c.CreatedUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<FeedbackCommentModel?> AddCommentAsync(
        string feedbackItemId, string userId, string authorName, string body, CancellationToken cancellationToken = default)
    {
        if (!await db.FeedbackItems.AnyAsync(f => f.Id == feedbackItemId, cancellationToken))
            return null;

        var entity = new FeedbackCommentEntity
        {
            Id = $"fbc-{Guid.NewGuid():N}",
            FeedbackItemId = feedbackItemId,
            UserId = userId,
            AuthorName = authorName,
            Body = body,
            CreatedUtc = DateTime.UtcNow
        };
        db.FeedbackComments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new FeedbackCommentModel(entity.Id, entity.FeedbackItemId, entity.AuthorName, entity.Body, entity.CreatedUtc);
    }

    public async Task<bool> UpdateStatusAsync(
        string feedbackItemId, string status, string? targetRelease, CancellationToken cancellationToken = default)
    {
        var updated = await db.FeedbackItems
            .Where(f => f.Id == feedbackItemId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(f => f.Status, status)
                .SetProperty(f => f.TargetRelease, targetRelease)
                .SetProperty(f => f.UpdatedUtc, DateTime.UtcNow), cancellationToken);
        return updated > 0;
    }
}

internal sealed class BackChannelNotifier(
    IdentityDatabase db,
    IAppCatalog catalog,
    IHttpClientFactory httpClientFactory,
    ILogger<BackChannelNotifier> logger) : IBackChannelNotifier
{
    public async Task NotifySessionRevokedAsync(
        string userId, IReadOnlyList<string> sessionIds, CancellationToken cancellationToken = default)
    {
        await PublishEventAsync("lifeos.session.revoked", "lifeos", new { userId, sessionIds }, cancellationToken);

        var client = httpClientFactory.CreateClient("BackChannel");
        foreach (var app in catalog.GetAll().Where(a => !string.IsNullOrWhiteSpace(a.BackChannelLogoutUri)))
        {
            try
            {
                var payload = JsonSerializer.Serialize(new { sub = userId, sid = sessionIds });
                using var req = new HttpRequestMessage(HttpMethod.Post, app.BackChannelLogoutUri);
                req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                if (!string.IsNullOrWhiteSpace(app.ClientSecret))
                {
                    var sig = Convert.ToHexString(HMACSHA256.HashData(
                        Encoding.UTF8.GetBytes(app.ClientSecret), Encoding.UTF8.GetBytes(payload)));
                    req.Headers.Add("X-LifeOS-Signature", sig);
                }
                await client.SendAsync(req, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Back-channel logout notification to {AppId} failed.", app.Id);
            }
        }
    }

    public async Task PublishEventAsync(
        string eventType, string appId, object payload, CancellationToken cancellationToken = default)
    {
        db.OutboxEvents.Add(new OutboxEventEntity
        {
            Id = $"evt-{Guid.NewGuid():N}",
            EventType = eventType,
            AppId = appId,
            PayloadJson = JsonSerializer.Serialize(payload),
            CreatedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
