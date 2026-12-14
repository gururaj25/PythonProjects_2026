namespace NotesApp.Application.Notes;

public interface IMarkdownService
{
    string RenderToHtml(string? markdown);
}
