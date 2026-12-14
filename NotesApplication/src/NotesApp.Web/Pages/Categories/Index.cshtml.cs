using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Categories;

namespace NotesApp.Web.Pages.Categories;

public class IndexModel : PageModel
{
    private readonly ICategoryService _categories;

    public IndexModel(ICategoryService categories) => _categories = categories;

    [BindProperty]
    public CategoryInput Input { get; set; } = new();

    public IReadOnlyList<CategoryDto> Categories { get; private set; } = Array.Empty<CategoryDto>();

    public async Task OnGetAsync(CancellationToken ct)
        => Categories = await _categories.ListAsync(UserId, ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            Categories = await _categories.ListAsync(UserId, ct);
            return Page();
        }

        var result = await _categories.CreateAsync(UserId, Input, ct);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
            Categories = await _categories.ListAsync(UserId, ct);
            return Page();
        }

        TempData["Success"] = "Category created.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken ct)
    {
        var result = await _categories.DeleteAsync(UserId, id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? "Category deleted. Its notes were kept and are now uncategorized."
                             : string.Join(" ", result.Errors);
        return RedirectToPage();
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
