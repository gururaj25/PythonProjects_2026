using Microsoft.AspNetCore.Mvc.RazorPages;
using NotesApp.Application.Admin;

namespace NotesApp.Web.Pages.Admin;

public class IndexModel : PageModel
{
    private readonly IAdminService _admin;

    public IndexModel(IAdminService admin) => _admin = admin;

    public AdminDashboardDto Stats { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct)
        => Stats = await _admin.GetDashboardAsync(ct);
}
