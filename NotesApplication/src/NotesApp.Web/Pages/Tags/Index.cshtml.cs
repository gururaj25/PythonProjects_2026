using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Tags;

namespace NotesApp.Web.Pages.Tags;

public class IndexModel : PageModel
{
    private readonly ITagService _tags;

    public IndexModel(ITagService tags) => _tags = tags;

    [BindProperty]
    public TagInput Input { get; set; } = new();

    public IReadOnlyList<TagDto> Tags { get; private set; } = Array.Empty<TagDto>();

    public async Task OnGetAsync(CancellationToken ct)
        => Tags = await _tags.ListAsync(UserId, ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Input.Name))
        {
            ModelState.AddModelError("Input.Name", "Tag name is required.");
            Tags = await _tags.ListAsync(UserId, ct);
            return Page();
        }

        var result = await _tags.CreateAsync(UserId, Input, ct);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
            Tags = await _tags.ListAsync(UserId, ct);
            return Page();
        }

        TempData["Success"] = "Tag added.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken ct)
    {
        var result = await _tags.DeleteAsync(UserId, id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? "Tag deleted." : string.Join(" ", result.Errors);
        return RedirectToPage();
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
