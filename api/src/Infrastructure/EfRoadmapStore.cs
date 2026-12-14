using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Identity.Infrastructure;

internal sealed class EfRoadmapStore(IdentityDatabase db) : IRoadmapStore
{
    public async Task<IReadOnlyList<RoadmapMilestoneModel>> GetMilestonesAsync(CancellationToken cancellationToken = default) =>
        await db.RoadmapMilestones.AsNoTracking()
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.TargetDate ?? DateOnly.MaxValue)
            .ThenBy(m => m.Title)
            .Select(m => new RoadmapMilestoneModel(
                m.Id, m.ReleaseKey, m.Title, m.Timeframe, m.AppId, m.Summary, m.Status,
                m.SortOrder, m.UpdatedUtc, m.TargetDate, m.ShippedDate))
            .ToListAsync(cancellationToken);

    public async Task<RoadmapMilestoneModel> UpsertMilestoneAsync(
        UpsertMilestoneRequest request, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        RoadmapMilestoneEntity? existing = null;
        if (!string.IsNullOrWhiteSpace(request.Id))
            existing = await db.RoadmapMilestones.FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken);
        existing ??= await db.RoadmapMilestones.FirstOrDefaultAsync(m => m.ReleaseKey == request.ReleaseKey, cancellationToken);

        if (existing is null)
        {
            var entity = new RoadmapMilestoneEntity
            {
                Id = $"ms-{Guid.NewGuid():N}",
                ReleaseKey = request.ReleaseKey!,
                Title = request.Title!,
                Timeframe = request.Timeframe!,
                AppId = request.AppId ?? "lifeos",
                Summary = request.Summary ?? string.Empty,
                Status = request.Status ?? "Planned",
                SortOrder = request.SortOrder,
                TargetDate = request.TargetDate,
                ShippedDate = request.ShippedDate,
                UpdatedUtc = now
            };
            db.RoadmapMilestones.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            return new RoadmapMilestoneModel(entity.Id, entity.ReleaseKey, entity.Title, entity.Timeframe, entity.AppId, entity.Summary, entity.Status, entity.SortOrder, entity.UpdatedUtc, entity.TargetDate, entity.ShippedDate);
        }

        existing.ReleaseKey = request.ReleaseKey!;
        existing.Title = request.Title!;
        existing.Timeframe = request.Timeframe!;
        existing.AppId = request.AppId ?? "lifeos";
        existing.Summary = request.Summary ?? string.Empty;
        existing.Status = request.Status ?? "Planned";
        existing.SortOrder = request.SortOrder;
        existing.TargetDate = request.TargetDate;
        existing.ShippedDate = request.ShippedDate;
        existing.UpdatedUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        return new RoadmapMilestoneModel(existing.Id, existing.ReleaseKey, existing.Title, existing.Timeframe, existing.AppId, existing.Summary, existing.Status, existing.SortOrder, existing.UpdatedUtc, existing.TargetDate, existing.ShippedDate);
    }

    public async Task<bool> DeleteMilestoneAsync(string id, CancellationToken cancellationToken = default)
    {
        var deleted = await db.RoadmapMilestones.Where(m => m.Id == id).ExecuteDeleteAsync(cancellationToken);
        return deleted > 0;
    }
}
