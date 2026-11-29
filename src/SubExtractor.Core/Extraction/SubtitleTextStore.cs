namespace SubExtractor.Core.Extraction;

public sealed class SubtitleTextStore
{
    private readonly SubtitleDatabase _database;

    public SubtitleTextStore(string dataDirectory)
    {
        _database = new SubtitleDatabase(dataDirectory);
    }

    public IReadOnlyList<string> GetFolders()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT path FROM subtitle_text_removals ORDER BY path";
        using var reader = command.ExecuteReader();

        var folders = new List<string>();
        while (reader.Read())
        {
            folders.Add(reader.GetString(0));
        }

        return folders;
    }

    public void DeleteFolder(string folder)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM subtitle_text_removals WHERE path_key = $key";
        command.Parameters.AddWithValue("$key", SubtitleDatabase.BuildKey(folder));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<TextRule> GetFolderRules(string folder)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT rules FROM subtitle_text_removals WHERE path_key = $key";
        command.Parameters.AddWithValue("$key", SubtitleDatabase.BuildKey(folder));

        return command.ExecuteScalar() is string rules ? TextRuleJson.Deserialize(rules) : [];
    }

    public void SetFolderRules(string folder, IReadOnlyList<TextRule> rules)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.Parameters.AddWithValue("$key", SubtitleDatabase.BuildKey(folder));

        if (rules.Count == 0)
        {
            command.CommandText = "DELETE FROM subtitle_text_removals WHERE path_key = $key";
        }
        else
        {
            command.CommandText =
                """
                INSERT INTO subtitle_text_removals (path_key, path, rules)
                VALUES ($key, $path, $rules)
                ON CONFLICT(path_key) DO UPDATE SET
                    path = excluded.path,
                    rules = excluded.rules
                """;
            command.Parameters.AddWithValue("$path", Path.GetFullPath(folder));
            command.Parameters.AddWithValue("$rules", TextRuleJson.Serialize(rules));
        }

        command.ExecuteNonQuery();
    }

    public IReadOnlyList<TextRule> GetGlobalRules()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT rules FROM subtitle_global_text_removals WHERE id = 1";

        return command.ExecuteScalar() is string rules ? TextRuleJson.Deserialize(rules) : [];
    }

    public void SetGlobalRules(IReadOnlyList<TextRule> rules)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();

        if (rules.Count == 0)
        {
            command.CommandText = "DELETE FROM subtitle_global_text_removals WHERE id = 1";
        }
        else
        {
            command.CommandText =
                """
                INSERT INTO subtitle_global_text_removals (id, rules)
                VALUES (1, $rules)
                ON CONFLICT(id) DO UPDATE SET rules = excluded.rules
                """;
            command.Parameters.AddWithValue("$rules", TextRuleJson.Serialize(rules));
        }

        command.ExecuteNonQuery();
    }
}
