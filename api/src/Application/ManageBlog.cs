using LifeOS.Identity.Domain;

namespace LifeOS.Identity.Application;

public interface IBlogStore
{
    Task<IReadOnlyList<BlogPostSummary>> GetPublishedAsync(string? search, string? tag, CancellationToken cancellationToken = default);
    Task<BlogPostDetail?> GetPublishedBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlogCommentModel>> GetCommentsAsync(string slug, CancellationToken cancellationToken = default);
    Task<BlogCommentModel?> AddCommentAsync(string slug, string userId, string authorName, string body, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlogPostDetail>> GetAllForAdminAsync(CancellationToken cancellationToken = default);
    Task<BlogPostDetail> UpsertAsync(UpsertBlogPostRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

public sealed record UpsertBlogPostRequest(
    string? Id,
    string? Title,
    string? Slug,
    string? Tag,
    string? Excerpt,
    string? ContentMarkdown,
    bool IsPublished);

public sealed class ManageBlog(IBlogStore store)
{
    public Task<IReadOnlyList<BlogPostSummary>> GetPublishedAsync(
        string? search, string? tag, CancellationToken cancellationToken = default) =>
        store.GetPublishedAsync(search?.Trim(), tag?.Trim(), cancellationToken);

    public Task<BlogPostDetail?> GetPublishedBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
        store.GetPublishedBySlugAsync(slug.Trim().ToLowerInvariant(), cancellationToken);

    public Task<IReadOnlyList<BlogCommentModel>> GetCommentsAsync(string slug, CancellationToken cancellationToken = default) =>
        store.GetCommentsAsync(slug.Trim().ToLowerInvariant(), cancellationToken);

    public async Task<Result<BlogCommentModel>> AddCommentAsync(
        string slug, string userId, string authorName, string? body, CancellationToken cancellationToken = default)
    {
        var clean = body?.Trim() ?? string.Empty;
        if (clean.Length is < 2 or > 2000)
            return Result<BlogCommentModel>.Failure("Blog.InvalidComment", "Comment must be between 2 and 2000 characters.");

        var comment = await store.AddCommentAsync(slug.Trim().ToLowerInvariant(), userId, authorName, clean, cancellationToken);
        return comment is null
            ? Result<BlogCommentModel>.Failure("Blog.NotFound", "Blog post not found.")
            : Result<BlogCommentModel>.Success(comment);
    }

    public Task<IReadOnlyList<BlogPostDetail>> GetAllForAdminAsync(CancellationToken cancellationToken = default) =>
        store.GetAllForAdminAsync(cancellationToken);

    public async Task<Result<BlogPostDetail>> UpsertAsync(UpsertBlogPostRequest request, CancellationToken cancellationToken = default)
    {
        var title = request.Title?.Trim() ?? string.Empty;
        var slug = (request.Slug?.Trim() ?? string.Empty).ToLowerInvariant();
        var content = request.ContentMarkdown?.Trim() ?? string.Empty;

        if (title.Length is < 3 or > 200)
            return Result<BlogPostDetail>.Failure("Blog.InvalidTitle", "Title must be between 3 and 200 characters.");

        if (string.IsNullOrWhiteSpace(slug))
            slug = Slugify(title);

        if (slug.Length is < 3 or > 200 || !slug.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            return Result<BlogPostDetail>.Failure("Blog.InvalidSlug", "Slug may only contain lowercase letters, digits, and hyphens.");

        if (content.Length < 10)
            return Result<BlogPostDetail>.Failure("Blog.InvalidContent", "Content must be at least 10 characters.");

        var normalized = request with
        {
            Title = title,
            Slug = slug,
            Tag = string.IsNullOrWhiteSpace(request.Tag) ? "Platform" : request.Tag.Trim(),
            Excerpt = request.Excerpt?.Trim() ?? string.Empty,
            ContentMarkdown = content
        };

        return Result<BlogPostDetail>.Success(await store.UpsertAsync(normalized, cancellationToken));
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        store.DeleteAsync(id, cancellationToken);

    private static string Slugify(string title)
    {
        var chars = title.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
        var joined = new string(chars);
        while (joined.Contains("--", StringComparison.Ordinal))
            joined = joined.Replace("--", "-", StringComparison.Ordinal);
        return joined.Trim('-');
    }
}
