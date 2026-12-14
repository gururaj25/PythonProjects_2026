namespace NotesApp.Domain.Entities;

/// <summary>Many-to-many join between Note and Tag.</summary>
public class NoteTag
{
    public int NoteId { get; set; }

    public int TagId { get; set; }

    public Note Note { get; set; } = null!;

    public Tag Tag { get; set; } = null!;
}
