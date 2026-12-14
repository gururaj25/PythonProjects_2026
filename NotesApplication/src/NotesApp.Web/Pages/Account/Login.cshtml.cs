using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using NotesApp.Application.Abstractions;
using NotesApp.Domain.Entities;

namespace NotesApp.Web.Pages.Account;

[EnableRateLimiting("auth")]
public class LoginModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ILogger<LoginModel> _logger;
    private readonly IAuditService _audit;

    public LoginModel(UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager, ILogger<LoginModel> logger, IAuditService audit)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _logger = logger;
        _audit = audit;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; private set; }

    public class InputModel
    {
        [Required]
        [Display(Name = "Username or email")]
        public string UserName { get; set; } = string.Empty;

        [Required, DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Remember me")]
        public bool RememberMe { get; set; }
    }

    public void OnGet(string? returnUrl = null) => ReturnUrl = returnUrl;

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null, CancellationToken ct = default)
    {
        ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return Page();

        // Allow login by username OR email.
        var userName = Input.UserName.Trim();
        var user = await _userManager.FindByEmailAsync(userName) ?? await _userManager.FindByNameAsync(userName);
        if (user is not null) userName = user.UserName!;

        var result = await _signInManager.PasswordSignInAsync(
            userName, Input.Password, Input.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (user is not null && !user.IsActive)
            {
                await _signInManager.SignOutAsync();
                ModelState.AddModelError(string.Empty, "This account has been deactivated. Contact an administrator.");
                _logger.LogWarning("Deactivated user attempted login: {UserId}", user.Id);
                return Page();
            }

            await _audit.LogAsync(AuditActions.LoginSucceeded, user?.Id, "User", user?.Id, ct: ct);
            if (user is not null)
            {
                user.LastLoginDate = DateTime.UtcNow;
                await _userManager.UpdateAsync(user);
            }
            _logger.LogInformation("User logged in: {UserName}", Input.UserName);
            return LocalRedirect(string.IsNullOrWhiteSpace(returnUrl) ? "/Dashboard" : returnUrl!);
        }

        if (result.IsLockedOut)
        {
            _logger.LogWarning("Locked-out login attempt: {UserName}", Input.UserName);
            await _audit.LogAsync(AuditActions.LoginLockedOut, user?.Id, "User", user?.Id, false, ct: ct);
            ModelState.AddModelError(string.Empty, "Too many failed attempts. Try again in a few minutes.");
        }
        else if (result.RequiresTwoFactor)
        {
            ModelState.AddModelError(string.Empty, "This account requires two-factor authentication.");
        }
        else
        {
            // Unknown users are recorded with a null UserId; the attempted name is deliberately not stored.
            await _audit.LogAsync(AuditActions.LoginFailed, user?.Id, "User", user?.Id, false, ct: ct);
            ModelState.AddModelError(string.Empty, "Invalid login attempt.");
        }
        return Page();
    }
}
