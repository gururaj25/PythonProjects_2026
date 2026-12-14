using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Categories;

namespace NotesApp.Web.Pages.Categories;

public class EditModel : PageModel
{
    private readonly ICategoryService _categories;

    public EditModel(ICategoryService categories) => _categories = categories;

    [BindProperty]
    public CategoryInput Input { get; set; } = new();

    public int CategoryId { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken ct)
    {
        var list = await _categories.ListAsync(UserId, ct);
        var category = list.FirstOrDefault(c => c.Id == id);
        if (category is null) return NotFound();

        CategoryId = id;
        Input = new CategoryInput { Name = category.Name, Description = category.Description };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken ct)
    {
        CategoryId = id;
        if (!ModelState.IsValid) return Page();

        var result = await _categories.UpdateAsync(UserId, id, Input, ct);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
            return Page();
        }

        TempData["Success"] = "Category updated.";
        return RedirectToPage("/Categories/Index");
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
