using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public interface IRoadmapStore
{
    Task<IReadOnlyList<RoadmapMilestoneModel>> GetMilestonesAsync(CancellationToken cancellationToken = default);
    Task<RoadmapMilestoneModel> UpsertMilestoneAsync(UpsertMilestoneRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteMilestoneAsync(string id, CancellationToken cancellationToken = default);
}

public sealed record UpsertMilestoneRequest(
    string? Id,
    string? ReleaseKey,
    string? Title,
    string? Timeframe,
    string? AppId,
    string? Summary,
    string? Status,
    int SortOrder,
    DateOnly? TargetDate = null,
    DateOnly? ShippedDate = null);

public sealed class ManageRoadmap(IRoadmapStore roadmapStore, IFeedbackStore feedbackStore)
{
    private static readonly HashSet<string> TimelineFeedbackStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Under Process", "Planned", "In Progress", "Shipped"
    };

    private static readonly HashSet<string> ValidMilestoneStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shipped", "In Progress", "Planned", "Under Process"
    };

    public async Task<IReadOnlyList<RoadmapPhaseView>> GetTimelineAsync(
        string? currentUserId, CancellationToken cancellationToken = default)
    {
        var milestones = await roadmapStore.GetMilestonesAsync(cancellationToken);
        var allFeedback = await feedbackStore.ListAsync(null, null, currentUserId, cancellationToken);
        var activeFeedback = allFeedback.Where(f => TimelineFeedbackStatuses.Contains(f.Status)).ToList();

        var buckets = milestones.ToDictionary(m => m.ReleaseKey, _ => new List<FeedbackItemModel>(), StringComparer.OrdinalIgnoreCase);

        foreach (var item in activeFeedback)
        {
            var targetKey = ResolveMilestoneKey(item, milestones);
            if (targetKey is not null && buckets.TryGetValue(targetKey, out var bucket))
                bucket.Add(item);
        }

        return milestones
            .Select(m => new RoadmapPhaseView(
                m,
                buckets[m.ReleaseKey].OrderByDescending(f => f.VoteCount).ThenByDescending(f => f.CreatedUtc).ToList()))
            .ToList();
    }

    public async Task<Result<RoadmapMilestoneModel>> UpsertAsync(
        UpsertMilestoneRequest request, CancellationToken cancellationToken = default)
    {
        var title = request.Title?.Trim() ?? string.Empty;
        var timeframe = request.Timeframe?.Trim() ?? string.Empty;
        var summary = request.Summary?.Trim() ?? string.Empty;
        var status = string.IsNullOrWhiteSpace(request.Status) || !ValidMilestoneStatuses.Contains(request.Status.Trim())
            ? "Planned"
            : request.Status.Trim();

        if (title.Length is < 3 or > 160)
            return Result<RoadmapMilestoneModel>.Failure("Roadmap.InvalidTitle", "Title must be between 3 and 160 characters.");

        if (timeframe.Length is < 2 or > 64)
            return Result<RoadmapMilestoneModel>.Failure("Roadmap.InvalidTimeframe", "Timeframe is required.");

        var releaseKey = string.IsNullOrWhiteSpace(request.ReleaseKey)
            ? Slugify(title)
            : request.ReleaseKey.Trim().ToLowerInvariant();

        var normalized = request with
        {
            ReleaseKey = releaseKey,
            Title = title,
            Timeframe = timeframe,
            AppId = string.IsNullOrWhiteSpace(request.AppId) ? "lifeos" : request.AppId.Trim().ToLowerInvariant(),
            Summary = summary,
            Status = status
        };

        return Result<RoadmapMilestoneModel>.Success(await roadmapStore.UpsertMilestoneAsync(normalized, cancellationToken));
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        roadmapStore.DeleteMilestoneAsync(id, cancellationToken);

    private static string? ResolveMilestoneKey(FeedbackItemModel item, IReadOnlyList<RoadmapMilestoneModel> milestones)
    {
        if (!string.IsNullOrWhiteSpace(item.TargetRelease) &&
            milestones.Any(m => string.Equals(m.ReleaseKey, item.TargetRelease, StringComparison.OrdinalIgnoreCase)))
        {
            return item.TargetRelease;
        }

        if (string.Equals(item.Status, "Shipped", StringComparison.OrdinalIgnoreCase))
        {
            return milestones.LastOrDefault(m =>
                string.Equals(m.Status, "Shipped", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(m.AppId, item.AppId, StringComparison.OrdinalIgnoreCase))?.ReleaseKey
                ?? milestones.LastOrDefault(m => string.Equals(m.Status, "Shipped", StringComparison.OrdinalIgnoreCase))?.ReleaseKey;
        }

        return milestones.FirstOrDefault(m =>
            !string.Equals(m.Status, "Shipped", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(m.AppId, item.AppId, StringComparison.OrdinalIgnoreCase))?.ReleaseKey
            ?? milestones.FirstOrDefault(m => !string.Equals(m.Status, "Shipped", StringComparison.OrdinalIgnoreCase))?.ReleaseKey
            ?? milestones.LastOrDefault()?.ReleaseKey;
    }

    private static string Slugify(string text)
    {
        var chars = text.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
        var s = new string(chars);
        while (s.Contains("--", StringComparison.Ordinal))
            s = s.Replace("--", "-", StringComparison.Ordinal);
        return s.Trim('-');
    }
}
