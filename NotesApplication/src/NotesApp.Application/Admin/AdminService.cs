using NotesApp.Application.Abstractions;
using NotesApp.Application.Common;

namespace NotesApp.Application.Admin;

/// <summary>
/// User-management business rules. Identity-specific operations
/// (creating users, roles) are injected as narrow ports so this service
/// stays testable and UI/infra independent.
/// </summary>
public class AdminService : IAdminService
{
    public static readonly string[] AssignableRoles = { "Administrator", "User" };

    private readonly IAdminRepository _admin;
    private readonly IIdentityUserAdminPort _identity;
    private readonly IAuditService _audit;

    public AdminService(IAdminRepository admin, IIdentityUserAdminPort identity, IAuditService? audit = null)
    {
        _admin = admin;
        _identity = identity;
        _audit = audit ?? NullAuditService.Instance;
    }

    public Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
        => _admin.GetDashboardAsync(ct);

    public Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(CancellationToken ct = default)
        => _admin.GetUsersAsync(ct);

    public async Task<ServiceResult> CreateUserAsync(CreateUserInput input, CancellationToken ct = default)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(input.UserName)) errors.Add("Username is required.");
        if (string.IsNullOrWhiteSpace(input.Email)) errors.Add("Email is required.");
        if (!AssignableRoles.Contains(input.Role)) errors.Add("Invalid role.");
        if (errors.Count > 0) return ServiceResult.Fail(errors.ToArray());

        var (succeeded, identityErrors) = await _identity.CreateUserAsync(input, ct);
        await _audit.LogAsync(AuditActions.UserCreated, null, "User", null, succeeded,
            succeeded ? $"role={input.Role}" : null, ct);
        return succeeded ? ServiceResult.Ok() : ServiceResult.Fail(identityErrors);
    }

    public async Task<ServiceResult> SetActiveAsync(string actorId, string targetUserId, bool active, CancellationToken ct = default)
    {
        if (actorId == targetUserId)
            return ServiceResult.Fail("You cannot deactivate your own account.");

        var user = await _admin.FindUserAsync(targetUserId, ct);
        if (user is null) return ServiceResult.Fail("User not found.");

        var (succeeded, errors) = await _identity.SetActiveAsync(targetUserId, active, ct);
        await _audit.LogAsync(active ? AuditActions.UserActivated : AuditActions.UserDeactivated,
            actorId, "User", targetUserId, succeeded, ct: ct);
        return succeeded ? ServiceResult.Ok() : ServiceResult.Fail(errors);
    }

    public async Task<ServiceResult> ChangeRoleAsync(string actorId, string targetUserId, string role, CancellationToken ct = default)
    {
        if (actorId == targetUserId)
            return ServiceResult.Fail("You cannot change your own role.");
        if (!AssignableRoles.Contains(role))
            return ServiceResult.Fail("Invalid role.");

        var user = await _admin.FindUserAsync(targetUserId, ct);
        if (user is null) return ServiceResult.Fail("User not found.");

        if (role != "Administrator")
        {
            var currentRoles = await _admin.GetRolesAsync(user, ct);
            if (currentRoles.Contains("Administrator") && await _admin.CountAdminsAsync(ct) <= 1)
                return ServiceResult.Fail("At least one Administrator must remain.");
        }

        var (succeeded, errors) = await _identity.SetRoleAsync(targetUserId, role, ct);
        await _audit.LogAsync(AuditActions.RoleChanged, actorId, "User", targetUserId, succeeded,
            $"role={role}", ct);
        return succeeded ? ServiceResult.Ok() : ServiceResult.Fail(errors);
    }
}

/// <summary>Port implemented in Infrastructure over ASP.NET Core Identity.</summary>
public interface IIdentityUserAdminPort
{
    Task<(bool Succeeded, string[] Errors)> CreateUserAsync(CreateUserInput input, CancellationToken ct = default);
    Task<(bool Succeeded, string[] Errors)> SetActiveAsync(string userId, bool active, CancellationToken ct = default);
    Task<(bool Succeeded, string[] Errors)> SetRoleAsync(string userId, string role, CancellationToken ct = default);
}
