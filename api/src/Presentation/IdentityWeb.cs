using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using LifeOS.Identity.Infrastructure;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LifeOS.Identity.Presentation;

internal static class IdentityWeb
{
    private const string AuthorizationPath = "/connect/authorize";
    private static readonly string[] AllowedScopes = [Scopes.OpenId, Scopes.Profile];

    public static void AddIdentityWeb(this IServiceCollection services, LocalIdentitySettings settings)
    {
        services.AddProblemDetails();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = settings.Combined ? "LifeOS.Identity.Stack" : "LifeOS.Identity";
            options.LoginPath = "/login";
            options.ReturnUrlParameter = "returnUrl";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(4);
            options.SlidingExpiration = false;
        });
        services.AddAntiforgery(options => options.HeaderName = "X-XSRF-TOKEN");
        services.AddAuthorization();
        services.AddRateLimiter(options =>
        {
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
            options.AddPolicy("login", context => PartitionByIp(context, 20, TimeSpan.FromMinutes(1)));
            options.AddPolicy("registration", context => PartitionByIp(context, 5, TimeSpan.FromMinutes(1)));
            options.AddPolicy("otp", context => PartitionByIp(context, 10, TimeSpan.FromMinutes(1)));
            options.AddPolicy("availability", context => PartitionByIp(context, 60, TimeSpan.FromMinutes(1)));
        });
        services.AddOpenIddict().AddServer(options =>
        {
            options.SetIssuer(settings.Issuer)
                .SetAuthorizationEndpointUris(AuthorizationPath)
                .SetTokenEndpointUris("connect/token")
                .AllowAuthorizationCodeFlow()
                .RequireProofKeyForCodeExchange()
                .SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(2))
                .AddEphemeralEncryptionKey()
                .AddEphemeralSigningKey();
            options.Configure(server => server.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));
            options.UseAspNetCore()
                .DisableTransportSecurityRequirement()
                .EnableAuthorizationEndpointPassthrough();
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

    public static void UseLocalIdentityHeaders(this WebApplication app, LocalIdentitySettings settings)
    {
        app.Use(async (context, next) =>
        {
            if (context.Request.Host != new HostString(LocalIdentitySettings.IssuerAddress.ToString(), settings.IssuerPort))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.ContentSecurityPolicy =
                "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; connect-src 'self'; form-action 'self'; base-uri 'self'; frame-ancestors 'none'";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
            await next();
        });
    }

    public static void MapIdentityEndpoints(this WebApplication app, LocalIdentitySettings settings)
    {
        IResult ShowAccountPage()
        {
            var page = Path.Combine(settings.Assets, "index.html");
            return File.Exists(page)
                ? Results.File(page, "text/html; charset=utf-8")
                : Results.Text("Build the LifeOS UI with npm run build in LifeOS/ui, then restart the identity host.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/login", ShowAccountPage);
        app.MapGet("/register", ShowAccountPage);
        app.MapGet("/forgot-password", ShowAccountPage);
        app.MapGet("/reset-password", ShowAccountPage);

        app.MapGet("/login/form", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { field = tokens.FormFieldName, token = tokens.RequestToken });
        });

        app.MapPost("/login", SignInAsync).RequireRateLimiting("login");

        var authApi = app.MapGroup("/api/auth");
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

        app.MapMethods(AuthorizationPath, [HttpMethods.Get, HttpMethods.Post], (Delegate)AuthorizeAsync);
    }

    private static async Task<IResult> SignInAsync(HttpContext context, IAntiforgery antiforgery,
        PasswordSignIn signIn, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The sign-in form expired. Open LifeOS again." });

        var form = await context.Request.ReadFormAsync(cancellationToken);
        return await signIn.ExecuteAsync(form["username"].ToString(), form["password"].ToString(), cancellationToken)
            ? Results.Ok(new { returnUrl = ResolveReturnUrl(form["returnUrl"]) })
            : Results.Unauthorized();
    }

    private static async Task<IResult> InitiateRegistrationAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        InitiateRegistrationRequest payload,
        InitiateRegistration useCase,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The registration session expired. Reload the page to try again." });

        var result = await useCase.ExecuteAsync(payload, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { message = result.Value })
            : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
    }

    private static async Task<IResult> CompleteRegistrationAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        VerifyRegistrationPayload payload,
        CompleteRegistration useCase,
        CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
            return Results.BadRequest(new { error = "The verification session expired. Reload the page to try again." });

        var result = await useCase.ExecuteAsync(new CompleteRegistrationRequest(payload.Email, payload.Otp), cancellationToken);
        if (result.IsFailure)
            return Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });

        return Results.Ok(new { returnUrl = ResolveReturnUrl(payload.ReturnUrl) });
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

        var result = await useCase.ExecuteAsync(payload, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { message = result.Value })
            : Results.BadRequest(new { code = result.Error!.Code, error = result.Error.Message });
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

    internal static string ResolveReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) &&
        !returnUrl.AsSpan().ContainsAny('\r', '\n') &&
        returnUrl.StartsWith(AuthorizationPath + "?", StringComparison.Ordinal)
            ? returnUrl
            : LocalIdentitySettings.Portal + "/apps";

    private static async Task<IResult> AuthorizeAsync(HttpContext context)
    {
        var login = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var subject = login.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!login.Succeeded || string.IsNullOrEmpty(subject))
            return Results.Challenge(new AuthenticationProperties { RedirectUri = context.Request.Path + context.Request.QueryString },
                [IdentityConstants.ApplicationScheme]);

        var request = context.GetOpenIddictServerRequest();
        if (request is null)
            return Results.BadRequest(new { error = "The OpenID Connect authorization request could not be retrieved." });

        var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        identity.AddClaim(new Claim(Claims.Subject, subject).SetDestinations(Destinations.AccessToken, Destinations.IdentityToken));
        if (login.Principal?.Identity?.Name is { } name)
            identity.AddClaim(new Claim(Claims.PreferredUsername, name).SetDestinations(Destinations.IdentityToken));
        identity.SetScopes(request.GetScopes().Intersect(AllowedScopes, StringComparer.Ordinal));
        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private sealed record VerifyRegistrationPayload(string? Email, string? Otp, string? ReturnUrl);
}
