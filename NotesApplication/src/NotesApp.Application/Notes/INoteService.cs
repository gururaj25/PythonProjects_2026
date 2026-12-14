using System.ComponentModel.DataAnnotations;
using NotesApp.Application.Common;

namespace NotesApp.Application.Notes;

public record NoteInput
{
    [Required, StringLength(200, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(50_000)]
    public string Content { get; set; } = string.Empty;

    public int? CategoryId { get; set; }

    /// <summary>Comma/space separated tag input from the UI.</summary>
    public string? TagsInput { get; set; }

    public bool IsPinned { get; set; }
    public bool IsArchived { get; set; }

    /// <summary>
    /// UpdatedDate ticks the editor loaded (edit only). When present and stale, the update is rejected
    /// so two tabs/devices cannot silently overwrite each other.
    /// </summary>
    public long? ExpectedUpdatedTicks { get; set; }
}

public record NoteQuery
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public int? TagId { get; set; }
    /// <summary>updated (default) | created | oldest | title</summary>
    /// <summary>Archived notes are hidden unless this is true.</summary>
    public bool IncludeArchived { get; set; }
    public string Sort { get; set; } = "updated";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public record NoteSummaryDto(int Id, string Title, string? CategoryName, IReadOnlyList<string> Tags,
    string Snippet, DateTime CreatedDate, DateTime UpdatedDate, bool IsPinned, bool IsArchived,
    /// <summary>Tag ids aligned index-for-index with <see cref="Tags"/> (both ordered by tag name).</summary>
    IReadOnlyList<int>? TagIds = null);

public record NoteDetailsDto(int Id, string Title, string Content, string ContentFormat,
    int? CategoryId, string? CategoryName, IReadOnlyList<string> Tags,
    DateTime CreatedDate, DateTime UpdatedDate, bool IsPinned, bool IsArchived,
    DateTime? DeletedDate = null);

public interface INoteService
{
    Task<ServiceResult<NoteDetailsDto>> CreateAsync(string userId, NoteInput input, CancellationToken ct = default);
    Task<ServiceResult<NoteDetailsDto>> UpdateAsync(string userId, int id, NoteInput input, CancellationToken ct = default);
    /// <summary>Soft delete. Returns failure when the note does not exist for this user.</summary>
    Task<ServiceResult> DeleteAsync(string userId, int id, CancellationToken ct = default);
    Task<ServiceResult<NoteDetailsDto>> GetDetailsAsync(string userId, int id, CancellationToken ct = default);
    Task<PagedResult<NoteSummaryDto>> SearchAsync(string userId, NoteQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<NoteSummaryDto>> GetRecentAsync(string userId, int count, CancellationToken ct = default);
    Task<int> CountAsync(string userId, CancellationToken ct = default);

    /// <summary>Soft-deleted notes for this user, most recently deleted first.</summary>
    Task<IReadOnlyList<NoteDetailsDto>> GetTrashAsync(string userId, CancellationToken ct = default);

    /// <summary>Restores a soft-deleted note. Returns failure when it doesn't exist, isn't deleted, or isn't the caller's.</summary>
    Task<ServiceResult> RestoreAsync(string userId, int id, CancellationToken ct = default);

    /// <summary>Permanently removes a soft-deleted note and its tag links. Cannot be undone.</summary>
    Task<ServiceResult> PermanentlyDeleteAsync(string userId, int id, CancellationToken ct = default);

    /// <summary>Creates a new note that copies title (suffixed), content, category, and tags of an existing note.</summary>
    Task<ServiceResult<NoteDetailsDto>> DuplicateAsync(string userId, int id, CancellationToken ct = default);
}
