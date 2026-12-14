using Markdig;
using System.Text.RegularExpressions;

namespace NotesApp.Application.Notes;

public class MarkdownService : IMarkdownService
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    public string RenderToHtml(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return string.Empty;

        var rawHtml = Markdown.ToHtml(markdown, Pipeline);
        // Sanitize to prevent XSS (strip scripts and inline event handlers)
        var sanitized = Regex.Replace(rawHtml, "<script[^>]*>.*?</script>", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        sanitized = Regex.Replace(sanitized, "on\\w+\\s*=", "data-sanitized=", RegexOptions.IgnoreCase);
        return sanitized;
    }
}
