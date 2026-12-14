using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using NotesApp.Application.Categories;
using NotesApp.Application.Notes;

namespace NotesApp.Web.Pages.Notes;

public class EditModel : PageModel
{
    private readonly INoteService _notes;
    private readonly ICategoryService _categories;

    public EditModel(INoteService notes, ICategoryService categories)
    {
        _notes = notes;
        _categories = categories;
    }

    [BindProperty]
    public NoteInput Input { get; set; } = new();

    public int NoteId { get; private set; }
    public SelectList CategoryOptions { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.GetDetailsAsync(userId, id, ct);
        if (!result.Succeeded || result.Value is null) return NotFound();

        NoteId = id;
        Input = new NoteInput
        {
            Title = result.Value.Title,
            Content = result.Value.Content,
            CategoryId = result.Value.CategoryId,
            TagsInput = string.Join(", ", result.Value.Tags),
            IsPinned = result.Value.IsPinned,
            IsArchived = result.Value.IsArchived,
            ExpectedUpdatedTicks = result.Value.UpdatedDate.Ticks
        };
        CategoryOptions = await LoadCategoriesAsync(userId, ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, string action, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        NoteId = id;
        CategoryOptions = await LoadCategoriesAsync(userId, ct);
        if (!ModelState.IsValid) return Page();

        var result = await _notes.UpdateAsync(userId, id, Input, ct);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
            return Page();
        }

        TempData["Success"] = "Note updated.";
        return action == "continue"
            ? RedirectToPage("/Notes/Edit", new { id })
            : RedirectToPage("/Notes/Details", new { id });
    }

    private async Task<SelectList> LoadCategoriesAsync(string userId, CancellationToken ct)
    {
        var categories = await _categories.ListAsync(userId, ct);
        return new SelectList(categories, nameof(CategoryDto.Id), nameof(CategoryDto.Name));
    }
}
