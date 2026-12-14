using NotesApp.Application.Admin;
using NotesApp.Application.Categories;
using NotesApp.Application.Common;
using NotesApp.Application.Notes;
using NotesApp.Application.Tags;
using NotesApp.Domain.Entities;

namespace NotesApp.Application.Abstractions;

/// <summary>
/// Persistence contracts implemented by NotesApp.Infrastructure.
/// Application services depend only on these interfaces — the UI and the
/// database are both replaceable.
/// </summary>
public interface INoteRepository
{
    Task<PagedResult<NoteSummaryDto>> SearchAsync(string userId, NoteQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<NoteSummaryDto>> GetRecentAsync(string userId, int count, CancellationToken ct = default);
    Task<int> CountAsync(string userId, CancellationToken ct = default);
    Task<Note?> GetAsync(string userId, int id, CancellationToken ct = default);
    Task<Note?> GetWithTagsAsync(string userId, int id, CancellationToken ct = default);
    Task AddAsync(Note note, CancellationToken ct = default);
    Task<bool> CategoryBelongsToUserAsync(int categoryId, string userId, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Soft-deleted notes for this user, newest deletion first. Bypasses the global query filter.</summary>
    Task<IReadOnlyList<Note>> GetTrashAsync(string userId, CancellationToken ct = default);

    /// <summary>A single soft-deleted note owned by this user, or null. Bypasses the global query filter.</summary>
    Task<Note?> GetDeletedAsync(string userId, int id, CancellationToken ct = default);

    /// <summary>Marks a tracked note for permanent removal. Call SaveChangesAsync to commit.</summary>
    void Remove(Note note);

    /// <summary>Permanently deletes notes soft-deleted before the cutoff (all users). Returns rows removed.</summary>
    Task<int> PurgeDeletedBeforeAsync(DateTime cutoffUtc, CancellationToken ct = default);
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<CategoryDto>> ListWithCountsAsync(string userId, CancellationToken ct = default);
    Task<Category?> GetAsync(string userId, int id, CancellationToken ct = default);
    Task<Category?> FindByNameAsync(string userId, string name, CancellationToken ct = default);
    Task AddAsync(Category category, CancellationToken ct = default);
    Task DeleteAsync(Category category, CancellationToken ct = default);
    Task<int> CountAsync(string userId, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface ITagRepository
{
    Task<IReadOnlyList<TagDto>> ListWithCountsAsync(string userId, CancellationToken ct = default);
    Task<Tag?> FindByNameAsync(string userId, string name, CancellationToken ct = default);
    /// <summary>Ownership is part of the query: another user's tag id returns null.</summary>
    Task<Tag?> GetAsync(string userId, int id, CancellationToken ct = default);
    Task AddAsync(Tag tag, CancellationToken ct = default);
    /// <summary>Removes the tag and (via cascade) its note links, then saves.</summary>
    Task DeleteAsync(Tag tag, CancellationToken ct = default);
    Task<int> CountForUserAsync(string userId, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IAdminRepository
{
    Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(CancellationToken ct = default);
    Task<ApplicationUser?> FindUserAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetRolesAsync(ApplicationUser user, CancellationToken ct = default);
    Task<int> CountAdminsAsync(CancellationToken ct = default);
    Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default);
}
