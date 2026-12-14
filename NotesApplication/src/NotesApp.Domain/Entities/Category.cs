namespace NotesApp.Domain.Entities;

/// <summary>
/// User-scoped category. A future "global/admin category" concept can be
/// added with a nullable UserId plus an IsGlobal flag without breaking this model.
/// </summary>
public class Category
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;

    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;

    public ICollection<Note> Notes { get; set; } = new List<Note>();
}
