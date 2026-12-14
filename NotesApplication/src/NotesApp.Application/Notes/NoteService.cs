using NotesApp.Application.Abstractions;
using NotesApp.Application.Common;
using NotesApp.Domain.Entities;

namespace NotesApp.Application.Notes;

public class NoteService : INoteService
{
    public const int MaxTagsPerNote = 10;
    public const string ConflictMessage = "This note was changed elsewhere since you opened it. Reload the page to see the latest version, then re-apply your edits.";

    private readonly INoteRepository _notes;
    private readonly ITagRepository _tags;
    private readonly IAuditService _audit;

    public NoteService(INoteRepository notes, ITagRepository tags, IAuditService? audit = null)
    {
        _notes = notes;
        _tags = tags;
        _audit = audit ?? NullAuditService.Instance;
    }

    public async Task<ServiceResult<NoteDetailsDto>> CreateAsync(string userId, NoteInput input, CancellationToken ct = default)
    {
        var validation = await ValidateInputAsync(userId, input, ct);
        if (validation is not null) return ServiceResult<NoteDetailsDto>.Fail(validation);

        var note = new Note
        {
            UserId = userId,
            Title = input.Title.Trim(),
            Content = input.Content.Trim(),
            CategoryId = input.CategoryId,
            IsPinned = input.IsPinned,
            IsArchived = input.IsArchived,
        };

        note.NoteTags = await ResolveTagsAsync(userId, input.TagsInput, ct);
        await _notes.AddAsync(note, ct);
        await _notes.SaveChangesAsync(ct);
        await _audit.LogAsync(AuditActions.NoteCreated, userId, nameof(Note), note.Id.ToString(), ct: ct);
        return ServiceResult<NoteDetailsDto>.Ok(MapDetails(note));
    }

    public async Task<ServiceResult<NoteDetailsDto>> UpdateAsync(string userId, int id, NoteInput input, CancellationToken ct = default)
    {
        var note = await _notes.GetWithTagsAsync(userId, id, ct);
        if (note is null) return ServiceResult<NoteDetailsDto>.Fail("Note not found.");

        // Optimistic concurrency (provider-neutral): the editor sends the UpdatedDate it loaded.
        // Compared at microsecond precision because MySQL datetime(6) truncates .NET ticks.
        if (input.ExpectedUpdatedTicks.HasValue &&
            input.ExpectedUpdatedTicks.Value / 10 != note.UpdatedDate.Ticks / 10)
            return ServiceResult<NoteDetailsDto>.Fail(ConflictMessage);

        var validation = await ValidateInputAsync(userId, input, ct);
        if (validation is not null) return ServiceResult<NoteDetailsDto>.Fail(validation);

        note.Title = input.Title.Trim();
        note.Content = input.Content.Trim();
        note.CategoryId = input.CategoryId;
        note.IsPinned = input.IsPinned;
        note.IsArchived = input.IsArchived;
        note.UpdatedDate = DateTime.UtcNow;

        note.NoteTags.Clear();
        foreach (var tag in await ResolveTagsAsync(userId, input.TagsInput, ct))
            note.NoteTags.Add(tag);

        await _notes.SaveChangesAsync(ct);
        await _audit.LogAsync(AuditActions.NoteUpdated, userId, nameof(Note), id.ToString(), ct: ct);
        return ServiceResult<NoteDetailsDto>.Ok(MapDetails(note));
    }

