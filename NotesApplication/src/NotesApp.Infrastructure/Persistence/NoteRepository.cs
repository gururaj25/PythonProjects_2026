using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Common;
using NotesApp.Application.Notes;
using NotesApp.Domain.Entities;

namespace NotesApp.Infrastructure.Persistence;

public class NoteRepository : INoteRepository
{
    private readonly ApplicationDbContext _context;

    public NoteRepository(ApplicationDbContext context) => _context = context;

    private const int SnippetLength = 160;

    /// <summary>Single projection shared by list, search and dashboard queries (one place to keep DTO and SQL in sync).</summary>
    private static readonly Expression<Func<Note, NoteSummaryDto>> ToSummary = n => new NoteSummaryDto(
        n.Id, n.Title,
        n.Category != null ? n.Category.Name : null,
        n.NoteTags.OrderBy(nt => nt.Tag.Name).Select(nt => nt.Tag.Name).ToList(),
        n.Content.Length > SnippetLength ? n.Content.Substring(0, SnippetLength) + "…" : n.Content,
        n.CreatedDate, n.UpdatedDate, n.IsPinned, n.IsArchived,
        n.NoteTags.OrderBy(nt => nt.Tag.Name).Select(nt => nt.TagId).ToList());

    public async Task<PagedResult<NoteSummaryDto>> SearchAsync(string userId, NoteQuery query, CancellationToken ct = default)
    {
        var q = _context.Notes.AsNoTracking().Where(n => n.UserId == userId);

        if (!query.IncludeArchived)
            q = q.Where(n => !n.IsArchived);

        if (query.CategoryId.HasValue)
            q = q.Where(n => n.CategoryId == query.CategoryId);

        if (query.TagId.HasValue)
            q = q.Where(n => n.NoteTags.Any(nt => nt.TagId == query.TagId));

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = EscapeLike(query.Search.Trim());
            q = q.Where(n =>
                EF.Functions.Like(n.Title, term) ||
                EF.Functions.Like(n.Content, term) ||
                (n.Category != null && EF.Functions.Like(n.Category.Name, term)) ||
                n.NoteTags.Any(nt => EF.Functions.Like(nt.Tag.Name, term)));
        }

        // Pinned notes always come first; the chosen sort orders within each group.
        var pinnedFirst = q.OrderByDescending(n => n.IsPinned);
        q = query.Sort switch
        {
            "created" => pinnedFirst.ThenByDescending(n => n.CreatedDate),
            "oldest" => pinnedFirst.ThenBy(n => n.UpdatedDate),
            "title" => pinnedFirst.ThenBy(n => n.Title),
            _ => pinnedFirst.ThenByDescending(n => n.UpdatedDate),
        };

        var total = await q.CountAsync(ct);
        var items = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(ToSummary)
            .ToListAsync(ct);

        return new PagedResult<NoteSummaryDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<IReadOnlyList<NoteSummaryDto>> GetRecentAsync(string userId, int count, CancellationToken ct = default)
        => await _context.Notes.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.UpdatedDate)
            .Take(count)
            .Select(ToSummary)
            .ToListAsync(ct);

    public Task<int> CountAsync(string userId, CancellationToken ct = default)
        => _context.Notes.CountAsync(n => n.UserId == userId, ct);

    /// <summary>Ownership is part of the query itself — this is the IDOR defense.</summary>
    public Task<Note?> GetAsync(string userId, int id, CancellationToken ct = default)
        => _context.Notes.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, ct);

    public Task<Note?> GetWithTagsAsync(string userId, int id, CancellationToken ct = default)
        => _context.Notes
            .Include(n => n.Category)
            .Include(n => n.NoteTags).ThenInclude(nt => nt.Tag)
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, ct);

    public async Task AddAsync(Note note, CancellationToken ct = default)
        => await _context.Notes.AddAsync(note, ct);

    public Task<bool> CategoryBelongsToUserAsync(int categoryId, string userId, CancellationToken ct = default)
        => _context.Categories.AnyAsync(c => c.Id == categoryId && c.UserId == userId, ct);

    public Task SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);

    /// <summary>IgnoreQueryFilters is required here — the default filter hides IsDeleted notes everywhere else.</summary>
    public async Task<IReadOnlyList<Note>> GetTrashAsync(string userId, CancellationToken ct = default)
        => await _context.Notes.IgnoreQueryFilters().AsNoTracking()
            .Include(n => n.Category)
            .Include(n => n.NoteTags).ThenInclude(nt => nt.Tag)
            .Where(n => n.UserId == userId && n.IsDeleted)
            .OrderByDescending(n => n.DeletedDate)
            .ToListAsync(ct);

    public Task<Note?> GetDeletedAsync(string userId, int id, CancellationToken ct = default)
        => _context.Notes.IgnoreQueryFilters()
            .Include(n => n.Category)
            .Include(n => n.NoteTags).ThenInclude(nt => nt.Tag)
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId && n.IsDeleted, ct);

    public void Remove(Note note) => _context.Notes.Remove(note);

    public Task<int> PurgeDeletedBeforeAsync(DateTime cutoffUtc, CancellationToken ct = default)
        => _context.Notes.IgnoreQueryFilters()
            .Where(n => n.IsDeleted && n.DeletedDate != null && n.DeletedDate < cutoffUtc)
            .ExecuteDeleteAsync(ct); // NoteTags removed by FK cascade

    private static string EscapeLike(string term) =>
        $"%{term.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]")}%";
}
