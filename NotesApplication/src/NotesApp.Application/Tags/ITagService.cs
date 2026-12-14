using NotesApp.Application.Common;

namespace NotesApp.Application.Tags;

public record TagInput
{
    public string Name { get; set; } = string.Empty;
}

public record TagDto(int Id, string Name, int NoteCount);

public interface ITagService
{
    /// <summary>This user's tags, with note counts.</summary>
    Task<IReadOnlyList<TagDto>> ListAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<TagDto>> CreateAsync(string userId, TagInput input, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(string userId, int id, CancellationToken ct = default);
}
