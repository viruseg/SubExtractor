using Microsoft.Data.Sqlite;
using SubExtractor.Core.Extraction;
using SubExtractor.Core.Tests.TestHelpers;

namespace SubExtractor.Core.Tests;

public sealed class SubtitleTextStoreTests
{
    private static TextRule Text(string pattern) =>
        new(
            true,
            new TextRuleCondition(pattern, false, false, System.Text.RegularExpressions.RegexOptions.None),
            TextRuleAction.ReplaceText,
            "",
            null);

    [Fact]
    public void Saved_folder_rules_survive_a_new_store_instance()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        TextRule[] rules = [Text("@ субтитров"), Text("#ad"), Text("Full line")];

        new SubtitleTextStore(dataDirectory).SetFolderRules(folder, rules);

        Assert.Equal(rules, new SubtitleTextStore(dataDirectory).GetFolderRules(folder));
    }

    [Fact]
    public void Unknown_folder_has_no_rules()
    {
        using var temp = new TempDirectory();
        var store = new SubtitleTextStore(Path.Combine(temp.Path, "Data"));

        Assert.Empty(store.GetFolderRules(Path.Combine(temp.Path, "Films")));
    }

    [Fact]
    public void Empty_folder_rules_remove_the_saved_entry()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var store = new SubtitleTextStore(dataDirectory);

        store.SetFolderRules(folder, [Text("Ad")]);
        store.SetFolderRules(folder, []);

        Assert.Empty(new SubtitleTextStore(dataDirectory).GetFolderRules(folder));
    }

    [Theory]
    [InlineData(@"Films")]
    [InlineData(@"FILMS")]
    [InlineData(@"Films\")]
    public void Folder_spelling_does_not_create_a_second_entry(string spelling)
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        TextRule[] rules = [Text("Ad")];

        new SubtitleTextStore(dataDirectory).SetFolderRules(folder, rules);

        Assert.Equal(
            rules,
            new SubtitleTextStore(dataDirectory).GetFolderRules(Path.Combine(temp.Path, spelling)));
    }

    [Fact]
    public void Folders_keep_independent_rules()
    {
        using var temp = new TempDirectory();
        var store = new SubtitleTextStore(Path.Combine(temp.Path, "Data"));
        var first = Path.Combine(temp.Path, "First");
        var second = Path.Combine(temp.Path, "Second");

        store.SetFolderRules(first, [Text("First rule")]);
        store.SetFolderRules(second, [Text("Second rule")]);

        Assert.Equal([Text("First rule")], store.GetFolderRules(first));
        Assert.Equal([Text("Second rule")], store.GetFolderRules(second));
    }

    [Fact]
    public void Saved_global_rules_survive_a_new_store_instance()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        TextRule[] rules = [Text("Global ad"), Text("watermark"), Text("literal hash")];

        new SubtitleTextStore(dataDirectory).SetGlobalRules(rules);

        Assert.Equal(rules, new SubtitleTextStore(dataDirectory).GetGlobalRules());
    }

    [Fact]
    public void Empty_global_rules_remove_the_saved_entry()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var store = new SubtitleTextStore(dataDirectory);

        store.SetGlobalRules([Text("Ad")]);
        store.SetGlobalRules([]);

        Assert.Empty(new SubtitleTextStore(dataDirectory).GetGlobalRules());
    }

    [Fact]
    public void Folder_and_global_rules_are_independent()
    {
        using var temp = new TempDirectory();
        var store = new SubtitleTextStore(Path.Combine(temp.Path, "Data"));
        var folder = Path.Combine(temp.Path, "Films");

        store.SetFolderRules(folder, [Text("Folder rule")]);
        store.SetGlobalRules([Text("Global rule")]);
        store.SetFolderRules(folder, []);

        Assert.Equal([Text("Global rule")], store.GetGlobalRules());

        store.SetFolderRules(folder, [Text("Folder rule")]);
        store.SetGlobalRules([]);

        Assert.Equal([Text("Folder rule")], store.GetFolderRules(folder));
    }

    [Fact]
    public void Non_json_rules_value_yields_no_rules()
    {
        using var temp = new TempDirectory();
        var dataDirectory = Path.Combine(temp.Path, "Data");
        var folder = Path.Combine(temp.Path, "Films");
        var store = new SubtitleTextStore(dataDirectory);
        store.SetFolderRules(folder, [Text("Ad")]);

        using (var connection = new SqliteConnection(
                   new SqliteConnectionStringBuilder
                   {
                       DataSource = Path.Combine(dataDirectory, "subtitle-shifts.db"),
                   }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE subtitle_text_removals SET rules = 'not json'";
            command.ExecuteNonQuery();
        }

        Assert.Empty(new SubtitleTextStore(dataDirectory).GetFolderRules(folder));
    }
}
