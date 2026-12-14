using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using NotesApp.Application.Categories;
using NotesApp.Application.Notes;

namespace NotesApp.Web.Pages.Notes;

public class CreateModel : PageModel
{
    private readonly INoteService _notes;
    private readonly ICategoryService _categories;

    public CreateModel(INoteService notes, ICategoryService categories)
    {
        _notes = notes;
        _categories = categories;
    }

    [BindProperty]
    public NoteInput Input { get; set; } = new();

    public SelectList CategoryOptions { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct)
        => CategoryOptions = await LoadCategoriesAsync(ct);

    public async Task<IActionResult> OnPostAsync(string action, CancellationToken ct)
    {
        CategoryOptions = await LoadCategoriesAsync(ct);
        if (!ModelState.IsValid) return Page();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.CreateAsync(userId, Input, ct);
        if (!result.Succeeded || result.Value is null)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
            return Page();
        }

        TempData["Success"] = "Note created.";
        return action == "continue"
            ? RedirectToPage("/Notes/Edit", new { id = result.Value.Id })
            : RedirectToPage("/Notes/Details", new { id = result.Value.Id });
    }

    private async Task<SelectList> LoadCategoriesAsync(CancellationToken ct)
    {
        var categories = await _categories.ListAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        return new SelectList(categories, nameof(CategoryDto.Id), nameof(CategoryDto.Name));
    }
}
