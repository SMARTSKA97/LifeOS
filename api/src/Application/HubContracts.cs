using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public enum SignInStatus
{
    Succeeded,
    RequiresTwoFactor,
    InvalidCredentials
}

public sealed record SessionState(bool IsActive, bool IsLocked);

public interface ISessionStore
{
    Task CreateSessionAsync(string sessionId, string userId, string device, string ipAddress, CancellationToken cancellationToken = default);
    Task<SessionState> GetSessionStateAsync(string sessionId, string userId, CancellationToken cancellationToken = default);
    Task TouchSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserSessionInfo>> ListActiveSessionsAsync(string userId, string? currentSessionId, CancellationToken cancellationToken = default);
    Task SetLockedAsync(string sessionId, string userId, bool locked, CancellationToken cancellationToken = default);
    Task<bool> RevokeSessionAsync(string userId, string sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> RevokeOtherSessionsAsync(string userId, string? currentSessionId, CancellationToken cancellationToken = default);
}

public interface IPasscodeStore
{
    Task<bool> HasPasscodeAsync(string userId, CancellationToken cancellationToken = default);
    Task SetPasscodeAsync(string userId, string passcode, CancellationToken cancellationToken = default);
    Task<bool> VerifyPasscodeAsync(string userId, string passcode, CancellationToken cancellationToken = default);
}

public interface ITwoFactorStore
{
    Task<TwoFactorSetupInfo> GetSetupInfoAsync(string userId, string issuerName, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<string>>> EnableAsync(string userId, string code, CancellationToken cancellationToken = default);
    Task<Result> DisableAsync(string userId, string code, CancellationToken cancellationToken = default);
    Task<bool> VerifyTwoFactorSignInAsync(string code, bool isRecoveryCode, CancellationToken cancellationToken = default);
}

public interface IUserPreferencesStore
{
    Task<UserPreferencesModel> GetAsync(string userId, CancellationToken cancellationToken = default);
    Task SaveAsync(string userId, UserPreferencesModel preferences, CancellationToken cancellationToken = default);
}

public interface IFeedbackStore
{
    Task<IReadOnlyList<FeedbackItemModel>> ListAsync(string? appId, string? status, string? currentUserId, CancellationToken cancellationToken = default);
    Task<FeedbackItemModel> CreateAsync(string userId, string authorName, string appId, string title, string description, string category, CancellationToken cancellationToken = default);
    Task<bool> ToggleVoteAsync(string feedbackItemId, string userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FeedbackCommentModel>> ListCommentsAsync(string feedbackItemId, CancellationToken cancellationToken = default);
    Task<FeedbackCommentModel?> AddCommentAsync(string feedbackItemId, string userId, string authorName, string body, CancellationToken cancellationToken = default);
    Task<bool> UpdateStatusAsync(string feedbackItemId, string status, string? targetRelease, CancellationToken cancellationToken = default);
}

public interface IBackChannelNotifier
{
    Task NotifySessionRevokedAsync(string userId, IReadOnlyList<string> sessionIds, CancellationToken cancellationToken = default);
    Task PublishEventAsync(string eventType, string appId, object payload, CancellationToken cancellationToken = default);
}
