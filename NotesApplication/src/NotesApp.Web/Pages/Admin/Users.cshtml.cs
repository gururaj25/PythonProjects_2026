using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using NotesApp.Application.Admin;

namespace NotesApp.Web.Pages.Admin;

public class UsersModel : PageModel
{
    private readonly IAdminService _admin;

    public UsersModel(IAdminService admin) => _admin = admin;

    [BindProperty]
    public CreateUserInput Input { get; set; } = new();

    public IReadOnlyList<AdminUserDto> Users { get; private set; } = Array.Empty<AdminUserDto>();
    public SelectList RoleOptions { get; } = new SelectList(AdminService.AssignableRoles);

    public async Task OnGetAsync(CancellationToken ct)
        => Users = await _admin.GetUsersAsync(ct);

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            Users = await _admin.GetUsersAsync(ct);
            return Page();
        }

        var result = await _admin.CreateUserAsync(Input, ct);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
            Users = await _admin.GetUsersAsync(ct);
            return Page();
        }

        TempData["Success"] = $"User '{Input.UserName}' created.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleActiveAsync(string userId, CancellationToken ct)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var users = await _admin.GetUsersAsync(ct);
        var target = users.FirstOrDefault(u => u.Id == userId);

        var result = await _admin.SetActiveAsync(actorId, userId, !(target?.IsActive ?? true), ct);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? ((target?.IsActive ?? true) ? "User deactivated." : "User activated.")
                             : string.Join(" ", result.Errors);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostChangeRoleAsync(string userId, string role, CancellationToken ct)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _admin.ChangeRoleAsync(actorId, userId, role, ct);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? "Role updated." : string.Join(" ", result.Errors);
        return RedirectToPage();
    }
}
