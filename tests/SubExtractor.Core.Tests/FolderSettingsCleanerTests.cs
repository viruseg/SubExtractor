using System.Text.RegularExpressions;
using SubExtractor.Core.Extraction;
using SubExtractor.Core.Tests.TestHelpers;

namespace SubExtractor.Core.Tests;

public sealed class FolderSettingsCleanerTests
{
    private static TextRule Text(string pattern) =>
        new(
            true,
            new TextRuleCondition(pattern, false, false, RegexOptions.None),
            TextRuleAction.ReplaceText,
            "",
            null);

    [Fact]
    public void Settings_for_missing_folders_are_deleted_and_existing_ones_kept()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var existing = Path.Combine(temp.Path, "Real");
        Directory.CreateDirectory(existing);
        var missing = Path.Combine(temp.Path, "Ghost");
        var shifts = new SubtitleShiftStore(dataDirectory);
        var texts = new SubtitleTextStore(dataDirectory);
        shifts.Set(existing, TimeSpan.FromSeconds(1));
        shifts.Set(missing, TimeSpan.FromSeconds(2));
        texts.SetFolderRules(existing, [Text("Rule")]);
        texts.SetFolderRules(missing, [Text("Rule")]);
        var cleaner = new FolderSettingsCleaner(shifts, texts);

        var deleted = cleaner.DeleteMissing();

        Assert.Equal(1, deleted);
        Assert.Equal(TimeSpan.Zero, shifts.Get(missing));
        Assert.Empty(texts.GetFolderRules(missing));
        Assert.Equal(TimeSpan.FromSeconds(1), shifts.Get(existing));
        Assert.NotEmpty(texts.GetFolderRules(existing));
    }

    [Fact]
    public void A_folder_saved_with_different_path_casing_is_deleted_once()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var missing = Path.Combine(temp.Path, "Ghost");
        var shifts = new SubtitleShiftStore(dataDirectory);
        var texts = new SubtitleTextStore(dataDirectory);
        shifts.Set(missing, TimeSpan.FromSeconds(1));
        texts.SetFolderRules(missing.ToUpperInvariant(), [Text("Rule")]);
        var cleaner = new FolderSettingsCleaner(shifts, texts);

        var deleted = cleaner.DeleteMissing();

        Assert.Equal(1, deleted);
        Assert.Equal(TimeSpan.Zero, shifts.Get(missing));
        Assert.Empty(texts.GetFolderRules(missing));
    }

    [Fact]
    public void A_folder_saved_in_only_one_table_still_gets_deleted_from_both()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var missing = Path.Combine(temp.Path, "Ghost");
        var shifts = new SubtitleShiftStore(dataDirectory);
        var texts = new SubtitleTextStore(dataDirectory);
        shifts.Set(missing, TimeSpan.FromSeconds(1));
        var cleaner = new FolderSettingsCleaner(shifts, texts);

        var deleted = cleaner.DeleteMissing();

        Assert.Equal(1, deleted);
        Assert.Empty(shifts.GetFolders());
        Assert.Empty(texts.GetFolders());
    }
}
