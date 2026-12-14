using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Notes;

namespace NotesApp.Web.Pages.Notes;

public class DetailsModel : PageModel
{
    private readonly INoteService _notes;
    private readonly IMarkdownService _markdown;

    public DetailsModel(INoteService notes, IMarkdownService markdown)
    {
        _notes = notes;
        _markdown = markdown;
    }

    public NoteDetailsDto Note { get; private set; } = null!;
    public string RenderedContent => _markdown.RenderToHtml(Note?.Content);

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.GetDetailsAsync(userId, id, ct);
        if (!result.Succeeded || result.Value is null) return NotFound();
        Note = result.Value;
        return Page();
    }

    public async Task<IActionResult> OnPostDuplicateAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.DuplicateAsync(userId, id, ct);
        if (!result.Succeeded || result.Value is null) return NotFound();

        TempData["Success"] = "Note duplicated.";
        return RedirectToPage("/Notes/Details", new { id = result.Value.Id });
    }

    public async Task<IActionResult> OnGetExportAsync(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _notes.GetDetailsAsync(userId, id, ct);
        if (!result.Succeeded || result.Value is null) return NotFound();

        var note = result.Value;
        var markdownContent = $"# {note.Title}\n\n**Category:** {note.CategoryName ?? "None"}\n**Tags:** {string.Join(", ", note.Tags)}\n**Created:** {note.CreatedDate:yyyy-MM-dd}\n\n---\n\n{note.Content}";
        var bytes = System.Text.Encoding.UTF8.GetBytes(markdownContent);
        var fileName = $"{SanitizeFileName(note.Title)}.md";
        return File(bytes, "text/markdown", fileName);
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "note" : name.Trim();
    }
}
