using Microsoft.EntityFrameworkCore;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Categories;
using NotesApp.Domain.Entities;

namespace NotesApp.Infrastructure.Persistence;

public class CategoryRepository : ICategoryRepository
{
    private readonly ApplicationDbContext _context;

    public CategoryRepository(ApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<CategoryDto>> ListWithCountsAsync(string userId, CancellationToken ct = default)
        => await _context.Categories.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description,
                c.Notes.Count(n => !n.IsDeleted), c.CreatedDate))
            .ToListAsync(ct);

    public Task<Category?> GetAsync(string userId, int id, CancellationToken ct = default)
        => _context.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);

    public Task<Category?> FindByNameAsync(string userId, string name, CancellationToken ct = default)
        => _context.Categories.FirstOrDefaultAsync(c => c.UserId == userId && c.Name == name, ct);

    public async Task AddAsync(Category category, CancellationToken ct = default)
        => await _context.Categories.AddAsync(category, ct);

    public async Task DeleteAsync(Category category, CancellationToken ct = default)
    {
        // Keep every note; just unassign the category.
        await _context.Notes
            .Where(n => n.CategoryId == category.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.CategoryId, (int?)null), ct);

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync(ct);
    }

    public Task<int> CountAsync(string userId, CancellationToken ct = default)
        => _context.Categories.CountAsync(c => c.UserId == userId, ct);

    public Task SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);
}
