namespace LifeOS.Identity.Domain;

public sealed record BlogPostSummary(
    string Id,
    string Title,
    string Slug,
    string Tag,
    string Excerpt,
    bool IsPublished,
    DateTime? PublishedAt,
    DateTime UpdatedUtc);

public sealed record BlogPostDetail(
    string Id,
    string Title,
    string Slug,
    string Tag,
    string Excerpt,
    string ContentMarkdown,
    bool IsPublished,
    DateTime? PublishedAt,
    DateTime UpdatedUtc);

public sealed record BlogCommentModel(
    string Id,
    string BlogPostId,
    string AuthorName,
    string Body,
    DateTime CreatedUtc);

public sealed record AdminUserSummary(
    string Id,
    string UserName,
    string? Name,
    string? Email,
    IReadOnlyList<string> Roles);
