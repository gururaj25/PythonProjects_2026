using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using NotesApp.Application.Categories;
using NotesApp.Application.Common;
using NotesApp.Application.Notes;
using NotesApp.Application.Tags;

namespace NotesApp.Web.Pages.Notes;

public class IndexModel : PageModel
{
    private readonly INoteService _notes;
    private readonly ICategoryService _categories;
    private readonly ITagService _tags;

    public IndexModel(INoteService notes, ICategoryService categories, ITagService tags)
    {
        _notes = notes;
        _categories = categories;
        _tags = tags;
    }

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? CategoryId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? TagId { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool IncludeArchived { get; set; }

    [BindProperty(SupportsGet = true)]
    public string Sort { get; set; } = "updated";

    [BindProperty(SupportsGet = true)]
    public int Page { get; set; } = 1;

    public PagedResult<NoteSummaryDto> Result { get; private set; } = null!;
    public SelectList CategoryOptions { get; private set; } = null!;
    public SelectList TagOptions { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var categories = await _categories.ListAsync(userId, ct);
        CategoryOptions = new SelectList(categories, nameof(CategoryDto.Id), nameof(CategoryDto.Name));
        var tags = await _tags.ListAsync(userId, ct);
        TagOptions = new SelectList(tags, nameof(TagDto.Id), nameof(TagDto.Name));

        Result = await _notes.SearchAsync(userId, new NoteQuery
        {
            Search = Search,
            CategoryId = CategoryId,
            TagId = TagId,
            IncludeArchived = IncludeArchived,
            Sort = Sort,
            Page = Page,
            PageSize = 10
        }, ct);
    }

    public string SortLink(string sort) => QueryString(new { sort, page = 1 });

    public string PageLink(int page) => QueryString(new { page });

    private string QueryString(object overrides)
    {
        var routeValues = new Dictionary<string, string?>
        {
            ["search"] = Search,
            ["categoryId"] = CategoryId?.ToString(),
            ["tagId"] = TagId?.ToString(),
            ["includeArchived"] = IncludeArchived ? "true" : null,
            ["sort"] = Sort,
            ["page"] = Page.ToString()
        };
        foreach (var prop in overrides.GetType().GetProperties())
            routeValues[prop.Name.ToLowerInvariant()] = prop.GetValue(overrides)?.ToString();
        return Url.Page("/Notes/Index", null, routeValues) ?? "/Notes";
    }
}
