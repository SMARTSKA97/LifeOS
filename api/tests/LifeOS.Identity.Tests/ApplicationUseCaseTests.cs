using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using LifeOS.Identity.Infrastructure;
using LifeOS.Identity.Presentation;
using Xunit;

namespace LifeOS.Identity.Tests;

public sealed class PasswordSignInTests
{
    [Theory]
    [InlineData(null, "valid-password-15")]
    [InlineData("", "valid-password-15")]
    [InlineData("   ", "valid-password-15")]
    [InlineData("lifeos-demo", null)]
    [InlineData("lifeos-demo", "")]
    public async Task ExecuteAsync_WithMissingCredentials_ReturnsFalseWithoutCallingStore(string? identifier, string? password)
    {
        var store = new FakeUserAccountStore();
        var useCase = new PasswordSignIn(store);

        Assert.False(await useCase.ExecuteAsync(identifier, password));
        Assert.False(store.SignInCalled);
    }

    [Fact]
    public async Task ExecuteAsync_TrimsIdentifierAndForwardsCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        var store = new FakeUserAccountStore { SignInResult = true };
        var useCase = new PasswordSignIn(store);

        Assert.True(await useCase.ExecuteAsync("  user@example.com  ", "valid-password-15", cts.Token));
        Assert.Equal("user@example.com", store.LastSignInIdentifier);
        Assert.Equal(cts.Token, store.LastToken);
    }
}

