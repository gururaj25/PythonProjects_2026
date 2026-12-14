namespace NotesApp.Infrastructure.Persistence.Resilience;

public interface IDatabaseResilienceService
{
    Task<bool> CheckDatabaseExistenceAsync();
    Task RestoreFromBackupAsync(string backupPath);
    Task ExecuteRawSqlAsync(string scriptPath);
}
