using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.RateLimiting;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using LifeOS.Identity.Infrastructure;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LifeOS.Identity.Presentation;

internal static class IdentityWeb
{
    private const string AuthorizationPath = "/connect/authorize";
    private const string LogoutPath = "/connect/logout";
    private const string SessionCookieName = "LifeOS.Sid";

    public static void AddIdentityWeb(this IServiceCollection services, LifeOsOptions settings, IHostEnvironment environment)
    {
        services.AddProblemDetails();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = settings.CookieName;
            options.LoginPath = "/login";
            options.ReturnUrlParameter = "returnUrl";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = settings.RequireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = TimeSpan.FromHours(Math.Max(1, settings.SessionHours));
            options.SlidingExpiration = false;
        });
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-XSRF-TOKEN";
            options.Cookie.SecurePolicy = settings.RequireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        });
        services.AddAuthorization();
        services.AddRateLimiter(options =>
        {
            var limits = settings.RateLimiting;
            var window = TimeSpan.FromMinutes(Math.Max(1, limits.WindowMinutes));
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await context.HttpContext.Response.WriteAsJsonAsync(
                    new { error = "Too many attempts. Wait a minute and try again." }, cancellationToken);
            };
            options.AddPolicy("login", context => PartitionByIp(context, limits.LoginPermitLimit, window));
            options.AddPolicy("registration", context => PartitionByIp(context, limits.RegistrationPermitLimit, window));
            options.AddPolicy("otp", context => PartitionByIp(context, limits.OtpPermitLimit, window));
            options.AddPolicy("availability", context => PartitionByIp(context, limits.AvailabilityPermitLimit, window));
        });

        services.AddOpenIddict().AddServer(options =>
        {
            options.SetIssuer(new Uri(settings.IssuerUri, UriKind.Absolute))
                .SetAuthorizationEndpointUris(AuthorizationPath)
                .SetTokenEndpointUris("connect/token")
                .SetEndSessionEndpointUris(LogoutPath)
                .SetUserInfoEndpointUris("connect/userinfo")
                .AllowAuthorizationCodeFlow()
                .RequireProofKeyForCodeExchange()
                .SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(2))
                .RegisterScopes(settings.AllowedScopes.ToArray());

            if (!string.IsNullOrWhiteSpace(settings.SigningCertificatePath) && File.Exists(settings.SigningCertificatePath))
            {
                var cert = X509CertificateLoader.LoadPkcs12FromFile(
                    settings.SigningCertificatePath,
                    settings.SigningCertificatePassword);
                options.AddSigningCertificate(cert).AddEncryptionCertificate(cert);
            }
            else if (environment.IsDevelopment())
            {
                options.AddDevelopmentEncryptionCertificate().AddDevelopmentSigningCertificate();
            }
            else
            {
                throw new InvalidOperationException(
                    "LifeOS:SigningCertificatePath must be configured in non-Development environments.");
            }

            options.Configure(server => server.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));
            var aspNetCore = options.UseAspNetCore()
                .EnableAuthorizationEndpointPassthrough()
                .EnableEndSessionEndpointPassthrough();
            if (!settings.RequireHttps)
                aspNetCore.DisableTransportSecurityRequirement();
        });
    }

    private static RateLimitPartition<string> PartitionByIp(HttpContext context, int permitLimit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = window,
                QueueLimit = 0
            });

    public static void UseSecurityHeaders(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? string.Empty;
            var isImmutableAsset = path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                                   path.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
                                   path.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase);
            context.Response.Headers.CacheControl = isImmutableAsset
                ? "public, max-age=31536000, immutable"
                : "no-store";
            context.Response.Headers.ContentSecurityPolicy =
                "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data: https:; connect-src 'self'; form-action 'self'; base-uri 'self'; frame-ancestors 'none'";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
            await next();
        });
    }

    public static void MapIdentityEndpoints(this WebApplication app, string assetsPath)
    {
        IResult ShowAccountPage()
        {
            var page = Path.Combine(assetsPath, "index.html");
            return File.Exists(page)
                ? Results.File(page, "text/html; charset=utf-8")
                : Results.Text("Build the LifeOS UI with npm run build in LifeOS/ui, then restart the identity host.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/health/ready", async (IdentityDatabase db, IServiceProvider sp, CancellationToken ct) =>
        {
            var dbOk = await db.Database.CanConnectAsync(ct);
            var redis = sp.GetService<StackExchange.Redis.IConnectionMultiplexer>();
            var redisStatus = redis is null ? "disabled" : (redis.IsConnected ? "ok" : "degraded");
            return dbOk
                ? Results.Ok(new { status = "ready", database = "ok", redis = redisStatus })
                : Results.Json(new { status = "unready", database = "down", redis = redisStatus }, statusCode: StatusCodes.Status503ServiceUnavailable);
        });
        app.MapGet("/api/blog/rss", async (ManageBlog blog, IOptions<LifeOsOptions> options, CancellationToken ct) =>
        {
            var posts = await blog.GetPublishedAsync(null, null, ct);
            var baseUrl = string.IsNullOrWhiteSpace(options.Value.PortalUrl)
                ? options.Value.IssuerUri.TrimEnd('/')
                : options.Value.PortalUrl.TrimEnd('/');
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<rss version=\"2.0\"><channel>");
            sb.AppendLine("<title>LifeOS Blog &amp; Changelog</title>");
            sb.AppendLine($"<link>{System.Security.SecurityElement.Escape(baseUrl + "/blog")}</link>");
            sb.AppendLine("<description>Product updates, architecture deep dives, and release notes across LifeOS.</description>");
            foreach (var post in posts.Take(30))
            {
                var link = $"{baseUrl}/blog/{Uri.EscapeDataString(post.Slug)}";
                sb.AppendLine("<item>");
                sb.AppendLine($"<title>{System.Security.SecurityElement.Escape(post.Title)}</title>");
                sb.AppendLine($"<link>{System.Security.SecurityElement.Escape(link)}</link>");
                sb.AppendLine($"<guid>{System.Security.SecurityElement.Escape(link)}</guid>");
                sb.AppendLine($"<description>{System.Security.SecurityElement.Escape(post.Excerpt)}</description>");
                sb.AppendLine($"<pubDate>{(post.PublishedAt ?? post.UpdatedUtc):R}</pubDate>");
                sb.AppendLine("</item>");
            }
            sb.AppendLine("</channel></rss>");
            return Results.Content(sb.ToString(), "application/rss+xml; charset=utf-8");
        });
        app.MapGet("/", ShowAccountPage);
        app.MapGet("/features", ShowAccountPage);
        app.MapGet("/security", ShowAccountPage);
        app.MapGet("/roadmap", ShowAccountPage);
        app.MapGet("/insights", ShowAccountPage);
        app.MapGet("/about", ShowAccountPage);
        app.MapGet("/login", ShowAccountPage);
        app.MapGet("/register", ShowAccountPage);
        app.MapGet("/forgot-password", ShowAccountPage);
        app.MapGet("/reset-password", ShowAccountPage);
        app.MapGet("/apps", ShowAccountPage);
        app.MapGet("/settings", ShowAccountPage);
        app.MapGet("/feedback", ShowAccountPage);
        app.MapGet("/blog", ShowAccountPage);
        app.MapGet("/blog/{slug}", ShowAccountPage);
        app.MapGet("/admin", ShowAccountPage);

        app.MapGet("/login/form", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { field = tokens.FormFieldName, token = tokens.RequestToken });
        });

        app.MapGet("/api/apps", async (HttpContext context, IAppCatalog catalog, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is not null && locked)
                return Results.StatusCode(StatusCodes.Status423Locked);

            return Results.Ok(new
            {
                apps = catalog.GetAll().Select(a => new
                {
                    id = a.Id,
                    displayName = a.DisplayName,
                    description = a.Description,
                    category = a.Category,
                    icon = a.Icon,
                    tone = a.Tone,
                    status = a.Status,
                    launchUrl = a.LaunchUrl,
                    settingsRoute = a.SettingsRoute,
                    configKeys = a.ConfigKeys
                })
            });
        });

        app.MapPost("/login", SignInAsync).RequireRateLimiting("login");
        app.MapPost("/login/2fa", SignInTwoFactorAsync).RequireRateLimiting("otp");

        var authApi = app.MapGroup("/api/auth");
        authApi.MapGet("/session", async (
            HttpContext context,
            UserManager<ApplicationUser> users,
            ISessionStore sessions,
            IPasscodeStore passcodes,
            CancellationToken ct) =>
        {
            var userId = await GetAuthenticatedUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            var sid = context.Request.Cookies[SessionCookieName];
            if (string.IsNullOrEmpty(sid))
            {
                await context.SignOutAsync(IdentityConstants.ApplicationScheme);
                return Results.Unauthorized();
            }

            var state = await sessions.GetSessionStateAsync(sid, userId, ct);
            if (!state.IsActive)
            {
                await context.SignOutAsync(IdentityConstants.ApplicationScheme);
                context.Response.Cookies.Delete(SessionCookieName);
                return Results.Unauthorized();
            }
            await sessions.TouchSessionAsync(sid, ct);

            var hasPasscode = await passcodes.HasPasscodeAsync(userId, ct);
            var roles = await users.GetRolesAsync(user);
            return Results.Ok(new
            {
                id = user.Id,
                userName = user.UserName,
                name = user.Name,
                email = user.Email,
                isLocked = state.IsLocked,
                hasPasscode,
                roles
            });
        });

        authApi.MapPost("/logout", async (
            HttpContext context,
            IAntiforgery antiforgery,
            ManageSessions manageSessions,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var userId = await GetAuthenticatedUserIdAsync(context);
            var sid = context.Request.Cookies[SessionCookieName];
            if (userId is not null && !string.IsNullOrEmpty(sid))
                await manageSessions.RevokeAsync(userId, sid, ct);

            context.Response.Cookies.Delete(SessionCookieName);
            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            return Results.NoContent();
        });

        authApi.MapGet("/check-email", async (string? email, AccountAvailability availability, CancellationToken ct) =>
            Results.Ok(new { available = await availability.IsEmailAvailableAsync(email, ct) }))
            .RequireRateLimiting("availability");

        authApi.MapGet("/check-username", async (string? username, AccountAvailability availability, CancellationToken ct) =>
            Results.Ok(new { available = await availability.IsUserNameAvailableAsync(username, ct) }))
            .RequireRateLimiting("availability");

        authApi.MapPost("/register", InitiateRegistrationAsync).RequireRateLimiting("registration");
        authApi.MapPost("/verify-registration", CompleteRegistrationAsync).RequireRateLimiting("otp");
        authApi.MapPost("/forgot-password", ForgotPasswordAsync).RequireRateLimiting("otp");
        authApi.MapPost("/verify-otp", VerifyResetOtpAsync).RequireRateLimiting("otp");
        authApi.MapPost("/reset-password", ResetPasswordAsync).RequireRateLimiting("otp");

        // ── Session lock / unlock & device management ──────────────────────────────────
        app.MapPost("/api/session/lock", async (
            HttpContext context,
            IAntiforgery antiforgery,
            ManageSecurity security,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var userId = await GetAuthenticatedUserIdAsync(context);
            var sid = context.Request.Cookies[SessionCookieName];
            if (userId is null || string.IsNullOrEmpty(sid)) return Results.Unauthorized();

            var result = await security.LockSessionAsync(userId, sid, ct);
            return result.IsSuccess
                ? Results.Ok(new { locked = true })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        app.MapPost("/api/session/unlock", async (
            HttpContext context,
            PasscodePayload payload,
            IAntiforgery antiforgery,
            ManageSecurity security,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var userId = await GetAuthenticatedUserIdAsync(context);
            var sid = context.Request.Cookies[SessionCookieName];
            if (userId is null || string.IsNullOrEmpty(sid)) return Results.Unauthorized();

            var result = await security.UnlockSessionAsync(userId, sid, payload.Passcode, ct);
            return result.IsSuccess
                ? Results.Ok(new { locked = false })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        }).RequireRateLimiting("otp");

        var sessionsApi = app.MapGroup("/api/sessions");
        sessionsApi.MapGet("/", async (HttpContext context, ManageSessions manager, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var sid = context.Request.Cookies[SessionCookieName];
            return Results.Ok(new { sessions = await manager.ListAsync(userId, sid, ct) });
        });

        sessionsApi.MapPost("/{sessionId}/revoke", async (
            HttpContext context, string sessionId, IAntiforgery antiforgery, ManageSessions manager, ISessionStore store, CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var result = await manager.RevokeAsync(userId, sessionId, ct);
            return result.IsSuccess ? Results.NoContent() : Results.NotFound(new { error = result.Error!.Message });
        });

        sessionsApi.MapPost("/revoke-others", async (
            HttpContext context, IAntiforgery antiforgery, ManageSessions manager, ISessionStore store, CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var sid = context.Request.Cookies[SessionCookieName];
            var count = await manager.RevokeOthersAsync(userId, sid, ct);
            return Results.Ok(new { revoked = count });
        });

        // ── Security & Preferences settings ────────────────────────────────────────────
        app.MapGet("/api/settings/2fa", async (HttpContext context, ManageSecurity security, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            return Results.Ok(await security.GetTwoFactorInfoAsync(userId, "LifeOS", ct));
        });

        app.MapPost("/api/settings/2fa/enable", async (
            HttpContext context, TwoFactorCodePayload payload, IAntiforgery antiforgery, ManageSecurity security, ISessionStore store, CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var result = await security.EnableTwoFactorAsync(userId, payload.Code, ct);
            return result.IsSuccess
                ? Results.Ok(new { recoveryCodes = result.Value })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        app.MapPost("/api/settings/2fa/disable", async (
            HttpContext context, TwoFactorCodePayload payload, IAntiforgery antiforgery, ManageSecurity security, ISessionStore store, CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var result = await security.DisableTwoFactorAsync(userId, payload.Code, ct);
            return result.IsSuccess
                ? Results.Ok(new { disabled = true })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        app.MapGet("/api/settings/passcode", async (HttpContext context, ManageSecurity security, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            return Results.Ok(new { hasPasscode = await security.HasPasscodeAsync(userId, ct) });
        });

        app.MapPut("/api/settings/passcode", async (
            HttpContext context, PasscodePayload payload, IAntiforgery antiforgery, ManageSecurity security, ISessionStore store, CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var result = await security.SetPasscodeAsync(userId, payload.Passcode, ct);
            return result.IsSuccess
                ? Results.Ok(new { saved = true })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        app.MapGet("/api/settings/preferences", async (HttpContext context, ManageSecurity security, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            return Results.Ok(await security.GetPreferencesAsync(userId, ct));
        });

        app.MapPut("/api/settings/preferences", async (
            HttpContext context, UserPreferencesModel payload, IAntiforgery antiforgery, ManageSecurity security, ISessionStore store, CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var result = await security.SavePreferencesAsync(userId, payload, ct);
            return result.IsSuccess
                ? Results.Ok(new { saved = true })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        app.MapGet("/api/settings/profile", async (
            HttpContext context, UserManager<ApplicationUser> users, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            return Results.Ok(new
            {
                name = user.Name ?? string.Empty,
                dateOfBirth = user.DateOfBirth?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                email = user.Email ?? string.Empty,
                userName = user.UserName ?? string.Empty
            });
        });

        app.MapPut("/api/settings/profile", async (
            HttpContext context,
            UpdateProfilePayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var name = payload.Name?.Trim() ?? string.Empty;
            if (name.Length is < 1 or > 100 || name.Contains('<') || name.Contains('>'))
                return Results.BadRequest(new { error = "Enter a valid name (1–100 characters)." });

            DateTime? dob = null;
            if (!string.IsNullOrWhiteSpace(payload.DateOfBirth))
            {
                if (!DateTime.TryParseExact(payload.DateOfBirth.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed) ||
                    parsed.Date > DateTime.UtcNow.Date)
                {
                    return Results.BadRequest(new { error = "Enter a valid date of birth (YYYY-MM-DD)." });
                }
                dob = DateTime.SpecifyKind(parsed.Date, DateTimeKind.Utc);
            }

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            user.Name = name;
            user.DateOfBirth = dob;
            var updated = await users.UpdateAsync(user);
            return updated.Succeeded
                ? Results.Ok(new { saved = true })
                : Results.BadRequest(new { error = string.Join(" ", updated.Errors.Select(e => e.Description)) });
        });

        app.MapPost("/api/settings/change-password", async (
            HttpContext context,
            ChangePasswordPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            IBackChannelNotifier backChannel,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var currentPassword = payload.CurrentPassword ?? string.Empty;
            var newPassword = payload.NewPassword ?? string.Empty;
            if (newPassword.Length < AccountRules.MinPasswordLength)
                return Results.BadRequest(new { error = $"New password must be at least {AccountRules.MinPasswordLength} characters." });

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
            if (!result.Succeeded)
                return Results.BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });

            var sid = context.Request.Cookies[SessionCookieName];
            var revokedIds = await store.RevokeOtherSessionsAsync(userId, sid, ct);
            if (revokedIds.Count > 0)
                await backChannel.NotifySessionRevokedAsync(userId, revokedIds, ct);

            return Results.Ok(new { changed = true, otherSessionsRevoked = revokedIds.Count });
        });

        app.MapGet("/api/settings/export", async (
            HttpContext context,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            IUserPreferencesStore prefsStore,
            CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            var prefs = await prefsStore.GetAsync(userId, ct);
            var activeSessions = await store.ListActiveSessionsAsync(userId, context.Request.Cookies[SessionCookieName], ct);
            var export = new
            {
                exportedAtUtc = DateTime.UtcNow,
                account = new
                {
                    id = user.Id,
                    userName = user.UserName,
                    name = user.Name,
                    email = user.Email,
                    emailConfirmed = user.EmailConfirmed,
                    dateOfBirth = user.DateOfBirth?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    twoFactorEnabled = user.TwoFactorEnabled
                },
                preferences = prefs,
                sessions = activeSessions
            };
            return Results.Ok(export);
        });

        app.MapPost("/api/settings/delete-account", async (
            HttpContext context,
            DeleteAccountPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            IBackChannelNotifier backChannel,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            if (!await users.CheckPasswordAsync(user, payload.Password ?? string.Empty))
                return Results.BadRequest(new { error = "Incorrect password." });

            if (await users.IsInRoleAsync(user, "Admin"))
            {
                var admins = await users.GetUsersInRoleAsync("Admin");
                if (admins.Count <= 1)
                    return Results.BadRequest(new { error = "Promote another Admin before deleting the last Admin account." });
            }

            var active = await store.ListActiveSessionsAsync(userId, null, ct);
            var allIds = active.Select(s => s.SessionId).ToList();
            foreach (var sid in allIds)
                await store.RevokeSessionAsync(userId, sid, ct);
            if (allIds.Count > 0)
                await backChannel.NotifySessionRevokedAsync(userId, allIds, ct);

            var deleted = await users.DeleteAsync(user);
            if (!deleted.Succeeded)
                return Results.BadRequest(new { error = string.Join(" ", deleted.Errors.Select(e => e.Description)) });

            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            context.Response.Cookies.Delete(SessionCookieName);
            return Results.Ok(new { deleted = true });
        });

        // ── Uniform Multi-App Feedback Hub ─────────────────────────────────────────────
        var feedbackApi = app.MapGroup("/api/feedback");
        feedbackApi.MapGet("/", async (HttpContext context, string? appId, string? status, ManageFeedback feedback, IdentityDatabase db, CancellationToken ct) =>
        {
            var userId = await GetAuthenticatedUserIdAsync(context);
            var items = await feedback.ListAsync(appId, status, userId, ct);
            var ids = items.Select(i => i.Id).ToList();
            var ownIds = string.IsNullOrEmpty(userId) || ids.Count == 0
                ? []
                : await db.FeedbackItems.AsNoTracking()
                    .Where(f => ids.Contains(f.Id) && f.UserId == userId)
                    .Select(f => f.Id)
                    .ToListAsync(ct);
            return Results.Ok(new { items, ownIds });
        });

        feedbackApi.MapPost("/", async (
            HttpContext context,
            CreateFeedbackPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageFeedback feedback,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            var author = user?.Name ?? user?.UserName ?? "LifeOS User";
            var result = await feedback.CreateAsync(userId, author, payload.AppId, payload.Title, payload.Description, payload.Category, ct);
            return result.IsSuccess
                ? Results.Created($"/api/feedback/{result.Value!.Id}", result.Value)
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        }).RequireRateLimiting("otp");

        feedbackApi.MapPost("/ingest", async (
            HttpContext context,
            IngestFeedbackPayload payload,
            IOpenIddictApplicationManager appManager,
            ManageFeedback feedback,
            CancellationToken ct) =>
        {
            var clientId = context.Request.Headers["X-LifeOS-App-Id"].FirstOrDefault()?.Trim();
            var clientSecret = context.Request.Headers["X-LifeOS-Client-Secret"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
                return Results.Unauthorized();

            var oidcApp = await appManager.FindByClientIdAsync(clientId, ct);
            if (oidcApp is null || !await appManager.ValidateClientSecretAsync(oidcApp, clientSecret, ct))
                return Results.Unauthorized();

            var targetAppId = string.IsNullOrWhiteSpace(payload.AppId) ? clientId : payload.AppId.Trim();
            if (!string.Equals(targetAppId, clientId, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { error = "AppId must match X-LifeOS-App-Id." });

            var author = string.IsNullOrWhiteSpace(payload.AuthorName) ? clientId : payload.AuthorName.Trim();
            var category = string.IsNullOrWhiteSpace(payload.Category) ? "Bug" : payload.Category.Trim();
            var result = await feedback.CreateAsync($"app:{clientId}", author, targetAppId, payload.Title, payload.Description, category, ct);
            return result.IsSuccess
                ? Results.Created($"/api/feedback/{result.Value!.Id}", result.Value)
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        feedbackApi.MapPost("/{id}/vote", async (
            HttpContext context, string id, IAntiforgery antiforgery, ManageFeedback feedback, ISessionStore store, CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var voted = await feedback.ToggleVoteAsync(id, userId, ct);
            return Results.Ok(new { voted });
        });

        feedbackApi.MapGet("/{id}/comments", async (string id, ManageFeedback feedback, CancellationToken ct) =>
            Results.Ok(new { comments = await feedback.ListCommentsAsync(id, ct) }));

        feedbackApi.MapPost("/{id}/comments", async (
            HttpContext context,
            string id,
            CreateCommentPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageFeedback feedback,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            var author = user?.Name ?? user?.UserName ?? "LifeOS User";
            var result = await feedback.AddCommentAsync(id, userId, author, payload.Body, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        feedbackApi.MapDelete("/{id}", async (
            HttpContext context,
            string id,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            IdentityDatabase db,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            var isAdmin = user is not null && await users.IsInRoleAsync(user, "Admin");
            var deleted = await db.FeedbackItems
                .Where(f => f.Id == id && (isAdmin || (f.UserId == userId && f.Status == "Open")))
                .ExecuteDeleteAsync(ct);
            return deleted > 0 ? Results.NoContent() : Results.NotFound();
        });

        feedbackApi.MapPatch("/{id}/status", async (
            HttpContext context,
            string id,
            FeedbackStatusPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageFeedback feedback,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null || !await users.IsInRoleAsync(user, "Admin"))
                return Results.Forbid();

            var result = await feedback.UpdateStatusAsync(id, payload.Status, payload.TargetRelease, ct);
            return result.IsSuccess ? Results.Ok(new { updated = true }) : Results.BadRequest(new { error = result.Error!.Message });
        });

        // ── Live Timeline Roadmap ──────────────────────────────────────────────────────
        var roadmapApi = app.MapGroup("/api/roadmap");
        roadmapApi.MapGet("/", async (HttpContext context, ManageRoadmap roadmap, CancellationToken ct) =>
        {
            var userId = await GetAuthenticatedUserIdAsync(context);
            return Results.Ok(new { phases = await roadmap.GetTimelineAsync(userId, ct) });
        });

        roadmapApi.MapPost("/admin/upsert", async (
            HttpContext context,
            UpsertMilestoneRequest payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageRoadmap roadmap,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null || !await users.IsInRoleAsync(user, "Admin"))
                return Results.Forbid();

            var result = await roadmap.UpsertAsync(payload, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { error = result.Error!.Message });
        });

        roadmapApi.MapDelete("/admin/{id}", async (
            HttpContext context,
            string id,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageRoadmap roadmap,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null || !await users.IsInRoleAsync(user, "Admin"))
                return Results.Forbid();

            return await roadmap.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound();
        });

        // ── DB-Backed Blog & Comments ──────────────────────────────────────────────────
        var blogApi = app.MapGroup("/api/blog");
        blogApi.MapGet("/published", async (string? search, string? tag, ManageBlog blog, CancellationToken ct) =>
            Results.Ok(new { posts = await blog.GetPublishedAsync(search, tag, ct) }));

        blogApi.MapGet("/published/{slug}", async (string slug, ManageBlog blog, CancellationToken ct) =>
        {
            var post = await blog.GetPublishedBySlugAsync(slug, ct);
            return post is null ? Results.NotFound() : Results.Ok(post);
        });

        blogApi.MapGet("/published/{slug}/comments", async (string slug, ManageBlog blog, CancellationToken ct) =>
            Results.Ok(new { comments = await blog.GetCommentsAsync(slug, ct) }));

        blogApi.MapPost("/comments", async (
            HttpContext context,
            CreateBlogCommentPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageBlog blog,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            var author = user?.Name ?? user?.UserName ?? "LifeOS Member";
            var result = await blog.AddCommentAsync(payload.Slug ?? string.Empty, userId, author, payload.Body, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { error = result.Error!.Message });
        });

        blogApi.MapGet("/admin/all", async (
            HttpContext context, UserManager<ApplicationUser> users, ManageBlog blog, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null || !await users.IsInRoleAsync(user, "Admin"))
                return Results.Forbid();

            return Results.Ok(new { posts = await blog.GetAllForAdminAsync(ct) });
        });

        blogApi.MapPost("/admin/upsert", async (
            HttpContext context,
            UpsertBlogPostRequest payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageBlog blog,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null || !await users.IsInRoleAsync(user, "Admin"))
                return Results.Forbid();

            var result = await blog.UpsertAsync(payload, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { error = result.Error!.Message });
        });

        blogApi.MapDelete("/admin/{id}", async (
            HttpContext context,
            string id,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ManageBlog blog,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var user = await users.FindByIdAsync(userId);
            if (user is null || !await users.IsInRoleAsync(user, "Admin"))
                return Results.Forbid();

            return await blog.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound();
        });

        // ── Admin Bootstrap, Promotion & User Directory ────────────────────────────────
        var adminApi = app.MapGroup("/api/admin");
        adminApi.MapPost("/bootstrap", async (
            HttpContext context,
            BootstrapAdminPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            RoleManager<IdentityRole> roles,
            ISessionStore store,
            IOptions<LifeOsOptions> options,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var expected = options.Value.AdminBootstrapKey;
            if (string.IsNullOrWhiteSpace(expected))
                return Results.NotFound();

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var admins = await users.GetUsersInRoleAsync("Admin");
            if (admins.Count > 0)
                return Results.Conflict(new { error = "An Admin already exists. Ask an existing Admin to promote you." });

            if (!SecretMatches(expected, payload.SecretKey))
                return Results.Unauthorized();

            if (!await roles.RoleExistsAsync("Admin"))
                await roles.CreateAsync(new IdentityRole("Admin"));

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            var addResult = await users.AddToRoleAsync(user, "Admin");
            if (!addResult.Succeeded)
                return Results.BadRequest(new { error = string.Join(" ", addResult.Errors.Select(e => e.Description)) });

            loggerFactory.CreateLogger("LifeOS.AdminAudit")
                .LogWarning("Initial Admin bootstrapped: userId={UserId} userName={UserName}", user.Id, user.UserName);

            return Results.Ok(new { message = "Admin role granted.", roles = await users.GetRolesAsync(user) });
        }).RequireRateLimiting("otp");

        adminApi.MapPost("/promote", async (
            HttpContext context,
            PromoteAdminPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            RoleManager<IdentityRole> roles,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var caller = await users.FindByIdAsync(userId);
            if (caller is null || !await users.IsInRoleAsync(caller, "Admin"))
                return Results.Forbid();

            var identifier = payload.Identifier?.Trim() ?? string.Empty;
            var target = await users.FindByNameAsync(identifier) ?? await users.FindByEmailAsync(identifier);
            if (target is null)
                return Results.NotFound(new { error = "User not found." });

            if (!await roles.RoleExistsAsync("Admin"))
                await roles.CreateAsync(new IdentityRole("Admin"));

            if (!await users.IsInRoleAsync(target, "Admin"))
                await users.AddToRoleAsync(target, "Admin");

            return Results.Ok(new { message = $"{target.UserName} promoted to Admin." });
        });

        adminApi.MapPost("/demote", async (
            HttpContext context,
            PromoteAdminPayload payload,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var caller = await users.FindByIdAsync(userId);
            if (caller is null || !await users.IsInRoleAsync(caller, "Admin"))
                return Results.Forbid();

            var identifier = payload.Identifier?.Trim() ?? string.Empty;
            var target = await users.FindByIdAsync(identifier)
                ?? await users.FindByNameAsync(identifier)
                ?? await users.FindByEmailAsync(identifier);
            if (target is null)
                return Results.NotFound(new { error = "User not found." });

            if (target.Id == userId)
                return Results.BadRequest(new { error = "You cannot remove your own Admin role." });

            var admins = await users.GetUsersInRoleAsync("Admin");
            if (admins.Count <= 1 && await users.IsInRoleAsync(target, "Admin"))
                return Results.BadRequest(new { error = "At least one Admin must remain." });

            if (await users.IsInRoleAsync(target, "Admin"))
                await users.RemoveFromRoleAsync(target, "Admin");

            return Results.Ok(new { message = $"Admin role removed from {target.UserName}." });
        });

        adminApi.MapGet("/users", async (
            HttpContext context,
            int? page,
            int? pageSize,
            string? search,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var caller = await users.FindByIdAsync(userId);
            if (caller is null || !await users.IsInRoleAsync(caller, "Admin"))
                return Results.Forbid();

            var currentPage = Math.Max(1, page ?? 1);
            var size = Math.Clamp(pageSize ?? 20, 1, 100);
            var query = users.Users.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                query = query.Where(u =>
                    (u.UserName != null && u.UserName.ToLower().Contains(term)) ||
                    (u.Email != null && u.Email.ToLower().Contains(term)) ||
                    (u.Name != null && u.Name.ToLower().Contains(term)));
            }

            var totalCount = query.Count();
            var pageUsers = query
                .OrderBy(u => u.UserName)
                .Skip((currentPage - 1) * size)
                .Take(size)
                .ToList();

            var list = new List<AdminUserSummary>();
            foreach (var u in pageUsers)
            {
                var r = await users.GetRolesAsync(u);
                list.Add(new AdminUserSummary(u.Id, u.UserName ?? string.Empty, u.Name, u.Email, r.ToList()));
            }
            return Results.Ok(new { users = list, totalCount, page = currentPage, pageSize = size });
        });

        adminApi.MapGet("/apps", async (
            HttpContext context, EfAppCatalog catalog, UserManager<ApplicationUser> users, ISessionStore store, CancellationToken ct) =>
        {
            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var caller = await users.FindByIdAsync(userId);
            if (caller is null || !await users.IsInRoleAsync(caller, "Admin"))
                return Results.Forbid();

            return Results.Ok(new { apps = catalog.GetAllIncludingDisabled() });
        });

        adminApi.MapPost("/apps/upsert", async (
            HttpContext context,
            UpsertOnboardedAppRequest payload,
            IAntiforgery antiforgery,
            EfAppCatalog catalog,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var caller = await users.FindByIdAsync(userId);
            if (caller is null || !await users.IsInRoleAsync(caller, "Admin"))
                return Results.Forbid();

            var result = await catalog.UpsertAsync(payload, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        adminApi.MapDelete("/apps/{id}", async (
            string id,
            HttpContext context,
            IAntiforgery antiforgery,
            EfAppCatalog catalog,
            UserManager<ApplicationUser> users,
            ISessionStore store,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "Invalid antiforgery token." });

            var (userId, locked) = await GetUnlockedUserAsync(context, store, ct);
            if (userId is null) return Results.Unauthorized();
            if (locked) return Results.StatusCode(StatusCodes.Status423Locked);

            var caller = await users.FindByIdAsync(userId);
            if (caller is null || !await users.IsInRoleAsync(caller, "Admin"))
                return Results.Forbid();

            var deleted = await catalog.DeleteAsync(id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        var settingsApi = app.MapGroup("/api/settings/apps");
        settingsApi.MapGet("/{appId}", async (HttpContext context, string appId, ManageAppConfig manager, CancellationToken ct) =>
        {
            var userId = await GetAuthenticatedUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await manager.GetForUserAsync(userId, appId, ct);
            return result.IsSuccess
                ? Results.Ok(new { items = result.Value })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        }).RequireRateLimiting("login");

        settingsApi.MapPut("/{appId}", async (
            HttpContext context,
            string appId,
            UpsertAppConfigPayload payload,
            IAntiforgery antiforgery,
            ManageAppConfig manager,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "The form expired. Reload the page to try again." });

            var userId = await GetAuthenticatedUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await manager.SetForUserAsync(userId, appId, payload.Key, payload.Value, ct);
            return result.IsSuccess
                ? Results.Ok(new { saved = true })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        settingsApi.MapDelete("/{appId}/{key}", async (
            HttpContext context,
            string appId,
            string key,
            IAntiforgery antiforgery,
            ManageAppConfig manager,
            CancellationToken ct) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
                return Results.BadRequest(new { error = "The form expired. Reload the page to try again." });

            var userId = await GetAuthenticatedUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await manager.DeleteForUserAsync(userId, appId, key, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        });

        app.MapGet("/api/internal/app-config/{appId}/{subject}", async (
            HttpContext context,
            string appId,
            string subject,
            IOpenIddictApplicationManager applications,
            IAppCatalog catalog,
            UserManager<ApplicationUser> users,
            ManageAppConfig manager,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var clientId = context.Request.Headers["X-Client-Id"].ToString().Trim();
            var clientSecret = context.Request.Headers["X-Client-Secret"].ToString();
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
                return Results.Unauthorized();

            var client = await applications.FindByClientIdAsync(clientId, ct);
            if (client is null || !await applications.ValidateClientSecretAsync(client, clientSecret, ct))
                return Results.Unauthorized();

            if (!LifeOS.Identity.Presentation.VaultAccessPolicy.IsAuthorized(catalog, appId, clientId))
                return Results.Json(new { error = "Client is not authorized for this application vault." }, statusCode: StatusCodes.Status403Forbidden);

            var user = await users.FindByIdAsync(subject);
            if (user is null || await users.IsLockedOutAsync(user))
                return Results.NotFound(new { error = "Target user is unavailable." });

            var result = await manager.GetForAppBackendAsync(subject, appId, ct);
            if (result.IsSuccess)
            {
                loggerFactory.CreateLogger("LifeOS.VaultAudit")
                    .LogInformation("Vault read: client={ClientId} app={AppId} subject={Subject} keys={KeyCount}",
                        clientId, appId, subject, result.Value?.Count ?? 0);
            }
            return result.IsSuccess
                ? Results.Ok(new { items = result.Value })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        }).RequireRateLimiting("login");

        app.MapGet("/connect/userinfo", async (HttpContext context, UserManager<ApplicationUser> users, ISessionStore sessions, CancellationToken ct) =>
        {
            string? userId = null;
            IReadOnlyCollection<string> grantedScopes = ["openid", "profile", "email"];

            var tokenAuth = await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            if (tokenAuth.Succeeded && tokenAuth.Principal is not null)
            {
                userId = tokenAuth.Principal.FindFirstValue(Claims.Subject) ?? tokenAuth.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
                grantedScopes = tokenAuth.Principal.GetScopes().ToArray();
            }
            else
            {
                var (activeUserId, locked) = await GetUnlockedUserAsync(context, sessions, ct);
                if (locked) return Results.StatusCode(StatusCodes.Status423Locked);
                userId = activeUserId;
            }

            if (userId is null) return Results.Unauthorized();

            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            var claims = new Dictionary<string, object?> { ["sub"] = user.Id };
            if (grantedScopes.Contains(Scopes.Profile, StringComparer.Ordinal))
            {
                claims["preferred_username"] = user.UserName;
                claims["name"] = user.Name;
            }
            if (grantedScopes.Contains(Scopes.Email, StringComparer.Ordinal))
            {
                claims["email"] = user.Email;
            }
            return Results.Ok(claims);
        });

        app.MapMethods(LogoutPath, [HttpMethods.Get, HttpMethods.Post], async (
            HttpContext context,
            ManageSessions manageSessions,
            CancellationToken ct) =>
        {
            var userId = await GetAuthenticatedUserIdAsync(context);
            var sid = context.Request.Cookies[SessionCookieName];
            if (userId is not null && !string.IsNullOrEmpty(sid))
                await manageSessions.RevokeAsync(userId, sid, ct);

            context.Response.Cookies.Delete(SessionCookieName);
            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            return Results.SignOut(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        });

        app.MapMethods(AuthorizationPath, [HttpMethods.Get, HttpMethods.Post], (Delegate)AuthorizeAsync);
    }

    private static async Task<IResult> SignInAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        PasswordSignIn signIn,
        UserManager<ApplicationUser> users,
        ISessionStore sessions,
        IUserPreferencesStore prefsStore,
        IAppCatalog catalog,
        IOptions<LifeOsOptions> options,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The sign-in form expired. Open LifeOS again." });

        var form = await context.Request.ReadFormAsync(cancellationToken);
        var identifier = form["username"].ToString().Trim();
        var status = await signIn.ExecuteWithStatusAsync(identifier, form["password"].ToString(), cancellationToken);
        if (status == SignInStatus.RequiresTwoFactor)
            return Results.Ok(new { requiresTwoFactor = true });
        if (status != SignInStatus.Succeeded)
            return Results.Unauthorized();

        var signedInUser = await users.FindByNameAsync(identifier) ?? await users.FindByEmailAsync(identifier);
        await RecordBrowserSessionAsync(context, signedInUser?.Id, sessions, options.Value, cancellationToken);
        var resolved = await ResolveReturnUrlForUserAsync(context, form["returnUrl"], options.Value.PortalUrl, prefsStore, catalog, signedInUser?.Id, cancellationToken);
        return Results.Ok(new { returnUrl = resolved });
    }

    private static async Task<IResult> SignInTwoFactorAsync(
        HttpContext context,
        TwoFactorLoginPayload payload,
        IAntiforgery antiforgery,
        ITwoFactorStore twoFactor,
        SignInManager<ApplicationUser> signInManager,
        ISessionStore sessions,
        IUserPreferencesStore prefsStore,
        IAppCatalog catalog,
        IOptions<LifeOsOptions> options,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The sign-in form expired. Open LifeOS again." });

        var twoFactorUser = await signInManager.GetTwoFactorAuthenticationUserAsync();
        var ok = await twoFactor.VerifyTwoFactorSignInAsync(payload.Code?.Trim() ?? string.Empty, payload.IsRecoveryCode, cancellationToken);
        if (!ok)
            return Results.Unauthorized();

        await RecordBrowserSessionAsync(context, twoFactorUser?.Id, sessions, options.Value, cancellationToken);
        var resolved = await ResolveReturnUrlForUserAsync(context, payload.ReturnUrl, options.Value.PortalUrl, prefsStore, catalog, twoFactorUser?.Id, cancellationToken);
        return Results.Ok(new { returnUrl = resolved });
    }

    private static async Task<string> ResolveReturnUrlForUserAsync(
        HttpContext context,
        string? returnUrl,
        string? portalUrl,
        IUserPreferencesStore prefsStore,
        IAppCatalog catalog,
        string? explicitUserId,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl))
            return ResolveReturnUrl(returnUrl, portalUrl);

        var userId = explicitUserId ?? await GetAuthenticatedUserIdAsync(context);
        if (userId is not null)
        {
            try
            {
                var prefs = await prefsStore.GetAsync(userId, ct);
                if (!string.IsNullOrWhiteSpace(prefs.DefaultApp))
                {
                    var appDef = catalog.GetAll().FirstOrDefault(a =>
                        string.Equals(a.Id, prefs.DefaultApp, StringComparison.OrdinalIgnoreCase) &&
                        a.IsEnabled &&
                        string.Equals(a.Status, "Available", StringComparison.OrdinalIgnoreCase));
                    if (appDef is not null && !string.IsNullOrWhiteSpace(appDef.LaunchUrl))
                        return appDef.LaunchUrl;
                }
            }
            catch
            {
                // Fall back to default portal URL if preferences cannot be read (e.g., pending DB migration).
            }
        }

        return ResolveReturnUrl(returnUrl, portalUrl);
    }

    private static async Task RecordBrowserSessionAsync(
        HttpContext context, string? explicitUserId, ISessionStore sessions, LifeOsOptions settings, CancellationToken cancellationToken)
    {
        var userId = explicitUserId ?? await GetAuthenticatedUserIdAsync(context);
        if (userId is null) return;

        var sid = $"sid-{Guid.NewGuid():N}";
        var ua = context.Request.Headers.UserAgent.ToString();
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        await sessions.CreateSessionAsync(sid, userId, string.IsNullOrWhiteSpace(ua) ? "Browser" : ua, ip, cancellationToken);
        context.Response.Cookies.Append(SessionCookieName, sid, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = settings.RequireHttps,
            Expires = DateTimeOffset.UtcNow.AddHours(Math.Max(1, settings.SessionHours))
        });
    }

    private static async Task<IResult> InitiateRegistrationAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        InitiateRegistrationRequest payload,
        InitiateRegistration useCase,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The registration session expired. Reload the page to try again." });

        try
        {
            var result = await useCase.ExecuteAsync(payload, cancellationToken);
            return result.IsSuccess
                ? Results.Ok(new { message = result.Value })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        }
        catch (HttpRequestException)
        {
            return Results.Json(
                new { error = "Could not send verification email right now. Check email provider configuration." },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            loggerFactory.CreateLogger("LifeOS.Identity.Registration")
                .LogError(ex, "Unexpected error while initiating registration.");
            return Results.Json(
                new { error = "Registration service encountered an unexpected error. Check database/Redis connectivity." },
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static async Task<IResult> CompleteRegistrationAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        VerifyRegistrationPayload payload,
        CompleteRegistration useCase,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ISessionStore sessions,
        IOptions<LifeOsOptions> options,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The verification session expired. Reload the page to try again." });

        var result = await useCase.ExecuteAsync(new CompleteRegistrationRequest(payload.Email, payload.Otp), cancellationToken);
        if (result.IsFailure)
            return Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });

        var user = await userManager.FindByEmailAsync(result.Value!.Email);
        if (user is not null)
        {
            await signInManager.SignInAsync(user, isPersistent: false);
            await RecordBrowserSessionAsync(context, user.Id, sessions, options.Value, cancellationToken);
        }

        return Results.Ok(new { returnUrl = ResolveReturnUrl(payload.ReturnUrl, options.Value.PortalUrl) });
    }

    private static async Task<IResult> ForgotPasswordAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        ForgotPasswordRequest payload,
        ForgotPassword useCase,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The form expired. Reload the page to try again." });

        try
        {
            var result = await useCase.ExecuteAsync(payload, cancellationToken);
            return result.IsSuccess
                ? Results.Ok(new { message = result.Value })
                : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
        }
        catch (HttpRequestException)
        {
            return Results.Json(
                new { error = "Could not send verification email right now. Check email provider configuration." },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> VerifyResetOtpAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        VerifyOtpRequest payload,
        VerifyResetOtp useCase,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The form expired. Reload the page to try again." });

        var result = await useCase.ExecuteAsync(payload, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { verified = true })
            : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
    }

    private static async Task<IResult> ResetPasswordAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        ResetPasswordRequest payload,
        ResetPassword useCase,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The form expired. Reload the page to try again." });

        var result = await useCase.ExecuteAsync(payload, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { message = "Password reset successfully. You can now sign in." })
            : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
    }

    internal static string ResolveReturnUrl(string? returnUrl, string? portalUrl = null)
    {
        if (!string.IsNullOrEmpty(returnUrl) &&
            !returnUrl.AsSpan().ContainsAny('\r', '\n') &&
            returnUrl.StartsWith(AuthorizationPath + "?", StringComparison.Ordinal))
        {
            return returnUrl;
        }

        var trimmedPortal = portalUrl?.TrimEnd('/');
        return string.IsNullOrEmpty(trimmedPortal) ? "/apps" : $"{trimmedPortal}/apps";
    }

    private static async Task<IResult> AuthorizeAsync(
        HttpContext context, ISessionStore store, IAppCatalog catalog, IOptions<LifeOsOptions> options, CancellationToken ct)
    {
        var login = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var subject = login.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!login.Succeeded || string.IsNullOrEmpty(subject))
            return Results.Challenge(new AuthenticationProperties { RedirectUri = context.Request.Path + context.Request.QueryString },
                [IdentityConstants.ApplicationScheme]);

        var (activeUserId, locked) = await GetUnlockedUserAsync(context, store, ct);
        if (locked)
        {
            var returnUrl = Uri.EscapeDataString(context.Request.Path + context.Request.QueryString);
            return Results.Redirect($"/apps?locked=1&returnUrl={returnUrl}");
        }
        if (activeUserId is null)
        {
            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            context.Response.Cookies.Delete(SessionCookieName);
            return Results.Challenge(new AuthenticationProperties { RedirectUri = context.Request.Path + context.Request.QueryString },
                [IdentityConstants.ApplicationScheme]);
        }

        var request = context.GetOpenIddictServerRequest();
        if (request is null)
            return Results.BadRequest(new { error = "The OpenID Connect authorization request could not be retrieved." });

        if (!LifeOS.Identity.Presentation.SessionSecurityPolicy.IsClientEnabledForAuthorize(catalog, request.ClientId))
            return Results.Forbid(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);

        var grantedScopes = request.GetScopes().Intersect(options.Value.AllowedScopes, StringComparer.Ordinal).ToList();
        var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        identity.AddClaim(new Claim(Claims.Subject, subject).SetDestinations(Destinations.AccessToken, Destinations.IdentityToken));
        if (grantedScopes.Contains(Scopes.Profile, StringComparer.Ordinal))
        {
            if (login.Principal?.Identity?.Name is { } name)
                identity.AddClaim(new Claim(Claims.PreferredUsername, name).SetDestinations(Destinations.IdentityToken));
            if (login.Principal?.FindFirstValue(ClaimTypes.Name) is { } fullName)
                identity.AddClaim(new Claim(Claims.Name, fullName).SetDestinations(Destinations.IdentityToken));
        }
        if (grantedScopes.Contains(Scopes.Email, StringComparer.Ordinal) && login.Principal?.FindFirstValue(ClaimTypes.Email) is { } email)
            identity.AddClaim(new Claim(Claims.Email, email).SetDestinations(Destinations.IdentityToken));

        identity.SetScopes(grantedScopes);
        if (!string.IsNullOrWhiteSpace(request.ClientId))
            identity.SetResources(request.ClientId);
        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static async Task<string?> GetAuthenticatedUserIdAsync(HttpContext context)
    {
        var login = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var userId = login.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        return login.Succeeded && !string.IsNullOrEmpty(userId) ? userId : null;
    }

    private static async Task<(string? UserId, bool IsLocked)> GetUnlockedUserAsync(
        HttpContext context, ISessionStore sessions, CancellationToken cancellationToken)
    {
        var userId = await GetAuthenticatedUserIdAsync(context);
        var sid = context.Request.Cookies[SessionCookieName];
        var result = await LifeOS.Identity.Presentation.SessionSecurityPolicy.ResolveActiveSessionAsync(userId, sid, sessions, cancellationToken);
        if (result.UserId is not null && !string.IsNullOrEmpty(sid))
            await sessions.TouchSessionAsync(sid, cancellationToken);
        return result;
    }

    private static bool SecretMatches(string expected, string? provided)
    {
        if (string.IsNullOrEmpty(provided)) return false;
        var a = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var b = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(a, b);
    }

    private sealed record VerifyRegistrationPayload(string? Email, string? Otp, string? ReturnUrl);
    private sealed record UpsertAppConfigPayload(string Key, string? Value);
    private sealed record TwoFactorLoginPayload(string? Code, bool IsRecoveryCode, string? ReturnUrl);
    private sealed record TwoFactorCodePayload(string? Code);
    private sealed record PasscodePayload(string? Passcode);
    private sealed record CreateFeedbackPayload(string? AppId, string? Title, string? Description, string? Category);
    private sealed record IngestFeedbackPayload(string? AppId, string? Title, string? Description, string? Category, string? AuthorName);
    private sealed record CreateCommentPayload(string? Body);
    private sealed record FeedbackStatusPayload(string? Status, string? TargetRelease = null);
    private sealed record CreateBlogCommentPayload(string? Slug, string? Body);
    private sealed record BootstrapAdminPayload(string? SecretKey);
    private sealed record PromoteAdminPayload(string? Identifier);
    private sealed record UpdateProfilePayload(string? Name, string? DateOfBirth);
    private sealed record ChangePasswordPayload(string? CurrentPassword, string? NewPassword);
    private sealed record DeleteAccountPayload(string? Password);
}
