using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Common;

namespace NotesApp.Web.Pages.Admin;

// Protected by the folder-level "Admin" policy in Program.cs.
public class AuditModel : PageModel
{
    private readonly IAuditService _audit;

    public AuditModel(IAuditService audit) => _audit = audit;

    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    public PagedResult<AuditLogDto> Result { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct)
        => Result = await _audit.ListAsync(PageNumber, 25, ct);
}
