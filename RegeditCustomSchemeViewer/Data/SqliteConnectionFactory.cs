using Microsoft.Data.Sqlite;

namespace RegeditCustomSchemeViewer.Data;

public sealed class SqliteConnectionFactory(string databasePath)
{
    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        ForeignKeys = true
    }.ToString();

    public SqliteConnection Create() => new(_connectionString);
}
