using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace NotesApp.Web.Pages;

[IgnoreAntiforgeryToken]
public class StatusCodeModel : PageModel
{
    public int Code { get; private set; }
    public string Title { get; private set; } = "Error";
    public string Message { get; private set; } = "An unexpected problem occurred.";

    public IActionResult OnGet(int code)
    {
        Code = code;
        (Title, Message) = code switch
        {
            400 => ("Bad request", "The request could not be understood."),
            403 => ("Access denied", "You don't have permission to view this page."),
            404 => ("Page not found", "The page you're looking for doesn't exist or may have been moved."),
            405 => ("Method not allowed", "This action is not supported here."),
            500 => ("Server error", "Something went wrong on our side."),
            _ => ("Error", "An unexpected problem occurred.")
        };
        return Page();
    }
}