public sealed class RegistrationAndRecoveryTests
{
    private const string ValidPassword = "correct-horse-battery-staple";
    private static readonly DateTime ValidDob = new(1995, 5, 10, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task InitiateAndCompleteRegistration_CreatesVerifiedUserAndEmailsOtp()
    {
        var accounts = new FakeUserAccountStore();
        var otpStore = new InMemoryTestOtpStore();
        var hasher = new HmacOtpHasher("test-secret");
        var emailSender = new SpyEmailSender();

        var initiate = new InitiateRegistration(accounts, otpStore, hasher, emailSender);
        var complete = new CompleteRegistration(accounts, otpStore, hasher);

        var initResult = await initiate.ExecuteAsync(new InitiateRegistrationRequest(
            "Ada Lovelace", ValidDob, "Ada@Example.com", "ada_lovelace", ValidPassword, ValidPassword));

        Assert.True(initResult.IsSuccess);
        Assert.Single(emailSender.Sent);
        var otp = ExtractOtpFromHtml(emailSender.Sent[0].HtmlBody);
        Assert.Equal(6, otp.Length);

        var completeResult = await complete.ExecuteAsync(new CompleteRegistrationRequest("ada@example.com", otp));
        Assert.True(completeResult.IsSuccess);
        Assert.Equal("ada_lovelace", completeResult.Value!.UserName);
        Assert.NotNull(accounts.CreatedUser);
        Assert.Equal("ada@example.com", accounts.CreatedUser!.Email);
    }

    [Fact]
    public async Task InitiateRegistration_RejectsMismatchedPasswords()
    {
        var accounts = new FakeUserAccountStore();
        var otpStore = new InMemoryTestOtpStore();
        var hasher = new HmacOtpHasher("test-secret");
        var emailSender = new SpyEmailSender();

        var initiate = new InitiateRegistration(accounts, otpStore, hasher, emailSender);
        var result = await initiate.ExecuteAsync(new InitiateRegistrationRequest(
            "Ada", ValidDob, "ada@example.com", "ada_lovelace", ValidPassword, ValidPassword + "x"));

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.PasswordMismatch", result.Error!.Code);
        Assert.Empty(emailSender.Sent);
    }

    [Fact]
    public async Task CompleteRegistration_LocksOutAfterFiveWrongOtpAttempts()
    {
        var accounts = new FakeUserAccountStore();
        var otpStore = new InMemoryTestOtpStore();
        var hasher = new HmacOtpHasher("test-secret");
        var emailSender = new SpyEmailSender();

        var initiate = new InitiateRegistration(accounts, otpStore, hasher, emailSender);
        var complete = new CompleteRegistration(accounts, otpStore, hasher);

        await initiate.ExecuteAsync(new InitiateRegistrationRequest(
            "Ada", ValidDob, "ada@example.com", "ada_lovelace", ValidPassword, ValidPassword));

        for (var i = 0; i < 5; i++)
        {
            var attempt = await complete.ExecuteAsync(new CompleteRegistrationRequest("ada@example.com", "000000"));
            Assert.Equal("Auth.InvalidOtp", attempt.Error!.Code);
        }

        var locked = await complete.ExecuteAsync(new CompleteRegistrationRequest("ada@example.com", "000000"));
        Assert.Equal("Auth.TooManyAttempts", locked.Error!.Code);
    }

    [Fact]
    public async Task ForgotVerifyAndResetPassword_ResetsPasswordAndDoesNotEnumerateUnknownEmails()
    {
        var accounts = new FakeUserAccountStore { ExistingEmail = "ada@example.com" };
        var otpStore = new InMemoryTestOtpStore();
        var hasher = new HmacOtpHasher("test-secret");
        var emailSender = new SpyEmailSender();

        var forgot = new ForgotPassword(accounts, otpStore, hasher, emailSender);
        var verify = new VerifyResetOtp(otpStore, hasher);
        var reset = new ResetPassword(accounts, otpStore, hasher);

        var unknownResult = await forgot.ExecuteAsync(new ForgotPasswordRequest("nobody@example.com"));
        Assert.True(unknownResult.IsSuccess);
        Assert.Empty(emailSender.Sent);

        var knownResult = await forgot.ExecuteAsync(new ForgotPasswordRequest("Ada@Example.com"));
        Assert.True(knownResult.IsSuccess);
        Assert.Single(emailSender.Sent);

        var otp = ExtractOtpFromHtml(emailSender.Sent[0].HtmlBody);
        var verifyResult = await verify.ExecuteAsync(new VerifyOtpRequest("ada@example.com", otp));
        Assert.True(verifyResult.IsSuccess);

        var resetResult = await reset.ExecuteAsync(new ResetPasswordRequest(
            "ada@example.com", otp, "new-super-secret-password-15", "new-super-secret-password-15"));
        Assert.True(resetResult.IsSuccess);
        Assert.Equal("ada@example.com", accounts.ResetEmail);
    }

    private static string ExtractOtpFromHtml(string html)
    {
        var match = System.Text.RegularExpressions.Regex.Match(html, @"letter-spacing:8px[^>]*>\s*(\d{6})\s*<");
        Assert.True(match.Success, "Expected 6-digit OTP in email HTML.");
        return match.Groups[1].Value;
    }
}

public sealed class IdentityWebTests
{
    [Fact]
    public void ResolveReturnUrl_AllowsAuthorizeQueryPath()
    {
        const string url = "/connect/authorize?client_id=finplanner&response_type=code";
        Assert.Equal(url, IdentityWeb.ResolveReturnUrl(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example/connect/authorize?x=1")]
    [InlineData("//evil.example/connect/authorize?x=1")]
    [InlineData("/apps")]
    [InlineData("/connect/authorize?\r\nX-Injected: true")]
    public void ResolveReturnUrl_RejectsUnsafeOrNonAuthorizePaths(string? returnUrl)
    {
        Assert.Equal("/apps", IdentityWeb.ResolveReturnUrl(returnUrl));
        Assert.Equal("https://portal.example/apps", IdentityWeb.ResolveReturnUrl(returnUrl, "https://portal.example/"));
    }
}

public sealed class AppConfigTests
{
    private static readonly IAppCatalog TestCatalog = new FakeAppCatalog();

    [Fact]
    public async Task SetAndGetAppConfig_MasksSecretForUserAndDecryptsForAppBackend()
    {
        var store = new InMemoryTestAppConfigStore(TestCatalog);
        var manager = new ManageAppConfig(store, TestCatalog);

        var setKey = await manager.SetForUserAsync("user-1", "healthos", "intervals_icu_api_key", "icu_secret_987654");
        var setAthlete = await manager.SetForUserAsync("user-1", "healthos", "intervals_icu_athlete_id", "i12345");

        Assert.True(setKey.IsSuccess);
        Assert.True(setAthlete.IsSuccess);

        var masked = await manager.GetForUserAsync("user-1", "healthos");
        Assert.True(masked.IsSuccess);
        var keyItem = Assert.Single(masked.Value!, i => i.Key == "intervals_icu_api_key");
        Assert.True(keyItem.IsSecret);
        Assert.EndsWith("7654", keyItem.MaskedValue);
        Assert.DoesNotContain("icu_secret", keyItem.MaskedValue);

        var decrypted = await manager.GetForAppBackendAsync("user-1", "healthos");
        Assert.True(decrypted.IsSuccess);
        Assert.Contains(decrypted.Value!, i => i.Key == "intervals_icu_api_key" && i.Value == "icu_secret_987654");
        Assert.Contains(decrypted.Value!, i => i.Key == "intervals_icu_athlete_id" && i.Value == "i12345");
    }

    [Fact]
    public async Task SetAppConfig_RejectsUnknownAppOrKey()
    {
        var manager = new ManageAppConfig(new InMemoryTestAppConfigStore(TestCatalog), TestCatalog);

        var badApp = await manager.SetForUserAsync("user-1", "unknown-app", "key", "val");
        var badKey = await manager.SetForUserAsync("user-1", "healthos", "bad_key", "val");

        Assert.Equal("AppConfig.InvalidKey", badApp.Error!.Code);
        Assert.Equal("AppConfig.InvalidKey", badKey.Error!.Code);
    }

    private sealed class FakeAppCatalog : IAppCatalog
    {
        private static readonly List<OnboardedAppDefinition> Apps =
        [
            new()
            {
                Id = "healthos",
                ClientId = "healthos",
                DisplayName = "HealthOS",
                ConfigKeys = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
                {
                    ["intervals_icu_api_key"] = true,
                    ["intervals_icu_athlete_id"] = false
                }
            }
        ];

        public IReadOnlyList<OnboardedAppDefinition> GetAll() => Apps;

        public bool IsKnownApp(string appId) =>
            Apps.Any(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase));

        public bool IsAllowedConfigKey(string appId, string key, out bool isSecret)
        {
            isSecret = false;
            var app = Apps.FirstOrDefault(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase));
            return app is not null && app.ConfigKeys.TryGetValue(key, out isSecret);
        }
    }

    private sealed class InMemoryTestAppConfigStore(IAppCatalog catalog) : IAppConfigStore
    {
        private readonly Dictionary<(string UserId, string AppId, string Key), string> _items = [];

        public Task<IReadOnlyList<MaskedAppConfigItem>> GetMaskedAsync(string userId, string appId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<MaskedAppConfigItem> list = _items
                .Where(kv => kv.Key.UserId == userId && kv.Key.AppId == appId)
                .Select(kv =>
                {
                    catalog.IsAllowedConfigKey(appId, kv.Key.Key, out var isSecret);
                    return new MaskedAppConfigItem(appId, kv.Key.Key, SecretMasker.MaskValue(kv.Value, isSecret), isSecret, DateTime.UtcNow);
                })
                .ToList();
            return Task.FromResult(list);
        }

        public Task<IReadOnlyList<DecryptedAppConfigItem>> GetDecryptedAsync(string userId, string appId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<DecryptedAppConfigItem> list = _items
                .Where(kv => kv.Key.UserId == userId && kv.Key.AppId == appId)
                .Select(kv => new DecryptedAppConfigItem(appId, kv.Key.Key, kv.Value, DateTime.UtcNow))
                .ToList();
            return Task.FromResult(list);
        }

        public Task UpsertAsync(string userId, string appId, string key, string value, CancellationToken cancellationToken = default)
        {
            _items[(userId, appId, key)] = value;
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(string userId, string appId, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Remove((userId, appId, key)));
    }
}

public sealed class HubFeaturesTests
{
    [Fact]
    public async Task PasscodeLockAndUnlock_EnforcesSixDigitPinAndUpdatesSessionState()
    {
        var sessions = new InMemoryTestSessionStore();
        await sessions.CreateSessionAsync("sid-1", "user-1", "Edge", "127.0.0.1");
        var passcodes = new InMemoryTestPasscodeStore();
        var security = new ManageSecurity(passcodes, sessions, new FakeTwoFactorStore(), new InMemoryTestPreferencesStore());

        var badPin = await security.SetPasscodeAsync("user-1", "123");
        Assert.Equal("Security.InvalidPasscode", badPin.Error!.Code);

        Assert.True((await security.SetPasscodeAsync("user-1", "123456")).IsSuccess);
        Assert.True((await security.LockSessionAsync("user-1", "sid-1")).IsSuccess);
        Assert.True((await sessions.GetSessionStateAsync("sid-1", "user-1")).IsLocked);

        var wrongUnlock = await security.UnlockSessionAsync("user-1", "sid-1", "000000");
        Assert.Equal("Security.WrongPasscode", wrongUnlock.Error!.Code);
        Assert.True((await sessions.GetSessionStateAsync("sid-1", "user-1")).IsLocked);

        Assert.True((await security.UnlockSessionAsync("user-1", "sid-1", "123456")).IsSuccess);
        Assert.False((await sessions.GetSessionStateAsync("sid-1", "user-1")).IsLocked);
    }

    [Fact]
    public async Task FeedbackHub_CreatesVotesAndCommentsAcrossApps()
    {
        var store = new InMemoryTestFeedbackStore();
        var feedback = new ManageFeedback(store);

        var created = await feedback.CreateAsync("user-1", "Ada", "healthos", "Sync HRV", "Pull morning HRV from Intervals.icu.", "Integration");
        Assert.True(created.IsSuccess);

        var voted = await feedback.ToggleVoteAsync(created.Value!.Id, "user-1");
        Assert.True(voted);

        var comment = await feedback.AddCommentAsync(created.Value.Id, "user-1", "Ada", "Would love this!");
        Assert.True(comment.IsSuccess);

        var list = await feedback.ListAsync("healthos", null, "user-1");
        var item = Assert.Single(list);
        Assert.Equal(1, item.VoteCount);
        Assert.Equal(1, item.CommentCount);
        Assert.True(item.HasVoted);
    }

    private sealed class InMemoryTestSessionStore : ISessionStore
    {
        private readonly Dictionary<string, (string UserId, bool Locked, bool Revoked)> _map = [];

        public Task CreateSessionAsync(string sessionId, string userId, string device, string ipAddress, CancellationToken cancellationToken = default)
        {
            _map[sessionId] = (userId, false, false);
            return Task.CompletedTask;
        }

        public Task<SessionState> GetSessionStateAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
        {
            if (!_map.TryGetValue(sessionId, out var s) || s.UserId != userId || s.Revoked)
                return Task.FromResult(new SessionState(false, false));
            return Task.FromResult(new SessionState(true, s.Locked));
        }

        public Task TouchSessionAsync(string sessionId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<UserSessionInfo>> ListActiveSessionsAsync(string userId, string? currentSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UserSessionInfo>>([]);

        public Task SetLockedAsync(string sessionId, string userId, bool locked, CancellationToken cancellationToken = default)
        {
            if (_map.TryGetValue(sessionId, out var s) && s.UserId == userId)
                _map[sessionId] = (s.UserId, locked, s.Revoked);
            return Task.CompletedTask;
        }

        public Task<bool> RevokeSessionAsync(string userId, string sessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<IReadOnlyList<string>> RevokeOtherSessionsAsync(string userId, string? currentSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class InMemoryTestPasscodeStore : IPasscodeStore
    {
        private readonly Dictionary<string, string> _pins = [];
        public Task<bool> HasPasscodeAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_pins.ContainsKey(userId));
        public Task SetPasscodeAsync(string userId, string passcode, CancellationToken cancellationToken = default)
        {
            _pins[userId] = passcode;
            return Task.CompletedTask;
        }
        public Task<bool> VerifyPasscodeAsync(string userId, string passcode, CancellationToken cancellationToken = default) =>
            Task.FromResult(_pins.TryGetValue(userId, out var p) && p == passcode);
    }

    private sealed class FakeTwoFactorStore : ITwoFactorStore
    {
        public Task<TwoFactorSetupInfo> GetSetupInfoAsync(string userId, string issuerName, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TwoFactorSetupInfo(false, "KEY", "otpauth://totp/LifeOS", 0));
        public Task<Result<IReadOnlyList<string>>> EnableAsync(string userId, string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlyList<string>>.Success(["CODE1"]));
        public Task<Result> DisableAsync(string userId, string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
        public Task<bool> VerifyTwoFactorSignInAsync(string code, bool isRecoveryCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryTestPreferencesStore : IUserPreferencesStore
    {
        public Task<UserPreferencesModel> GetAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new UserPreferencesModel("system", "UTC", null, 15, DateTime.UtcNow));
        public Task SaveAsync(string userId, UserPreferencesModel preferences, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryTestFeedbackStore : IFeedbackStore
    {
        private readonly List<FeedbackItemModel> _items = [];
        private readonly HashSet<(string Id, string UserId)> _votes = [];
        private readonly List<FeedbackCommentModel> _comments = [];

        public Task<IReadOnlyList<FeedbackItemModel>> ListAsync(string? appId, string? status, string? currentUserId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<FeedbackItemModel> list = _items
                .Where(i => string.IsNullOrEmpty(appId) || appId == "all" || i.AppId == appId)
                .Select(i => i with
                {
                    VoteCount = _votes.Count(v => v.Id == i.Id),
                    CommentCount = _comments.Count(c => c.FeedbackItemId == i.Id),
                    HasVoted = currentUserId is not null && _votes.Contains((i.Id, currentUserId))
                })
                .ToList();
            return Task.FromResult(list);
        }

        public Task<FeedbackItemModel> CreateAsync(string userId, string authorName, string appId, string title, string description, string category, CancellationToken cancellationToken = default)
        {
            var item = new FeedbackItemModel($"fb-{_items.Count + 1}", appId, authorName, title, description, category, "Open", 0, 0, false, DateTime.UtcNow);
            _items.Add(item);
            return Task.FromResult(item);
        }

        public Task<bool> ToggleVoteAsync(string feedbackItemId, string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_votes.Add((feedbackItemId, userId)) || !_votes.Remove((feedbackItemId, userId)));

        public Task<IReadOnlyList<FeedbackCommentModel>> ListCommentsAsync(string feedbackItemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<FeedbackCommentModel>>(_comments.Where(c => c.FeedbackItemId == feedbackItemId).ToList());

        public Task<FeedbackCommentModel?> AddCommentAsync(string feedbackItemId, string userId, string authorName, string body, CancellationToken cancellationToken = default)
        {
            var c = new FeedbackCommentModel($"c-{_comments.Count + 1}", feedbackItemId, authorName, body, DateTime.UtcNow);
            _comments.Add(c);
            return Task.FromResult<FeedbackCommentModel?>(c);
        }

        public Task<bool> UpdateStatusAsync(string feedbackItemId, string status, string? targetRelease, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task SetStatusAndRelease(string id, string status, string? targetRelease)
        {
            var idx = _items.FindIndex(i => i.Id == id);
            if (idx >= 0) _items[idx] = _items[idx] with { Status = status, TargetRelease = targetRelease };
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task RoadmapTimeline_AutoLinksUnderProcessAndPlannedFeedbackToMilestones()
    {
        var roadmapStore = new InMemoryTestRoadmapStore();
        var feedbackStore = new InMemoryTestFeedbackStore();
        var feedback = new ManageFeedback(feedbackStore);
        var roadmap = new ManageRoadmap(roadmapStore, feedbackStore);

        await roadmap.UpsertAsync(new UpsertMilestoneRequest(null, "v1-fin", "Finplanner Live", "Now", "finplanner", "Live", "Shipped", 1));
        await roadmap.UpsertAsync(new UpsertMilestoneRequest(null, "v2-health", "HealthOS Launch", "Q1 2027", "healthos", "Coming", "In Progress", 2));

        var created = await feedback.CreateAsync("user-1", "Ada", "healthos", "Add Garmin Sync", "Sync workouts from Garmin.", "Integration");
        Assert.True(created.IsSuccess);

        // Simulate Admin marking the item Under Process without manually specifying a milestone:
        await feedbackStore.SetStatusAndRelease(created.Value!.Id, "Under Process", null);

        var timeline = await roadmap.GetTimelineAsync("user-1");
        Assert.Equal(2, timeline.Count);
        var healthPhase = Assert.Single(timeline, p => p.Milestone.ReleaseKey == "v2-health");
        Assert.Single(healthPhase.LinkedFeedback, f => f.Title == "Add Garmin Sync" && f.Status == "Under Process");
    }

    private sealed class InMemoryTestRoadmapStore : IRoadmapStore
    {
        private readonly List<RoadmapMilestoneModel> _milestones = [];

        public Task<IReadOnlyList<RoadmapMilestoneModel>> GetMilestonesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RoadmapMilestoneModel>>(_milestones.OrderBy(m => m.SortOrder).ToList());

        public Task<RoadmapMilestoneModel> UpsertMilestoneAsync(UpsertMilestoneRequest request, CancellationToken cancellationToken = default)
        {
            var model = new RoadmapMilestoneModel($"ms-{_milestones.Count + 1}", request.ReleaseKey!, request.Title!, request.Timeframe!, request.AppId!, request.Summary!, request.Status!, request.SortOrder, DateTime.UtcNow);
            _milestones.Add(model);
            return Task.FromResult(model);
        }

        public Task<bool> DeleteMilestoneAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_milestones.RemoveAll(m => m.Id == id) > 0);
    }

    [Fact]
    public async Task Blog_CreatesSlugifiesPublishesAndComments()
    {
        var store = new InMemoryTestBlogStore();
        var blog = new ManageBlog(store);

        var created = await blog.UpsertAsync(new UpsertBlogPostRequest(
            null, "Hello LifeOS World!", null, "Platform", "Summary", "Full markdown body content here.", true));
        Assert.True(created.IsSuccess);
        Assert.Equal("hello-lifeos-world", created.Value!.Slug);

        var published = await blog.GetPublishedAsync(null, null);
        Assert.Single(published);

        var comment = await blog.AddCommentAsync("hello-lifeos-world", "user-1", "Ada", "Great post!");
        Assert.True(comment.IsSuccess);
        Assert.Single(await blog.GetCommentsAsync("hello-lifeos-world"));
    }

    private sealed class InMemoryTestBlogStore : IBlogStore
    {
        private readonly List<BlogPostDetail> _posts = [];
        private readonly List<BlogCommentModel> _comments = [];

        public Task<IReadOnlyList<BlogPostSummary>> GetPublishedAsync(string? search, string? tag, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BlogPostSummary>>(_posts
                .Where(p => p.IsPublished)
                .Select(p => new BlogPostSummary(p.Id, p.Title, p.Slug, p.Tag, p.Excerpt, p.IsPublished, p.PublishedAt, p.UpdatedUtc))
                .ToList());

        public Task<BlogPostDetail?> GetPublishedBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
            Task.FromResult(_posts.FirstOrDefault(p => p.Slug == slug && p.IsPublished));

        public Task<IReadOnlyList<BlogCommentModel>> GetCommentsAsync(string slug, CancellationToken cancellationToken = default)
        {
            var post = _posts.FirstOrDefault(p => p.Slug == slug && p.IsPublished);
            IReadOnlyList<BlogCommentModel> list = post is null ? [] : _comments.Where(c => c.BlogPostId == post.Id).ToList();
            return Task.FromResult(list);
        }

        public Task<BlogCommentModel?> AddCommentAsync(string slug, string userId, string authorName, string body, CancellationToken cancellationToken = default)
        {
            var post = _posts.FirstOrDefault(p => p.Slug == slug && p.IsPublished);
            if (post is null) return Task.FromResult<BlogCommentModel?>(null);
            var comment = new BlogCommentModel($"bc-{_comments.Count + 1}", post.Id, authorName, body, DateTime.UtcNow);
            _comments.Add(comment);
            return Task.FromResult<BlogCommentModel?>(comment);
        }

        public Task<IReadOnlyList<BlogPostDetail>> GetAllForAdminAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BlogPostDetail>>(_posts);

        public Task<BlogPostDetail> UpsertAsync(UpsertBlogPostRequest request, CancellationToken cancellationToken = default)
        {
            var detail = new BlogPostDetail($"p-{_posts.Count + 1}", request.Title!, request.Slug!, request.Tag!, request.Excerpt!, request.ContentMarkdown!, request.IsPublished, DateTime.UtcNow, DateTime.UtcNow);
            _posts.Add(detail);
            return Task.FromResult(detail);
        }

        public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_posts.RemoveAll(p => p.Id == id) > 0);
    }
}

internal sealed class FakeUserAccountStore : IUserAccountStore
{
    public bool SignInResult { get; set; }
    public bool SignInCalled { get; private set; }
    public string? LastSignInIdentifier { get; private set; }
    public CancellationToken LastToken { get; private set; }
    public string? ExistingEmail { get; set; }
    public string? ExistingUsername { get; set; }
    public PendingRegistration? CreatedUser { get; private set; }
    public string? ResetEmail { get; private set; }

    public Task<bool> TrySignInAsync(string identifier, string password, CancellationToken cancellationToken = default)
    {
        SignInCalled = true;
        LastSignInIdentifier = identifier;
        LastToken = cancellationToken;
        return Task.FromResult(SignInResult);
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) =>
        Task.FromResult(string.Equals(ExistingEmail, email, StringComparison.OrdinalIgnoreCase));

    public Task<bool> UserNameExistsAsync(string username, CancellationToken cancellationToken = default) =>
        Task.FromResult(string.Equals(ExistingUsername, username, StringComparison.OrdinalIgnoreCase));

    public Task<string?> ValidatePasswordAsync(string username, string email, string password, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public string HashPassword(string username, string email, string password) => "hashed:" + password;

    public Task<Result> CreateVerifiedUserAsync(PendingRegistration registration, CancellationToken cancellationToken = default)
    {
        CreatedUser = registration;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> ResetPasswordByEmailAsync(string email, string newPassword, CancellationToken cancellationToken = default)
    {
        ResetEmail = email;
        return Task.FromResult(Result.Success());
    }
}

internal sealed class SpyEmailSender : IEmailSender
{
    public List<MailMessage> Sent { get; } = [];

    public Task SendAsync(MailMessage message, CancellationToken cancellationToken = default)
    {
        Sent.Add(message);
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryTestOtpStore : IOtpStore
{
    private readonly HashSet<string> _cooldowns = [];
    private readonly Dictionary<string, string> _otps = [];
    private readonly Dictionary<string, int> _attempts = [];
    private readonly Dictionary<string, PendingRegistration> _pending = [];

    public Task<bool> TryAcquireCooldownAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default) =>
        Task.FromResult(_cooldowns.Add(key));

    public Task StoreOtpAsync(string otpKey, string attemptsKey, string otpHash, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        _otps[otpKey] = otpHash;
        _attempts.Remove(attemptsKey);
        return Task.CompletedTask;
    }

    public Task<OtpVerificationStatus> VerifyOtpAsync(
        string otpKey,
        string attemptsKey,
        string expectedHash,
        int maxAttempts,
        bool consumeOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var count = _attempts.GetValueOrDefault(attemptsKey, 0) + 1;
        _attempts[attemptsKey] = count;
        if (count > maxAttempts)
        {
            _otps.Remove(otpKey);
            return Task.FromResult(OtpVerificationStatus.TooManyAttempts);
        }

        if (!_otps.TryGetValue(otpKey, out var stored) || stored != expectedHash)
            return Task.FromResult(OtpVerificationStatus.InvalidOrExpired);

        _attempts.Remove(attemptsKey);
        if (consumeOnSuccess)
            _otps.Remove(otpKey);

        return Task.FromResult(OtpVerificationStatus.Valid);
    }

    public Task StorePendingRegistrationAsync(string email, PendingRegistration pending, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        _pending[email] = pending;
        return Task.CompletedTask;
    }

    public Task<PendingRegistration?> GetPendingRegistrationAsync(string email, CancellationToken cancellationToken = default) =>
        Task.FromResult(_pending.GetValueOrDefault(email));

    public Task RemovePendingRegistrationAsync(string email, CancellationToken cancellationToken = default)
    {
        _pending.Remove(email);
        return Task.CompletedTask;
    }
}
