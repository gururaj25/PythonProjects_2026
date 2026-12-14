namespace NotesApp.Domain.Entities;

/// <summary>
/// Tags are owned by a single user; names are unique per user (normalized lowercase in the service layer).
/// One user's tags can never be seen, assigned or deleted by another user.
/// </summary>
public class Tag
{
    public const int NameMaxLength = 50;

    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    public ICollection<NoteTag> NoteTags { get; set; } = new List<NoteTag>();
}
