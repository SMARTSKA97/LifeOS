using System.Net;
using LifeOS.Identity.Application;
using LifeOS.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StackExchange.Redis;

namespace LifeOS.Identity.Infrastructure;

public static class IdentityServices
{
    public static void AddLocalIdentityStore(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Identity");
        var database = new NpgsqlConnectionStringBuilder(connectionString);
        if (!IPAddress.TryParse(database.Host, out var address) || !IPAddress.IsLoopback(address) ||
            database.Database != "lifeos_identity")
            throw new InvalidOperationException("ConnectionStrings__Identity must reference the local lifeos_identity database.");

        services.AddDbContext<IdentityDatabase>(options =>
        {
            options.UseNpgsql(database.ConnectionString);
            options.UseOpenIddict();
        });
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-";
            options.User.RequireUniqueEmail = false;
            options.Password.RequiredLength = AccountRules.MinPasswordLength;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredUniqueChars = 1;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        }).AddEntityFrameworkStores<IdentityDatabase>().AddDefaultTokenProviders();

        services.AddOpenIddict().AddCore(options => options.UseEntityFrameworkCore().UseDbContext<IdentityDatabase>());

        var redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));
            services.AddSingleton<IOtpStore, RedisOtpStore>();
        }
        else
        {
            services.AddMemoryCache();
            services.AddSingleton<IOtpStore, MemoryOtpStore>();
        }

        services.AddHttpClient("Brevo", client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddSingleton<IOtpHasher>(_ => new HmacOtpHasher(configuration["LifeOS:OtpSecret"]));
        services.AddScoped<IEmailSender, BrevoEmailSender>();
        services.AddScoped<IUserAccountStore, AspNetUserAccountStore>();
        services.AddScoped<PasswordSignIn>();
        services.AddScoped<InitiateRegistration>();
        services.AddScoped<CompleteRegistration>();
        services.AddScoped<ForgotPassword>();
        services.AddScoped<VerifyResetOtp>();
        services.AddScoped<ResetPassword>();
        services.AddScoped<AccountAvailability>();
        services.AddScoped<LocalIdentitySetup>();
    }
}

internal sealed class AspNetUserAccountStore(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn) : IUserAccountStore
{
    public async Task<bool> TrySignInAsync(string identifier, string password, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await users.FindByNameAsync(identifier)
            ?? (identifier.Contains('@', StringComparison.Ordinal) ? await users.FindByEmailAsync(identifier) : null);
        if (user is null || string.IsNullOrEmpty(user.UserName))
            return false;

        return (await signIn.PasswordSignInAsync(user.UserName, password, isPersistent: false, lockoutOnFailure: true)).Succeeded;
    }

    public async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await users.FindByEmailAsync(email) is not null;
    }

    public async Task<bool> UserNameExistsAsync(string username, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await users.FindByNameAsync(username) is not null;
    }

    public async Task<string?> ValidatePasswordAsync(string username, string email, string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var probe = new ApplicationUser { UserName = username, Email = email };
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, probe, password);
            if (!result.Succeeded)
                return string.Join(" ", result.Errors.Select(e => e.Description));
        }
        return null;
    }

    public string HashPassword(string username, string email, string password) =>
        users.PasswordHasher.HashPassword(new ApplicationUser { UserName = username, Email = email }, password);

    public async Task<Result> CreateVerifiedUserAsync(PendingRegistration registration, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var user = new ApplicationUser
            {
                Id = $"lifeos-user-{Guid.NewGuid():N}",
                Name = registration.Name,
                DateOfBirth = registration.DateOfBirth,
                Email = registration.Email,
                UserName = registration.UserName,
                EmailConfirmed = true,
                PasswordHash = registration.PasswordHash
            };
            var result = await users.CreateAsync(user);
            if (!result.Succeeded)
                return Result.Failure("Auth.RegistrationFailed", "Could not create this account. Try a different username or email.");

            await signIn.SignInAsync(user, isPersistent: false);
            return Result.Success();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Result.Failure("Auth.RegistrationConflict", "Could not create this account. Try a different username or email.");
        }
    }

    public async Task<Result> ResetPasswordByEmailAsync(string email, string newPassword, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await users.FindByEmailAsync(email);
        if (user is null)
            return Result.Failure("Auth.InvalidToken", "Unable to reset password for this account.");

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
            return Result.Failure("Auth.ResetFailed", string.Join(" ", result.Errors.Select(e => e.Description)));

        await users.UpdateSecurityStampAsync(user);
        return Result.Success();
    }
}
