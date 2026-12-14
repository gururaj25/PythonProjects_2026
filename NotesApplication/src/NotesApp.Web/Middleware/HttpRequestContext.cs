using NotesApp.Application.Abstractions;

namespace NotesApp.Web.Middleware;

/// <summary>Exposes the caller's IP to the Application layer (used for audit entries).</summary>
public class HttpRequestContext : IRequestContext
{
    private readonly IHttpContextAccessor _accessor;

    public HttpRequestContext(IHttpContextAccessor accessor) => _accessor = accessor;

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
