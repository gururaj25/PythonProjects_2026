using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.IO;

namespace NotesApp.Infrastructure.Persistence.Resilience;

public class DatabaseResilienceService : IDatabaseResilienceService
{
    private readonly ApplicationDbContext _context;

    public DatabaseResilienceService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> CheckDatabaseExistenceAsync()
    {
        return await _context.Database.CanConnectAsync();
    }

    public async Task RestoreFromBackupAsync(string backupPath)
    {
        if (!File.Exists(backupPath))
            throw new FileNotFoundException("Backup file not found.", backupPath);

        // This is a simplified restore: it assumes the structure exists and just loads data.
        // A robust implementation would need to handle entity relationships and IDs.
        var json = await File.ReadAllTextAsync(backupPath);
        // Deserialization logic would go here depending on the backup format.
    }

    public async Task ExecuteRawSqlAsync(string scriptPath)
    {
        if (!File.Exists(scriptPath))
            throw new FileNotFoundException("SQL script not found.", scriptPath);

        var sql = await File.ReadAllTextAsync(scriptPath);
        await _context.Database.ExecuteSqlRawAsync(sql);
    }
}
