using Microsoft.Data.Sqlite;

namespace SubExtractor.Core.Extraction;

internal sealed class SubtitleDatabase
{
    internal const string DatabaseFileName = "data.db";

    private const string CreateSchemaSql =
        """
        CREATE TABLE IF NOT EXISTS subtitle_shifts (
            path_key TEXT PRIMARY KEY,
            path TEXT NOT NULL,
            ticks INTEGER NOT NULL
        );
        CREATE TABLE IF NOT EXISTS subtitle_text_removals (
            path_key TEXT PRIMARY KEY,
            path TEXT NOT NULL,
            rules TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS subtitle_global_text_removals (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            rules TEXT NOT NULL
        )
        """;

    private readonly string _databasePath;

    internal string DatabasePath => _databasePath;

    internal void ReleasePooledConnections() => SqliteConnection.ClearAllPools();

    public SubtitleDatabase(string dataDirectory)
    {
        _databasePath = Path.Combine(dataDirectory, DatabaseFileName);
    }

    public SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);

        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = _databasePath }.ToString());
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = CreateSchemaSql;
        command.ExecuteNonQuery();

        return connection;
    }

    public static string BuildKey(string folder)
    {
        var fullPath = Path.GetFullPath(folder);
        var rootLength = Path.GetPathRoot(fullPath)?.Length ?? 0;
        var withoutTrailingSeparator = fullPath.Length > rootLength
            ? fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : fullPath;

        return withoutTrailingSeparator.ToUpperInvariant();
    }
}
