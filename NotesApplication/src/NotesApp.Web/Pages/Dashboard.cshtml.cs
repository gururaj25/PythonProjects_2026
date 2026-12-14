using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Categories;
using NotesApp.Application.Notes;
using NotesApp.Application.Tags;

namespace NotesApp.Web.Pages;

public class DashboardModel : PageModel
{
    private readonly INoteService _notes;
    private readonly ICategoryService _categories;
    private readonly ITagService _tags;

    public DashboardModel(INoteService notes, ICategoryService categories, ITagService tags)
    {
        _notes = notes;
        _categories = categories;
        _tags = tags;
    }

    public string DisplayName => User.FindFirst("DisplayName")?.Value
        ?? User.FindFirstValue(ClaimTypes.Name)
        ?? "there";

    public int NoteCount { get; private set; }
    public int CategoryCount { get; private set; }
    public int TagCount { get; private set; }
    public IReadOnlyList<NoteSummaryDto> RecentNotes { get; private set; } = Array.Empty<NoteSummaryDto>();

    public async Task OnGetAsync(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        NoteCount = await _notes.CountAsync(userId, ct);
        CategoryCount = (await _categories.ListAsync(userId, ct)).Count;
        TagCount = (await _tags.ListAsync(userId, ct)).Count;
        RecentNotes = await _notes.GetRecentAsync(userId, 6, ct);
    }
}
