using NotesApp.Application.Common;

namespace NotesApp.Application.Admin;

public record AdminDashboardDto(
    int TotalUsers, int ActiveUsers, int InactiveUsers,
    int TotalNotes, int TotalCategories, int TotalTags,
    IReadOnlyList<string> Roles);

public record AdminUserDto(
    string Id, string UserName, string? Email, string DisplayName,
    bool IsActive, IReadOnlyList<string> Roles, int NoteCount,
    DateTime CreatedDate, DateTime? LastLoginDate);

public record CreateUserInput
{
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
}

public interface IAdminService
{
    Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(CancellationToken ct = default);
    Task<ServiceResult> CreateUserAsync(CreateUserInput input, CancellationToken ct = default);
    Task<ServiceResult> SetActiveAsync(string actorId, string targetUserId, bool active, CancellationToken ct = default);
    Task<ServiceResult> ChangeRoleAsync(string actorId, string targetUserId, string role, CancellationToken ct = default);
}
