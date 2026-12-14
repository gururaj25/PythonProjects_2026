namespace NotesApp.Domain.Entities;

/// <summary>
/// Append-only record of a security- or data-relevant action.
/// Never stores note content, passwords, tokens or other secrets.
/// UserId is a plain string (no foreign key) so history survives user removal.
/// </summary>
public class AuditLog
{
    public const int ActionMaxLength = 64;
    public const int EntityTypeMaxLength = 64;
    public const int EntityIdMaxLength = 64;
    public const int IpMaxLength = 64;
    public const int DetailMaxLength = 256;

    public long Id { get; set; }

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Acting user, or null for anonymous/unknown (e.g. failed login for an unknown name).</summary>
    public string? UserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? EntityType { get; set; }

    public string? EntityId { get; set; }

    public string? IpAddress { get; set; }

    public bool Success { get; set; } = true;

    public string? Detail { get; set; }
}
