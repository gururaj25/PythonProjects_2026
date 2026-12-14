using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Notes;

namespace NotesApp.Web.Pages.Notes;

public class DeleteModel : PageModel
{
    private readonly INoteService _notes;

    public DeleteModel(INoteService notes) => _notes = notes;

    public NoteDetailsDto Note { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.GetDetailsAsync(userId, id, ct);
        if (!result.Succeeded || result.Value is null) return NotFound();
        Note = result.Value;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.DeleteAsync(userId, id, ct);
        if (!result.Succeeded) return NotFound();

        TempData["Success"] = "Note deleted.";
        return RedirectToPage("/Notes/Index");
    }
}
