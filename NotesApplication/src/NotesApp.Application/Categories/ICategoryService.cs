using System.ComponentModel.DataAnnotations;
using NotesApp.Application.Common;

namespace NotesApp.Application.Categories;

public record CategoryInput
{
    [Required, StringLength(100, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }
}

public record CategoryDto(int Id, string Name, string? Description, int NoteCount, DateTime CreatedDate);

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> ListAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<CategoryDto>> CreateAsync(string userId, CategoryInput input, CancellationToken ct = default);
    Task<ServiceResult<CategoryDto>> UpdateAsync(string userId, int id, CategoryInput input, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(string userId, int id, CancellationToken ct = default);
}
