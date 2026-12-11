using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public sealed class ManageFeedback(IFeedbackStore store)
{
    private static readonly HashSet<string> ValidCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Feature", "Bug", "Improvement", "Integration"
    };

    private static readonly HashSet<string> ValidStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Open", "Under Process", "Planned", "In Progress", "Shipped"
    };

    public Task<IReadOnlyList<FeedbackItemModel>> ListAsync(
        string? appId, string? status, string? currentUserId, CancellationToken cancellationToken = default) =>
        store.ListAsync(appId?.Trim().ToLowerInvariant(), status?.Trim(), currentUserId, cancellationToken);

    public async Task<Result<FeedbackItemModel>> CreateAsync(
        string userId,
        string authorName,
        string? appId,
        string? title,
        string? description,
        string? category,
        CancellationToken cancellationToken = default)
    {
        var normalizedApp = string.IsNullOrWhiteSpace(appId) ? "lifeos" : appId.Trim().ToLowerInvariant();
        var cleanTitle = title?.Trim() ?? string.Empty;
        var cleanDesc = description?.Trim() ?? string.Empty;
        var cleanCat = string.IsNullOrWhiteSpace(category) || !ValidCategories.Contains(category.Trim())
            ? "Feature"
            : category.Trim();

        if (cleanTitle.Length is < 4 or > 160)
            return Result<FeedbackItemModel>.Failure("Feedback.InvalidTitle", "Title must be between 4 and 160 characters.");

        if (cleanDesc.Length is < 10 or > 4000)
            return Result<FeedbackItemModel>.Failure("Feedback.InvalidDescription", "Description must be between 10 and 4000 characters.");

        var item = await store.CreateAsync(userId, authorName, normalizedApp, cleanTitle, cleanDesc, cleanCat, cancellationToken);
        return Result<FeedbackItemModel>.Success(item);
    }

    public Task<bool> ToggleVoteAsync(string feedbackItemId, string userId, CancellationToken cancellationToken = default) =>
        store.ToggleVoteAsync(feedbackItemId, userId, cancellationToken);

    public Task<IReadOnlyList<FeedbackCommentModel>> ListCommentsAsync(
        string feedbackItemId, CancellationToken cancellationToken = default) =>
        store.ListCommentsAsync(feedbackItemId, cancellationToken);

    public async Task<Result<FeedbackCommentModel>> AddCommentAsync(
        string feedbackItemId, string userId, string authorName, string? body, CancellationToken cancellationToken = default)
    {
        var cleanBody = body?.Trim() ?? string.Empty;
        if (cleanBody.Length is < 2 or > 2000)
            return Result<FeedbackCommentModel>.Failure("Feedback.InvalidComment", "Comment must be between 2 and 2000 characters.");

        var comment = await store.AddCommentAsync(feedbackItemId, userId, authorName, cleanBody, cancellationToken);
        return comment is null
            ? Result<FeedbackCommentModel>.Failure("Feedback.NotFound", "Feedback item not found.")
            : Result<FeedbackCommentModel>.Success(comment);
    }

    public async Task<Result> UpdateStatusAsync(
        string feedbackItemId, string? status, string? targetRelease = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(status) || !ValidStatuses.Contains(status.Trim()))
            return Result.Failure("Feedback.InvalidStatus",
                "Status must be Open, Under Process, Planned, In Progress, or Shipped.");

        var normalizedRelease = string.IsNullOrWhiteSpace(targetRelease) ? null : targetRelease.Trim().ToLowerInvariant();
        return await store.UpdateStatusAsync(feedbackItemId, status.Trim(), normalizedRelease, cancellationToken)
            ? Result.Success()
            : Result.Failure("Feedback.NotFound", "Feedback item not found.");
    }
}
