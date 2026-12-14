using NotesApp.Application.Abstractions;
using NotesApp.Application.Common;
using NotesApp.Domain.Entities;

namespace NotesApp.Application.Categories;

public class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categories;

    public CategoryService(ICategoryRepository categories) => _categories = categories;

    public Task<IReadOnlyList<CategoryDto>> ListAsync(string userId, CancellationToken ct = default)
        => _categories.ListWithCountsAsync(userId, ct);

    public async Task<ServiceResult<CategoryDto>> CreateAsync(string userId, CategoryInput input, CancellationToken ct = default)
    {
        var name = input.Name.Trim();
        if (name.Length == 0) return ServiceResult<CategoryDto>.Fail("Name is required.");
        if (name.Length > Category.NameMaxLength) return ServiceResult<CategoryDto>.Fail($"Name is too long (max {Category.NameMaxLength}).");

        var existing = await _categories.FindByNameAsync(userId, name, ct);
        if (existing is not null) return ServiceResult<CategoryDto>.Fail("A category with this name already exists.");

        var category = new Category
        {
            UserId = userId,
            Name = name,
            Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim()
        };
        await _categories.AddAsync(category, ct);
        await _categories.SaveChangesAsync(ct);
        return ServiceResult<CategoryDto>.Ok(new CategoryDto(category.Id, category.Name, category.Description, 0, category.CreatedDate));
    }

    public async Task<ServiceResult<CategoryDto>> UpdateAsync(string userId, int id, CategoryInput input, CancellationToken ct = default)
    {
        var category = await _categories.GetAsync(userId, id, ct);
        if (category is null) return ServiceResult<CategoryDto>.Fail("Category not found.");

        var name = input.Name.Trim();
        if (name.Length == 0) return ServiceResult<CategoryDto>.Fail("Name is required.");

        var duplicate = await _categories.FindByNameAsync(userId, name, ct);
        if (duplicate is not null && duplicate.Id != id)
            return ServiceResult<CategoryDto>.Fail("A category with this name already exists.");

        category.Name = name;
        category.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        await _categories.SaveChangesAsync(ct);
        return ServiceResult<CategoryDto>.Ok(new CategoryDto(category.Id, category.Name, category.Description,
            category.Notes.Count, category.CreatedDate));
    }

    public async Task<ServiceResult> DeleteAsync(string userId, int id, CancellationToken ct = default)
    {
        var category = await _categories.GetAsync(userId, id, ct);
        if (category is null) return ServiceResult.Fail("Category not found.");

        await _categories.DeleteAsync(category, ct); // notes keep their content; CategoryId set to NULL
        return ServiceResult.Ok();
    }
}
