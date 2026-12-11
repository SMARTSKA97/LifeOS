using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Identity.Infrastructure;

internal sealed class EfBlogStore(IdentityDatabase db) : IBlogStore
{
    public async Task<IReadOnlyList<BlogPostSummary>> GetPublishedAsync(
        string? search, string? tag, CancellationToken cancellationToken = default)
    {
        var query = db.BlogPosts.AsNoTracking().Where(p => p.IsPublished);
        if (!string.IsNullOrWhiteSpace(tag) && !string.Equals(tag, "All", StringComparison.OrdinalIgnoreCase))
            query = query.Where(p => p.Tag == tag);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToLowerInvariant();
            query = query.Where(p =>
                p.Title.ToLower().Contains(term) ||
                p.Excerpt.ToLower().Contains(term));
        }

        return await query
            .OrderByDescending(p => p.PublishedAt ?? p.CreatedUtc)
            .Select(p => new BlogPostSummary(p.Id, p.Title, p.Slug, p.Tag, p.Excerpt, p.IsPublished, p.PublishedAt, p.UpdatedUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<BlogPostDetail?> GetPublishedBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        var p = await db.BlogPosts.AsNoTracking().FirstOrDefaultAsync(x => x.Slug == slug && x.IsPublished, cancellationToken);
        return p is null
            ? null
            : new BlogPostDetail(p.Id, p.Title, p.Slug, p.Tag, p.Excerpt, p.ContentMarkdown, p.IsPublished, p.PublishedAt, p.UpdatedUtc);
    }

    public async Task<IReadOnlyList<BlogCommentModel>> GetCommentsAsync(string slug, CancellationToken cancellationToken = default)
    {
        var postId = await db.BlogPosts.AsNoTracking()
            .Where(p => p.Slug == slug && p.IsPublished)
            .Select(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (postId is null) return [];

        return await db.BlogPostComments.AsNoTracking()
            .Where(c => c.BlogPostId == postId)
            .OrderBy(c => c.CreatedUtc)
            .Select(c => new BlogCommentModel(c.Id, c.BlogPostId, c.AuthorName, c.Body, c.CreatedUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<BlogCommentModel?> AddCommentAsync(
        string slug, string userId, string authorName, string body, CancellationToken cancellationToken = default)
    {
        var postId = await db.BlogPosts.AsNoTracking()
            .Where(p => p.Slug == slug && p.IsPublished)
            .Select(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (postId is null) return null;

        var entity = new BlogPostCommentEntity
        {
            Id = $"bc-{Guid.NewGuid():N}",
            BlogPostId = postId,
            UserId = userId,
            AuthorName = authorName,
            Body = body,
            CreatedUtc = DateTime.UtcNow
        };
        db.BlogPostComments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new BlogCommentModel(entity.Id, entity.BlogPostId, entity.AuthorName, entity.Body, entity.CreatedUtc);
    }

    public async Task<IReadOnlyList<BlogPostDetail>> GetAllForAdminAsync(CancellationToken cancellationToken = default) =>
        await db.BlogPosts.AsNoTracking()
            .OrderByDescending(p => p.UpdatedUtc)
            .Select(p => new BlogPostDetail(p.Id, p.Title, p.Slug, p.Tag, p.Excerpt, p.ContentMarkdown, p.IsPublished, p.PublishedAt, p.UpdatedUtc))
            .ToListAsync(cancellationToken);

    public async Task<BlogPostDetail> UpsertAsync(UpsertBlogPostRequest request, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        BlogPostEntity? existing = null;
        if (!string.IsNullOrWhiteSpace(request.Id))
            existing = await db.BlogPosts.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (existing is null)
        {
            var entity = new BlogPostEntity
            {
                Id = $"post-{Guid.NewGuid():N}",
                Title = request.Title!,
                Slug = request.Slug!,
                Tag = request.Tag ?? "Platform",
                Excerpt = request.Excerpt ?? string.Empty,
                ContentMarkdown = request.ContentMarkdown!,
                IsPublished = request.IsPublished,
                PublishedAt = request.IsPublished ? now : null,
                CreatedUtc = now,
                UpdatedUtc = now
            };
            db.BlogPosts.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            return new BlogPostDetail(entity.Id, entity.Title, entity.Slug, entity.Tag, entity.Excerpt, entity.ContentMarkdown, entity.IsPublished, entity.PublishedAt, entity.UpdatedUtc);
        }

        existing.Title = request.Title!;
        existing.Slug = request.Slug!;
        existing.Tag = request.Tag ?? "Platform";
        existing.Excerpt = request.Excerpt ?? string.Empty;
        existing.ContentMarkdown = request.ContentMarkdown!;
        if (request.IsPublished && !existing.IsPublished)
            existing.PublishedAt = now;
        existing.IsPublished = request.IsPublished;
        existing.UpdatedUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        return new BlogPostDetail(existing.Id, existing.Title, existing.Slug, existing.Tag, existing.Excerpt, existing.ContentMarkdown, existing.IsPublished, existing.PublishedAt, existing.UpdatedUtc);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var deleted = await db.BlogPosts.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
        return deleted > 0;
    }
}