    public async Task<ServiceResult> DeleteAsync(string userId, int id, CancellationToken ct = default)
    {
        var note = await _notes.GetAsync(userId, id, ct);
        if (note is null) return ServiceResult.Fail("Note not found.");

        note.IsDeleted = true;              // soft delete — restorable from the Trash page
        note.DeletedDate = DateTime.UtcNow;
        await _notes.SaveChangesAsync(ct);
        await _audit.LogAsync(AuditActions.NoteDeleted, userId, nameof(Note), id.ToString(), ct: ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<NoteDetailsDto>> GetDetailsAsync(string userId, int id, CancellationToken ct = default)
    {
        var note = await _notes.GetWithTagsAsync(userId, id, ct);
        return note is null
            ? ServiceResult<NoteDetailsDto>.Fail("Note not found.")
            : ServiceResult<NoteDetailsDto>.Ok(MapDetails(note));
    }

    public async Task<IReadOnlyList<NoteDetailsDto>> GetTrashAsync(string userId, CancellationToken ct = default)
        => (await _notes.GetTrashAsync(userId, ct)).Select(MapDetails).ToList();

    public async Task<ServiceResult> RestoreAsync(string userId, int id, CancellationToken ct = default)
    {
        var note = await _notes.GetDeletedAsync(userId, id, ct);
        if (note is null) return ServiceResult.Fail("Note not found in trash.");

        note.IsDeleted = false;
        note.DeletedDate = null;
        note.UpdatedDate = DateTime.UtcNow;
        await _notes.SaveChangesAsync(ct);
        await _audit.LogAsync(AuditActions.NoteRestored, userId, nameof(Note), id.ToString(), ct: ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> PermanentlyDeleteAsync(string userId, int id, CancellationToken ct = default)
    {
        var note = await _notes.GetDeletedAsync(userId, id, ct);
        if (note is null) return ServiceResult.Fail("Note not found in trash.");

        _notes.Remove(note);
        await _notes.SaveChangesAsync(ct);
        await _audit.LogAsync(AuditActions.NotePurged, userId, nameof(Note), id.ToString(), ct: ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<NoteDetailsDto>> DuplicateAsync(string userId, int id, CancellationToken ct = default)
    {
        var source = await _notes.GetWithTagsAsync(userId, id, ct);
        if (source is null) return ServiceResult<NoteDetailsDto>.Fail("Note not found.");

        var title = source.Title.Length + 7 > Note.TitleMaxLength
            ? source.Title[..(Note.TitleMaxLength - 7)] + " (Copy)"
            : source.Title + " (Copy)";

        var copy = new Note
        {
            UserId = userId,
            Title = title,
            Content = source.Content,
            ContentFormat = source.ContentFormat,
            CategoryId = source.CategoryId,
            IsPinned = false,
            IsArchived = source.IsArchived,
            NoteTags = source.NoteTags.Select(nt => new NoteTag { TagId = nt.TagId }).ToList(),
        };

        await _notes.AddAsync(copy, ct);
        await _notes.SaveChangesAsync(ct);

        // Reload with Category/Tag navigations populated (copy.NoteTags only carries TagId so far).
        var saved = await _notes.GetWithTagsAsync(userId, copy.Id, ct);
        await _audit.LogAsync(AuditActions.NoteDuplicated, userId, nameof(Note), copy.Id.ToString(),
            detail: $"source={id}", ct: ct);
        return ServiceResult<NoteDetailsDto>.Ok(MapDetails(saved!));
    }

    public Task<PagedResult<NoteSummaryDto>> SearchAsync(string userId, NoteQuery query, CancellationToken ct = default)
        => _notes.SearchAsync(userId, NormalizeQuery(query), ct);

    public Task<IReadOnlyList<NoteSummaryDto>> GetRecentAsync(string userId, int count, CancellationToken ct = default)
        => _notes.GetRecentAsync(userId, count, ct);

    public Task<int> CountAsync(string userId, CancellationToken ct = default)
        => _notes.CountAsync(userId, ct);

    // ---- helpers ----

    private async Task<string[]?> ValidateInputAsync(string userId, NoteInput input, CancellationToken ct)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(input.Title))
            errors.Add("Title is required.");
        else if (input.Title.Trim().Length > Note.TitleMaxLength)
            errors.Add($"Title must be at most {Note.TitleMaxLength} characters.");

        if (string.IsNullOrWhiteSpace(input.Content))
            errors.Add("Content is required.");
        else if (input.Content.Length > Note.ContentMaxLength)
            errors.Add($"Content is too long (max {Note.ContentMaxLength} characters).");

        if (input.CategoryId.HasValue &&
            !await _notes.CategoryBelongsToUserAsync(input.CategoryId.Value, userId, ct))
            errors.Add("Selected category does not exist.");

        var tags = NormalizeTags(input.TagsInput);
        if (tags.Count > MaxTagsPerNote)
            errors.Add($"A note can have at most {MaxTagsPerNote} tags.");

        return errors.Count > 0 ? errors.ToArray() : null;
    }

    /// <summary>Normalize, de-duplicate, and resolve-or-create tag entities.</summary>
    internal static List<string> NormalizeTags(string? tagsInput)
    {
        if (string.IsNullOrWhiteSpace(tagsInput)) return new List<string>();
        return tagsInput.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.ToLowerInvariant())
            .Where(t => t.Length is > 0 and <= Tag.NameMaxLength)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private async Task<List<NoteTag>> ResolveTagsAsync(string userId, string? tagsInput, CancellationToken ct)
    {
        var result = new List<NoteTag>();
        foreach (var name in NormalizeTags(tagsInput))
        {
            var tag = await _tags.FindByNameAsync(userId, name, ct);
            if (tag is null)
            {
                tag = new Tag { UserId = userId, Name = name };
                await _tags.AddAsync(tag, ct);
            }
            result.Add(new NoteTag { Tag = tag });
        }
        return result;
    }

    private static NoteQuery NormalizeQuery(NoteQuery query) => query with
    {
        Page = Math.Max(1, query.Page),
        PageSize = Math.Clamp(query.PageSize, 1, 50),
        Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
    };

    private static NoteDetailsDto MapDetails(Note note) => new(
        note.Id, note.Title, note.Content, note.ContentFormat,
        note.CategoryId, note.Category?.Name,
        note.NoteTags.Select(nt => nt.Tag.Name).OrderBy(n => n).ToList(),
        note.CreatedDate, note.UpdatedDate, note.IsPinned, note.IsArchived, note.DeletedDate);
}
