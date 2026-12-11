using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public sealed class ManageSessions(ISessionStore sessions, IBackChannelNotifier notifier)
{
    public Task<IReadOnlyList<UserSessionInfo>> ListAsync(
        string userId, string? currentSessionId, CancellationToken cancellationToken = default) =>
        sessions.ListActiveSessionsAsync(userId, currentSessionId, cancellationToken);

    public async Task<Result> RevokeAsync(
        string userId, string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return Result.Failure("Session.Invalid", "Session ID is required.");

        var revoked = await sessions.RevokeSessionAsync(userId, sessionId, cancellationToken);
        if (!revoked)
            return Result.Failure("Session.NotFound", "Session not found or already revoked.");

        await notifier.NotifySessionRevokedAsync(userId, [sessionId], cancellationToken);
        return Result.Success();
    }

    public async Task<int> RevokeOthersAsync(
        string userId, string? currentSessionId, CancellationToken cancellationToken = default)
    {
        var revokedIds = await sessions.RevokeOtherSessionsAsync(userId, currentSessionId, cancellationToken);
        if (revokedIds.Count > 0)
            await notifier.NotifySessionRevokedAsync(userId, revokedIds, cancellationToken);
        return revokedIds.Count;
    }
}
