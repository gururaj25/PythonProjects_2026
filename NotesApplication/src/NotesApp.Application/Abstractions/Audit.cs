using NotesApp.Application.Common;

namespace NotesApp.Application.Abstractions;

/// <summary>Well-known audit action names (stable strings — they are stored in the database).</summary>
public static class AuditActions
{
    public const string NoteCreated = "Note.Created";
    public const string NoteUpdated = "Note.Updated";
    public const string NoteDeleted = "Note.Deleted";
    public const string NoteRestored = "Note.Restored";
    public const string NotePurged = "Note.Purged";
    public const string NoteDuplicated = "Note.Duplicated";
    public const string LoginSucceeded = "Auth.LoginSucceeded";
    public const string LoginFailed = "Auth.LoginFailed";
    public const string LoginLockedOut = "Auth.LoginLockedOut";
    public const string UserCreated = "Admin.UserCreated";
    public const string UserActivated = "Admin.UserActivated";
    public const string UserDeactivated = "Admin.UserDeactivated";
    public const string RoleChanged = "Admin.RoleChanged";
}

public record AuditLogDto(long Id, DateTime TimestampUtc, string? UserId, string Action,
    string? EntityType, string? EntityId, string? IpAddress, bool Success, string? Detail);

/// <summary>Request facts the Application layer needs without depending on ASP.NET Core.</summary>
public interface IRequestContext
{
    string? IpAddress { get; }
}

public interface IAuditService
{
    /// <summary>Best-effort: an audit failure is logged but never breaks the business operation.</summary>
    Task LogAsync(string action, string? userId, string? entityType = null, string? entityId = null,
        bool success = true, string? detail = null, CancellationToken ct = default);

    Task<PagedResult<AuditLogDto>> ListAsync(int page, int pageSize, CancellationToken ct = default);
}

/// <summary>No-op used by unit tests and any composition that doesn't need auditing.</summary>
public sealed class NullAuditService : IAuditService
{
    public static readonly NullAuditService Instance = new();

    public Task LogAsync(string action, string? userId, string? entityType = null, string? entityId = null,
        bool success = true, string? detail = null, CancellationToken ct = default) => Task.CompletedTask;

    public Task<PagedResult<AuditLogDto>> ListAsync(int page, int pageSize, CancellationToken ct = default)
        => Task.FromResult(new PagedResult<AuditLogDto>(Array.Empty<AuditLogDto>(), page, pageSize, 0));
}
