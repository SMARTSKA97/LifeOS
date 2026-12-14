namespace LifeOS.Identity.Domain;

public sealed record UserSessionInfo(
    string SessionId,
    string Device,
    string IpAddress,
    DateTime CreatedUtc,
    DateTime LastActiveUtc,
    bool IsLocked,
    bool IsCurrent);

public sealed record UserPreferencesModel(
    string Theme,
    string TimeZone,
    string? DefaultApp,
    int LockTimeoutMinutes,
    DateTime UpdatedUtc);

public sealed record TwoFactorSetupInfo(
    bool IsEnabled,
    string? SharedKey,
    string? AuthenticatorUri,
    int RecoveryCodesRemaining);

public sealed record FeedbackItemModel(
    string Id,
    string AppId,
    string AuthorName,
    string Title,
    string Description,
    string Category,
    string Status,
    int VoteCount,
    int CommentCount,
    bool HasVoted,
    DateTime CreatedUtc,
    string? TargetRelease = null);

public sealed record RoadmapMilestoneModel(
    string Id,
    string ReleaseKey,
    string Title,
    string Timeframe,
    string AppId,
    string Summary,
    string Status,
    int SortOrder,
    DateTime UpdatedUtc,
    DateOnly? TargetDate = null,
    DateOnly? ShippedDate = null);

public sealed record RoadmapPhaseView(
    RoadmapMilestoneModel Milestone,
    IReadOnlyList<FeedbackItemModel> LinkedFeedback);

public sealed record FeedbackCommentModel(
    string Id,
    string FeedbackItemId,
    string AuthorName,
    string Body,
    DateTime CreatedUtc);
