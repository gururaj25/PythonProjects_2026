using Microsoft.AspNetCore.Identity;

namespace NotesApp.Domain.Entities;

/// <summary>
/// Application user. ASP.NET Core Identity owns password hashing,
/// lockout, and security stamp handling — we never hash passwords ourselves.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public const int DisplayNameMaxLength = 100;

    public string DisplayName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime? LastLoginDate { get; set; }
}
