using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotesApp.Application.Abstractions;
using NotesApp.Application.Common;
using NotesApp.Domain.Entities;

namespace NotesApp.Infrastructure.Persistence;

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _context;
    private readonly IRequestContext _request;
    private readonly ILogger<AuditService> _logger;

    public AuditService(ApplicationDbContext context, IRequestContext request, ILogger<AuditService> logger)
    {
        _context = context;
        _request = request;
        _logger = logger;
    }

    public async Task LogAsync(string action, string? userId, string? entityType = null, string? entityId = null,
        bool success = true, string? detail = null, CancellationToken ct = default)
    {
        try
        {
            _context.AuditLogs.Add(new AuditLog
            {
                TimestampUtc = DateTime.UtcNow,
                UserId = userId,
                Action = Trim(action, AuditLog.ActionMaxLength)!,
                EntityType = Trim(entityType, AuditLog.EntityTypeMaxLength),
                EntityId = Trim(entityId, AuditLog.EntityIdMaxLength),
                IpAddress = Trim(_request.IpAddress, AuditLog.IpMaxLength),
                Success = success,
                Detail = Trim(detail, AuditLog.DetailMaxLength),
            });
            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to write audit entry {Action}", action);
        }
    }

    public async Task<PagedResult<AuditLogDto>> ListAsync(int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _context.AuditLogs.AsNoTracking();
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new AuditLogDto(a.Id, a.TimestampUtc, a.UserId, a.Action, a.EntityType,
                a.EntityId, a.IpAddress, a.Success, a.Detail))
            .ToListAsync(ct);
        return new PagedResult<AuditLogDto>(items, page, pageSize, total);
    }

    private static string? Trim(string? value, int max)
        => value is null ? null : (value.Length <= max ? value : value[..max]);
}
