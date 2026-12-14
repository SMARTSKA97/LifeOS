using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using LifeOS.Identity.Presentation;
using Xunit;

namespace LifeOS.Identity.Tests;

public sealed class Phase0SecurityTests
{
    [Fact]
    public void L01_VaultAccessPolicy_Denies_CrossApp_And_Disabled_Clients()
    {
        var catalog = new FakeCatalog(
        [
            new OnboardedAppDefinition { Id = "finplanner", ClientId = "finplanner", IsEnabled = true },
            new OnboardedAppDefinition { Id = "healthos", ClientId = "healthos", IsEnabled = true },
            new OnboardedAppDefinition { Id = "disabled-app", ClientId = "disabled-app", IsEnabled = false }
        ]);

        // Cross-app access must be denied
        Assert.False(VaultAccessPolicy.IsAuthorized(catalog, "healthos", "finplanner"));
        // Disabled app must be denied even with matching client
        Assert.False(VaultAccessPolicy.IsAuthorized(catalog, "disabled-app", "disabled-app"));
        // Unknown app must be denied
        Assert.False(VaultAccessPolicy.IsAuthorized(catalog, "unknown", "finplanner"));
        // Matching enabled client/app must be allowed
        Assert.True(VaultAccessPolicy.IsAuthorized(catalog, "healthos", "healthos"));
    }

    [Fact]
    public async Task L02_SessionSecurityPolicy_Denies_Missing_And_Revoked_Sessions()
    {
        var sessions = new FakeSessionStore();
        await sessions.CreateSessionAsync("sid-active", "user-1", "Edge", "127.0.0.1");
        await sessions.CreateSessionAsync("sid-revoked", "user-1", "Edge", "127.0.0.1");
        await sessions.RevokeSessionAsync("user-1", "sid-revoked");
        await sessions.CreateSessionAsync("sid-locked", "user-1", "Edge", "127.0.0.1");
        await sessions.SetLockedAsync("sid-locked", "user-1", true);

        // Missing sid must be denied
        var missingSid = await SessionSecurityPolicy.ResolveActiveSessionAsync("user-1", null, sessions, CancellationToken.None);
        Assert.Null(missingSid.UserId);
        Assert.False(missingSid.IsLocked);

        // Revoked session must be denied
        var revoked = await SessionSecurityPolicy.ResolveActiveSessionAsync("user-1", "sid-revoked", sessions, CancellationToken.None);
        Assert.Null(revoked.UserId);

        // Locked active session must report IsLocked = true
        var locked = await SessionSecurityPolicy.ResolveActiveSessionAsync("user-1", "sid-locked", sessions, CancellationToken.None);
        Assert.Equal("user-1", locked.UserId);
        Assert.True(locked.IsLocked);

        // Active unlocked session must succeed
        var active = await SessionSecurityPolicy.ResolveActiveSessionAsync("user-1", "sid-active", sessions, CancellationToken.None);
        Assert.Equal("user-1", active.UserId);
        Assert.False(active.IsLocked);
    }

    [Fact]
    public void L03_Disabled_App_Is_Rejected_At_Authorization_Boundary()
    {
        var catalog = new FakeCatalog(
        [
            new OnboardedAppDefinition { Id = "finplanner", ClientId = "finplanner", IsEnabled = true },
            new OnboardedAppDefinition { Id = "healthos", ClientId = "healthos", IsEnabled = false }
        ]);

        Assert.True(SessionSecurityPolicy.IsClientEnabledForAuthorize(catalog, "finplanner"));
        Assert.False(SessionSecurityPolicy.IsClientEnabledForAuthorize(catalog, "healthos"));
    }

    private sealed class FakeCatalog(IReadOnlyList<OnboardedAppDefinition> apps) : IAppCatalog
    {
        public IReadOnlyList<OnboardedAppDefinition> GetAll() => apps.Where(a => a.IsEnabled).ToList();
        public bool IsKnownApp(string appId) => appId == "lifeos" || apps.Any(a => a.Id == appId);
        public bool IsAllowedConfigKey(string appId, string key, out bool isSecret)
        {
            isSecret = false;
            return false;
        }
    }

    private sealed class FakeSessionStore : ISessionStore
    {
        private readonly Dictionary<string, (string UserId, bool Active, bool Locked)> _state = new();

        public Task CreateSessionAsync(string sessionId, string userId, string device, string ipAddress, CancellationToken cancellationToken = default)
        {
            _state[sessionId] = (userId, true, false);
            return Task.CompletedTask;
        }

        public Task<SessionState> GetSessionStateAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
        {
            if (!_state.TryGetValue(sessionId, out var s) || s.UserId != userId || !s.Active)
                return Task.FromResult(new SessionState(false, false));
            return Task.FromResult(new SessionState(true, s.Locked));
        }

        public Task TouchSessionAsync(string sessionId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<UserSessionInfo>> ListActiveSessionsAsync(string userId, string? currentSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UserSessionInfo>>([]);

        public Task SetLockedAsync(string sessionId, string userId, bool locked, CancellationToken cancellationToken = default)
        {
            if (_state.TryGetValue(sessionId, out var s) && s.UserId == userId)
                _state[sessionId] = (s.UserId, s.Active, locked);
            return Task.CompletedTask;
        }

        public Task<bool> RevokeSessionAsync(string userId, string sessionId, CancellationToken cancellationToken = default)
        {
            if (_state.TryGetValue(sessionId, out var s) && s.UserId == userId)
            {
                _state[sessionId] = (s.UserId, false, s.Locked);
                return Task.FromResult(true);
            }
            return Task.FromResult(false);
        }

        public Task<IReadOnlyList<string>> RevokeOtherSessionsAsync(string userId, string? currentSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }
}
