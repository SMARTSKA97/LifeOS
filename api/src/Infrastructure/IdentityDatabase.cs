using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Identity.Infrastructure;

public sealed class UserAppConfigEntity
{
    public required string Id { get; set; }
    public required string UserId { get; set; }
    public required string AppId { get; set; }
    public required string ConfigKey { get; set; }
    public required string ProtectedValue { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class DataProtectionKeyEntity
{
    public required string Id { get; set; }
    public required string FriendlyName { get; set; }
    public required string Xml { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class UserSessionEntity
{
    public required string Id { get; set; }
    public required string UserId { get; set; }
    public required string Device { get; set; }
    public required string IpAddress { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime LastActiveUtc { get; set; }
    public bool IsLocked { get; set; }
    public DateTime? RevokedUtc { get; set; }
}

public sealed class UserPasscodeEntity
{
    public required string UserId { get; set; }
    public required string PasscodeHash { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class UserPreferenceEntity
{
    public required string UserId { get; set; }
    public string Theme { get; set; } = "system";
    public string TimeZone { get; set; } = "UTC";
    public string? DefaultApp { get; set; }
    public int LockTimeoutMinutes { get; set; } = 15;
    public DateTime UpdatedUtc { get; set; }
}

public sealed class FeedbackItemEntity
{
    public required string Id { get; set; }
    public required string AppId { get; set; }
    public required string UserId { get; set; }
    public required string AuthorName { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public string Category { get; set; } = "Feature";
    public string Status { get; set; } = "Open";
    public string? TargetRelease { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class RoadmapMilestoneEntity
{
    public required string Id { get; set; }
    public required string ReleaseKey { get; set; }
    public required string Title { get; set; }
    public required string Timeframe { get; set; }
    public string AppId { get; set; } = "lifeos";
    public required string Summary { get; set; }
    public string Status { get; set; } = "Planned";
    public int SortOrder { get; set; }
    public DateOnly? TargetDate { get; set; }
    public DateOnly? ShippedDate { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class OnboardedAppEntity
{
    public required string Id { get; set; }
    public required string ClientId { get; set; }
    public required string DisplayName { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "App";
    public string Icon { get; set; } = "pi-box";
    public string Tone { get; set; } = "mint";
    public string Status { get; set; } = "Available";
    public string LaunchUrl { get; set; } = "/";
    public string? SettingsRoute { get; set; }
    public string? BackChannelLogoutUri { get; set; }
    public string? WebhookUrl { get; set; }
    public string RedirectUrisJson { get; set; } = "[]";
    public string PostLogoutRedirectUrisJson { get; set; } = "[]";
    public string ConfigKeysJson { get; set; } = "{}";
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class FeedbackCommentEntity
{
    public required string Id { get; set; }
    public required string FeedbackItemId { get; set; }
    public required string UserId { get; set; }
    public required string AuthorName { get; set; }
    public required string Body { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class FeedbackVoteEntity
{
    public required string FeedbackItemId { get; set; }
    public required string UserId { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class OutboxEventEntity
{
    public required string Id { get; set; }
    public required string EventType { get; set; }
    public required string AppId { get; set; }
    public required string PayloadJson { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? DeliveredUtc { get; set; }
}

public sealed class BlogPostEntity
{
    public required string Id { get; set; }
    public required string Title { get; set; }
    public required string Slug { get; set; }
    public string Tag { get; set; } = "Platform";
    public string Excerpt { get; set; } = string.Empty;
    public required string ContentMarkdown { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class BlogPostCommentEntity
{
    public required string Id { get; set; }
    public required string BlogPostId { get; set; }
    public required string UserId { get; set; }
    public required string AuthorName { get; set; }
    public required string Body { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed class IdentityDatabase(DbContextOptions<IdentityDatabase> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<UserAppConfigEntity> UserAppConfigs => Set<UserAppConfigEntity>();
    public DbSet<DataProtectionKeyEntity> DataProtectionKeys => Set<DataProtectionKeyEntity>();
    public DbSet<UserSessionEntity> UserSessions => Set<UserSessionEntity>();
    public DbSet<UserPasscodeEntity> UserPasscodes => Set<UserPasscodeEntity>();
    public DbSet<UserPreferenceEntity> UserPreferences => Set<UserPreferenceEntity>();
    public DbSet<FeedbackItemEntity> FeedbackItems => Set<FeedbackItemEntity>();
    public DbSet<FeedbackCommentEntity> FeedbackComments => Set<FeedbackCommentEntity>();
    public DbSet<FeedbackVoteEntity> FeedbackVotes => Set<FeedbackVoteEntity>();
    public DbSet<OutboxEventEntity> OutboxEvents => Set<OutboxEventEntity>();
    public DbSet<BlogPostEntity> BlogPosts => Set<BlogPostEntity>();
    public DbSet<BlogPostCommentEntity> BlogPostComments => Set<BlogPostCommentEntity>();
    public DbSet<RoadmapMilestoneEntity> RoadmapMilestones => Set<RoadmapMilestoneEntity>();
    public DbSet<OnboardedAppEntity> OnboardedApps => Set<OnboardedAppEntity>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ApplicationUser>(user => user.Property(u => u.Name).HasMaxLength(100));
        builder.Entity<UserAppConfigEntity>(cfg =>
        {
            cfg.ToTable("UserAppConfigs");
            cfg.HasKey(c => c.Id);
            cfg.Property(c => c.AppId).HasMaxLength(64);
            cfg.Property(c => c.ConfigKey).HasMaxLength(64);
            cfg.HasIndex(c => new { c.UserId, c.AppId, c.ConfigKey }).IsUnique();
        });
        builder.Entity<DataProtectionKeyEntity>(key =>
        {
            key.ToTable("DataProtectionKeys");
            key.HasKey(k => k.Id);
        });
        builder.Entity<UserSessionEntity>(s =>
        {
            s.ToTable("UserSessions");
            s.HasKey(x => x.Id);
            s.HasIndex(x => new { x.UserId, x.RevokedUtc });
        });
        builder.Entity<UserPasscodeEntity>(p =>
        {
            p.ToTable("UserPasscodes");
            p.HasKey(x => x.UserId);
        });
        builder.Entity<UserPreferenceEntity>(p =>
        {
            p.ToTable("UserPreferences");
            p.HasKey(x => x.UserId);
        });
        builder.Entity<FeedbackItemEntity>(f =>
        {
            f.ToTable("FeedbackItems");
            f.HasKey(x => x.Id);
            f.HasIndex(x => new { x.AppId, x.Status });
        });
        builder.Entity<FeedbackCommentEntity>(c =>
        {
            c.ToTable("FeedbackComments");
            c.HasKey(x => x.Id);
        });
        builder.Entity<FeedbackVoteEntity>(v =>
        {
            v.ToTable("FeedbackVotes");
            v.HasKey(x => new { x.FeedbackItemId, x.UserId });
        });
        builder.Entity<OutboxEventEntity>(e =>
        {
            e.ToTable("OutboxEvents");
            e.HasKey(x => x.Id);
        });
        builder.Entity<BlogPostEntity>(b =>
        {
            b.ToTable("BlogPosts");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Slug).IsUnique();
        });
        builder.Entity<BlogPostCommentEntity>(c =>
        {
            c.ToTable("BlogPostComments");
            c.HasKey(x => x.Id);
        });
        builder.Entity<RoadmapMilestoneEntity>(m =>
        {
            m.ToTable("RoadmapMilestones");
            m.HasKey(x => x.Id);
            m.HasIndex(x => x.ReleaseKey).IsUnique();
        });
        builder.Entity<OnboardedAppEntity>(a =>
        {
            a.ToTable("OnboardedApps");
            a.HasKey(x => x.Id);
            a.Property(x => x.Id).HasMaxLength(64);
            a.Property(x => x.ClientId).HasMaxLength(64);
            a.HasIndex(x => x.ClientId).IsUnique();
        });
    }
}
