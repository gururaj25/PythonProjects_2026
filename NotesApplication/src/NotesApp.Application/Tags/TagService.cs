using NotesApp.Application.Abstractions;
using NotesApp.Application.Common;
using NotesApp.Domain.Entities;
using NotesApp.Application.Notes;

namespace NotesApp.Application.Tags;

public class TagService : ITagService
{
    private readonly ITagRepository _tags;

    public TagService(ITagRepository tags) => _tags = tags;

    public Task<IReadOnlyList<TagDto>> ListAsync(string userId, CancellationToken ct = default)
        => _tags.ListWithCountsAsync(userId, ct);

    public async Task<ServiceResult<TagDto>> CreateAsync(string userId, TagInput input, CancellationToken ct = default)
    {
        var normalized = NoteService.NormalizeTags(input.Name).FirstOrDefault();
        if (normalized is null) return ServiceResult<TagDto>.Fail("Tag name is required.");
        if (normalized.Length > Tag.NameMaxLength) return ServiceResult<TagDto>.Fail($"Tag is too long (max {Tag.NameMaxLength}).");

        var existing = await _tags.FindByNameAsync(userId, normalized, ct);
        if (existing is not null)
            return ServiceResult<TagDto>.Ok(new TagDto(existing.Id, existing.Name, 0));

        var tag = new Tag { UserId = userId, Name = normalized };
        await _tags.AddAsync(tag, ct);
        await _tags.SaveChangesAsync(ct);
        return ServiceResult<TagDto>.Ok(new TagDto(tag.Id, tag.Name, 0));
    }

    public async Task<ServiceResult> DeleteAsync(string userId, int id, CancellationToken ct = default)
    {
        // Ownership is enforced in the query: another user's tag id is "not found" (404-style, no leak).
        var tag = await _tags.GetAsync(userId, id, ct);
        if (tag is null) return ServiceResult.Fail("Tag not found.");

        await _tags.DeleteAsync(tag, ct); // join rows cascade
        return ServiceResult.Ok();
    }
}
