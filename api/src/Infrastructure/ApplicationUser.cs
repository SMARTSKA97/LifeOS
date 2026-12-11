using Microsoft.AspNetCore.Identity;

namespace LifeOS.Identity.Infrastructure;

/// <summary>
/// ASP.NET Core Identity user extended with LifeOS profile attributes.
/// </summary>
public sealed class ApplicationUser : IdentityUser
{
    public string? Name { get; set; }
    public DateTime? DateOfBirth { get; set; }
}
