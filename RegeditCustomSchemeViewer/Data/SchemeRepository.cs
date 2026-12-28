using Dapper;
using RegeditCustomSchemeViewer.Models;

namespace RegeditCustomSchemeViewer.Data;

public sealed class SchemeRepository(SqliteConnectionFactory connectionFactory)
{
    public async Task InitializeAsync()
    {
        await using var connection = connectionFactory.Create();
        await connection.OpenAsync();
        await connection.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS ManualSchemes (
                Scheme TEXT PRIMARY KEY COLLATE NOCASE,
                DisplayName TEXT NOT NULL,
                ExecutablePath TEXT NOT NULL,
                CreatedAt TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS HiddenSchemes (
                Scheme TEXT PRIMARY KEY COLLATE NOCASE
            );
            """);
    }

    public async Task<IReadOnlyList<RegisteredScheme>> GetManualAsync()
    {
        await using var connection = connectionFactory.Create();
        var rows = await connection.QueryAsync<RegisteredScheme>(
            "SELECT Scheme, DisplayName, ExecutablePath, 1 AS IsManual FROM ManualSchemes ORDER BY DisplayName;");
        return rows.ToList();
    }

    public async Task<HashSet<string>> GetHiddenAsync()
    {
        await using var connection = connectionFactory.Create();
        var rows = await connection.QueryAsync<string>("SELECT Scheme FROM HiddenSchemes;");
        return rows.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task AddManualAsync(string scheme, string displayName, string executablePath)
    {
        await using var connection = connectionFactory.Create();
        await connection.ExecuteAsync("""
            INSERT INTO ManualSchemes (Scheme, DisplayName, ExecutablePath, CreatedAt)
            VALUES (@Scheme, @DisplayName, @ExecutablePath, @CreatedAt)
            ON CONFLICT(Scheme) DO UPDATE SET
                DisplayName = excluded.DisplayName,
                ExecutablePath = excluded.ExecutablePath;
            """, new
        {
            Scheme = scheme,
            DisplayName = displayName,
            ExecutablePath = executablePath,
            CreatedAt = DateTimeOffset.UtcNow.ToString("O")
        });
        await connection.ExecuteAsync("DELETE FROM HiddenSchemes WHERE Scheme = @scheme;", new { scheme });
    }

    public async Task HideAsync(string scheme)
    {
        await using var connection = connectionFactory.Create();
        await connection.ExecuteAsync(
            "INSERT OR IGNORE INTO HiddenSchemes (Scheme) VALUES (@scheme);", new { scheme });
    }

    public async Task RemoveManualAsync(string scheme)
    {
        await using var connection = connectionFactory.Create();
        await connection.ExecuteAsync("DELETE FROM ManualSchemes WHERE Scheme = @scheme;", new { scheme });
    }
}
