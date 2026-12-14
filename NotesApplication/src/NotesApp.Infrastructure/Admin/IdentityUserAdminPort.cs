using Microsoft.AspNetCore.Identity;
using NotesApp.Application.Admin;
using NotesApp.Domain.Entities;

namespace NotesApp.Infrastructure.Admin;

/// <summary>
/// Implements the Application-layer admin port over ASP.NET Core Identity.
/// Keeps all Identity plumbing in Infrastructure.
/// </summary>
public class IdentityUserAdminPort : IIdentityUserAdminPort
{
    private readonly UserManager<ApplicationUser> _userManager;

    public IdentityUserAdminPort(UserManager<ApplicationUser> userManager)
        => _userManager = userManager;

    public async Task<(bool Succeeded, string[] Errors)> CreateUserAsync(CreateUserInput input, CancellationToken ct = default)
    {
        var user = new ApplicationUser
        {
            UserName = input.UserName.Trim(),
            Email = input.Email.Trim(),
            DisplayName = string.IsNullOrWhiteSpace(input.DisplayName) ? input.UserName.Trim() : input.DisplayName.Trim(),
            EmailConfirmed = true // admin-created accounts; email verification is future work
        };

        var result = await _userManager.CreateAsync(user, input.Password);
        if (!result.Succeeded) return (false, result.Errors.Select(e => e.Description).ToArray());

        await _userManager.AddToRoleAsync(user, input.Role);
        return (true, Array.Empty<string>());
    }

    public async Task<(bool Succeeded, string[] Errors)> SetActiveAsync(string userId, bool active, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return (false, new[] { "User not found." });

        user.IsActive = active;
        if (!active)
            await _userManager.UpdateSecurityStampAsync(user); // invalidate existing sessions

        var result = await _userManager.UpdateAsync(user);
        return (result.Succeeded, result.Succeeded ? Array.Empty<string>() : result.Errors.Select(e => e.Description).ToArray());
    }

    public async Task<(bool Succeeded, string[] Errors)> SetRoleAsync(string userId, string role, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return (false, new[] { "User not found." });

        var current = await _userManager.GetRolesAsync(user);
        var result = await _userManager.RemoveFromRolesAsync(user, current);
        if (!result.Succeeded) return (false, result.Errors.Select(e => e.Description).ToArray());

        result = await _userManager.AddToRoleAsync(user, role);
        return (result.Succeeded, result.Succeeded ? Array.Empty<string>() : result.Errors.Select(e => e.Description).ToArray());
    }
}
