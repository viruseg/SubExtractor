using System.Text.RegularExpressions;
using SubExtractor.Core.Extraction;
using SubExtractor.Core.Tests.TestHelpers;

namespace SubExtractor.Core.Tests;

public sealed class TextRemovalSettingsTests
{
    private static TextRule Text(string pattern) =>
        new(
            true,
            new TextRuleCondition(pattern, false, false, RegexOptions.None),
            TextRuleAction.ReplaceText,
            "",
            null);

    [Fact]
    public void New_settings_load_global_rules()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        TextRule[] rules = [Text("Global rule"), Text("watermark")];
        new SubtitleTextStore(dataDirectory).SetGlobalRules(rules);

        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));

        Assert.Equal(rules, settings.GlobalRules);
    }

    [Fact]
    public void SelectFolder_loads_that_folder_rules()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var first = Path.Combine(temp.Path, "First");
        var second = Path.Combine(temp.Path, "Second");
        var store = new SubtitleTextStore(dataDirectory);
        store.SetFolderRules(first, [Text("First rule")]);
        store.SetFolderRules(second, [Text("Second rule")]);
        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));

        settings.SelectFolder(first);

        Assert.Equal(first, settings.Folder);
        Assert.Equal([Text("First rule")], settings.FolderRules);

        settings.SelectFolder(second);

        Assert.Equal([Text("Second rule")], settings.FolderRules);

        settings.SelectFolder(null);

        Assert.Null(settings.Folder);
        Assert.Empty(settings.FolderRules);
    }

    [Fact]
    public void SelectFolder_raises_changed()
    {
        using var temp = new TempDirectory();
        var settings = new TextRemovalSettings(
            new SubtitleTextStore(Path.Combine(temp.Path, "Data")));
        var changes = 0;
        settings.Changed += (_, _) => changes++;

        settings.SelectFolder(Path.Combine(temp.Path, "Films"));

        Assert.Equal(1, changes);
    }

    [Fact]
    public void Effective_rules_combine_folder_and_global_rules()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var store = new SubtitleTextStore(dataDirectory);
        store.SetFolderRules(folder, [Text("Folder rule")]);
        store.SetGlobalRules([Text("Global rule")]);
        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));

        settings.SelectFolder(folder);

        Assert.Equal([Text("Folder rule"), Text("Global rule")], settings.EffectiveRules);
    }

    [Fact]
    public void UpdateFolderRules_is_not_persisted_before_save()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));
        settings.SelectFolder(folder);

        settings.UpdateFolderRules([Text("New rule")]);

        Assert.Empty(new SubtitleTextStore(dataDirectory).GetFolderRules(folder));
    }

    [Fact]
    public void UpdateGlobalRules_is_not_persisted_before_save()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));

        settings.UpdateGlobalRules([Text("New rule")]);

        Assert.Empty(new SubtitleTextStore(dataDirectory).GetGlobalRules());
    }

    [Fact]
    public void Save_persists_folder_and_global_rules()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));
        settings.SelectFolder(folder);
        settings.UpdateFolderRules([Text("Folder rule")]);
        settings.UpdateGlobalRules([Text("Global rule")]);

        settings.Save();

        Assert.Equal(
            [Text("Folder rule")],
            new SubtitleTextStore(dataDirectory).GetFolderRules(folder));
        Assert.Equal(
            [Text("Global rule")],
            new SubtitleTextStore(dataDirectory).GetGlobalRules());
    }

    [Fact]
    public void Switching_folders_saves_unsaved_folder_rules()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var first = Path.Combine(temp.Path, "First");
        var second = Path.Combine(temp.Path, "Second");
        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));
        settings.SelectFolder(first);
        settings.UpdateFolderRules([Text("Edited rule")]);

        settings.SelectFolder(second);

        Assert.Equal(
            [Text("Edited rule")],
            new SubtitleTextStore(dataDirectory).GetFolderRules(first));
    }

    [Fact]
    public void Clearing_rules_persists_an_empty_list()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var store = new SubtitleTextStore(dataDirectory);
        store.SetFolderRules(folder, [Text("Old rule")]);
        store.SetGlobalRules([Text("Old global")]);
        var settings = new TextRemovalSettings(new SubtitleTextStore(dataDirectory));
        settings.SelectFolder(folder);
        settings.UpdateFolderRules([]);
        settings.UpdateGlobalRules([]);

        settings.Save();

        Assert.Empty(new SubtitleTextStore(dataDirectory).GetFolderRules(folder));
        Assert.Empty(new SubtitleTextStore(dataDirectory).GetGlobalRules());
    }

    [Fact]
    public void Updating_folder_rules_without_a_folder_is_ignored()
    {
        using var temp = new TempDirectory();
        var settings = new TextRemovalSettings(
            new SubtitleTextStore(Path.Combine(temp.Path, "Data")));

        settings.UpdateFolderRules([Text("Rule")]);

        Assert.Empty(settings.FolderRules);
        Assert.Empty(settings.EffectiveRules);
    }

    [Fact]
    public void Update_raises_changed()
    {
        using var temp = new TempDirectory();
        var settings = new TextRemovalSettings(
            new SubtitleTextStore(Path.Combine(temp.Path, "Data")));
        var changes = 0;
        settings.Changed += (_, _) => changes++;

        settings.UpdateGlobalRules([Text("Rule")]);

        Assert.Equal(1, changes);
    }

    [Fact]
    public void Reload_discards_unsaved_edits_and_restores_store_values()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var store = new SubtitleTextStore(dataDirectory);
        store.SetFolderRules(folder, [Text("Saved rule")]);
        TextRule[] globals = [Text("Saved global")];
        store.SetGlobalRules(globals);
        var settings = new TextRemovalSettings(store);
        settings.SelectFolder(folder);
        settings.UpdateFolderRules([Text("Unsaved rule")]);
        settings.UpdateGlobalRules([Text("Unsaved global")]);

        settings.Reload();

        Assert.Equal([Text("Saved rule")], settings.FolderRules);
        Assert.Equal(globals, settings.GlobalRules);
    }

    [Fact]
    public void Reload_raises_changed()
    {
        using var temp = new TempDirectory();
        var settings = new TextRemovalSettings(
            new SubtitleTextStore(Path.Combine(temp.Path, "Data")));
        var changes = 0;
        settings.Changed += (_, _) => changes++;

        settings.Reload();

        Assert.Equal(1, changes);
    }
}
