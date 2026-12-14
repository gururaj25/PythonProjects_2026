namespace NotesApp.Domain.Entities;

/// <summary>
/// A note owned by exactly one user. Ownership is enforced server-side:
/// every query is filtered by UserId.
/// </summary>
public class Note
{
    public const int TitleMaxLength = 200;
    public const int ContentMaxLength = 50_000;

    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Provider-agnostic text. Currently plain text with paragraphs.
    /// "ContentFormat" lets a later version switch to Markdown / rich text
    /// without a data migration of existing notes.
    /// </summary>
    public string Content { get; set; } = string.Empty;

    public string ContentFormat { get; set; } = ContentFormats.Plain;

    public int? CategoryId { get; set; }

    public bool IsPinned { get; set; }

    public bool IsArchived { get; set; }

    // Soft delete: Trash / restore UI is future work; data is preserved now.
    public bool IsDeleted { get; set; }

    public DateTime? DeletedDate { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;

    public Category? Category { get; set; }

    public ICollection<NoteTag> NoteTags { get; set; } = new List<NoteTag>();
}

public static class ContentFormats
{
    public const string Plain = "plain";
    public const string Markdown = "markdown";
}
