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
    public void ResolveReturnUrl_RejectsUnsafeOrNonAuthorizePaths(string? returnUrl) =>
        Assert.Equal("http://localhost:5150/apps", IdentityWeb.ResolveReturnUrl(returnUrl));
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
