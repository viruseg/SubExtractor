using System.IO.Compression;
using SubExtractor.Core.Extraction;
using SubExtractor.Core.Tests.TestHelpers;

namespace SubExtractor.Core.Tests;

public sealed class SettingsBackupTests
{
    [Fact]
    public void Importing_an_export_restores_the_saved_settings()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var backupPath = Path.Combine(temp.Path, "backup.zip");
        new SubtitleShiftStore(dataDirectory).Set(folder, TimeSpan.FromSeconds(3));
        new SettingsBackup(dataDirectory).Export(backupPath);

        Directory.Delete(dataDirectory, recursive: true);
        new SettingsBackup(dataDirectory).Import(backupPath);

        Assert.Equal(TimeSpan.FromSeconds(3), new SubtitleShiftStore(dataDirectory).Get(folder));
    }

    [Fact]
    public void Importing_a_backup_without_the_database_fails_without_touching_the_settings()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var badBackupPath = Path.Combine(temp.Path, "bad.zip");
        using (var stream = File.Create(badBackupPath))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("readme.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("not a database");
        }
        new SubtitleShiftStore(dataDirectory).Set(folder, TimeSpan.FromSeconds(4));

        Assert.Throws<InvalidOperationException>(
            () => new SettingsBackup(dataDirectory).Import(badBackupPath));

        Assert.Equal(TimeSpan.FromSeconds(4), new SubtitleShiftStore(dataDirectory).Get(folder));
    }

    [Fact]
    public void Importing_an_empty_backup_resets_the_settings()
    {
        using var temp = new TempDirectory();
        var folder = Path.Combine(temp.Path, "Films");
        var backupPath = Path.Combine(temp.Path, "empty.zip");
        new SettingsBackup(Path.Combine(temp.Path, "Fresh")).Export(backupPath);
        var dataDirectory = Path.Combine(temp.Path, "Data");
        new SubtitleShiftStore(dataDirectory).Set(folder, TimeSpan.FromSeconds(5));

        new SettingsBackup(dataDirectory).Import(backupPath);

        Assert.Equal(TimeSpan.Zero, new SubtitleShiftStore(dataDirectory).Get(folder));
    }

    [Fact]
    public void A_store_keeps_working_after_import_replaces_the_database()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var backupPath = Path.Combine(temp.Path, "empty.zip");
        new SettingsBackup(Path.Combine(temp.Path, "Fresh")).Export(backupPath);
        var store = new SubtitleShiftStore(dataDirectory);
        store.Set(folder, TimeSpan.FromSeconds(6));

        new SettingsBackup(dataDirectory).Import(backupPath);
        store.Set(folder, TimeSpan.FromSeconds(7));

        Assert.Equal(TimeSpan.FromSeconds(7), store.Get(folder));
    }
}
