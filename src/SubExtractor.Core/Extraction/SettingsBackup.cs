using System.IO.Compression;

namespace SubExtractor.Core.Extraction;

public sealed class SettingsBackup
{
    private readonly SubtitleDatabase _database;

    public SettingsBackup(string dataDirectory)
    {
        _database = new SubtitleDatabase(dataDirectory);
    }

    public void Export(string zipFilePath)
    {
        using var stream = File.Create(zipFilePath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        var entry = archive.CreateEntry(SubtitleDatabase.DatabaseFileName, CompressionLevel.SmallestSize);
        using var entryStream = entry.Open();

        if (File.Exists(_database.DatabasePath))
        {
            _database.ReleasePooledConnections();
            using var databaseStream = File.OpenRead(_database.DatabasePath);
            databaseStream.CopyTo(entryStream);
        }
    }

    public void Import(string zipFilePath)
    {
        using var stream = File.OpenRead(zipFilePath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var entry = archive.Entries.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, SubtitleDatabase.DatabaseFileName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("The backup file does not contain the settings database.");

        var importingPath = _database.DatabasePath + ".importing";
        Directory.CreateDirectory(Path.GetDirectoryName(_database.DatabasePath)!);
        _database.ReleasePooledConnections();
        using (var entryStream = entry.Open())
        using (var target = File.Create(importingPath))
        {
            entryStream.CopyTo(target);
        }

        File.Move(importingPath, _database.DatabasePath, overwrite: true);
        DeleteSidecar("-wal");
        DeleteSidecar("-shm");
    }

    private void DeleteSidecar(string suffix)
    {
        var path = _database.DatabasePath + suffix;
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
