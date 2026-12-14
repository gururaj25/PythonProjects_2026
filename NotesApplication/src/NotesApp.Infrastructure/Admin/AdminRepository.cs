using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Admin;
using NotesApp.Domain.Entities;
using NotesApp.Infrastructure.Persistence;

namespace NotesApp.Infrastructure.Admin;

public class AdminRepository : IAdminRepository
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminRepository(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(CancellationToken ct = default)
    {
        var users = await _context.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync(ct);
        var result = new List<AdminUserDto>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            var noteCount = await _context.Notes.CountAsync(n => n.UserId == u.Id && !n.IsDeleted, ct);
            result.Add(new AdminUserDto(u.Id, u.UserName ?? "—", u.Email, u.DisplayName,
                u.IsActive, roles.OrderBy(r => r).ToList(), noteCount, u.CreatedDate, u.LastLoginDate));
        }
        return result;
    }

    public Task<ApplicationUser?> FindUserAsync(string userId, CancellationToken ct = default)
        => _context.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);

    public async Task<IReadOnlyList<string>> GetRolesAsync(ApplicationUser user, CancellationToken ct = default)
        => (await _userManager.GetRolesAsync(user)).ToList();

    public Task<int> CountAdminsAsync(CancellationToken ct = default)
        => _context.UserRoles
            .Join(_context.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
            .CountAsync(r => r == "Administrator", ct);

    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var totalUsers = await _context.Users.CountAsync(ct);
        var activeUsers = await _context.Users.CountAsync(u => u.IsActive, ct);
        var totalNotes = await _context.Notes.CountAsync(n => !n.IsDeleted, ct);
        var totalCategories = await _context.Categories.CountAsync(ct);
        var totalTags = await _context.Tags.CountAsync(ct);
        var roles = await _context.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync(ct);

        return new AdminDashboardDto(totalUsers, activeUsers, totalUsers - activeUsers,
            totalNotes, totalCategories, totalTags, roles);
    }
}
