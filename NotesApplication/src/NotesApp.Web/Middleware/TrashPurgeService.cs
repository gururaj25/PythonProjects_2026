using NotesApp.Application.Abstractions;

namespace NotesApp.Web.Middleware;

/// <summary>
/// Permanently removes notes that have sat in Trash longer than Trash:RetentionDays (default 30).
/// Set Trash:RetentionDays to 0 to disable. Runs shortly after startup, then every 6 hours.
/// </summary>
public class TrashPurgeService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly ILogger<TrashPurgeService> _logger;

    public TrashPurgeService(IServiceScopeFactory scopes, IConfiguration config, ILogger<TrashPurgeService> logger)
    {
        _scopes = scopes;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var days = _config.GetValue("Trash:RetentionDays", 30);
        if (days <= 0)
        {
            _logger.LogInformation("Trash purge disabled (Trash:RetentionDays = {Days}).", days);
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                await PurgeOnceAsync(days, stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // normal shutdown
        }
    }

    private async Task PurgeOnceAsync(int days, CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var notes = scope.ServiceProvider.GetRequiredService<INoteRepository>();
            var removed = await notes.PurgeDeletedBeforeAsync(DateTime.UtcNow.AddDays(-days), ct);
            if (removed > 0)
                _logger.LogInformation("Trash purge removed {Count} note(s) older than {Days} days.", removed, days);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Trash purge failed.");
        }
    }
}
