using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Notes;

namespace NotesApp.Web.Pages.Notes;

public class TrashModel : PageModel
{
    private readonly INoteService _notes;

    public TrashModel(INoteService notes) => _notes = notes;

    public IReadOnlyList<NoteDetailsDto> Items { get; private set; } = Array.Empty<NoteDetailsDto>();

    public async Task OnGetAsync(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        Items = await _notes.GetTrashAsync(userId, ct);
    }

    public async Task<IActionResult> OnPostRestoreAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.RestoreAsync(userId, id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Note restored."
            : "Note not found in trash.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPurgeAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.PermanentlyDeleteAsync(userId, id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Note permanently deleted."
            : "Note not found in trash.";
        return RedirectToPage();
    }
}
