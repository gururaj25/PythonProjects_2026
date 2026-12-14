using Microsoft.EntityFrameworkCore;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Tags;
using NotesApp.Domain.Entities;

namespace NotesApp.Infrastructure.Persistence;

public class TagRepository : ITagRepository
{
    private readonly ApplicationDbContext _context;

    public TagRepository(ApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<TagDto>> ListWithCountsAsync(string userId, CancellationToken ct = default)
        => await _context.Tags.AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.Name)
            .Select(t => new TagDto(t.Id, t.Name,
                t.NoteTags.Count(nt => !nt.Note.IsDeleted)))
            .ToListAsync(ct);

    public Task<Tag?> FindByNameAsync(string userId, string name, CancellationToken ct = default)
        => _context.Tags.FirstOrDefaultAsync(t => t.UserId == userId && t.Name == name, ct);

    public Task<Tag?> GetAsync(string userId, int id, CancellationToken ct = default)
        => _context.Tags.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct);

    public async Task AddAsync(Tag tag, CancellationToken ct = default)
        => await _context.Tags.AddAsync(tag, ct);

    public async Task DeleteAsync(Tag tag, CancellationToken ct = default)
    {
        _context.Tags.Remove(tag); // NoteTags cascade
        await _context.SaveChangesAsync(ct);
    }

    public Task<int> CountForUserAsync(string userId, CancellationToken ct = default)
        => _context.Tags.CountAsync(t => t.UserId == userId, ct);

    public Task SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);
}
