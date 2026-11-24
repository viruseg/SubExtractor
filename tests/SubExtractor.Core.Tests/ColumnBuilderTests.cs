using SubExtractor.Core.Formatting;
using SubExtractor.Core.Models;

namespace SubExtractor.Core.Tests;

public class ColumnBuilderTests
{
    private static VideoItem Video(string path, params (string? Title, string? Language)[] tracks) =>
        new(path, ProbeStatus.Ok,
            tracks.Select((t, i) => new SubtitleTrack(path, i + 2, "subrip", t.Title, t.Language)).ToList(),
            null);

    [Fact]
    public void Build_collapses_same_pair_across_files_and_keeps_first_spelling()
    {
        var columns = ColumnBuilder.Build([
            Video("a.mkv", ("English", "eng")),
            Video("b.mkv", ("english", "ENG")),
        ]);

        var column = Assert.Single(columns);
        Assert.Equal("English", column.DisplayTitle);
        Assert.Equal("eng", column.DisplayLanguage);
        Assert.Equal("English (eng)", column.HeaderLabel);
    }

    [Fact]
    public void Build_orders_by_language_then_title()
    {
        var columns = ColumnBuilder.Build([
            Video("a.mkv", ("SDH", "eng"), ("Full", "rus"), ("Full", "eng")),
        ]);

        Assert.Equal(["Full (eng)", "SDH (eng)", "Full (rus)"], columns.Select(c => c.HeaderLabel));
    }

    [Fact]
    public void Build_treats_missing_language_and_literal_und_as_one_column()
    {
        var columns = ColumnBuilder.Build([
            Video("a.mkv", ("Full", null)),
            Video("b.mkv", ("full", "und")),
        ]);

        var column = Assert.Single(columns);
        Assert.Equal("Full (und)", column.HeaderLabel);
    }

    [Fact]
    public void Build_splits_duplicates_within_a_file_into_numbered_columns()
    {
        var columns = ColumnBuilder.Build([
            Video("a.mkv", ("Russian", "rus"), ("Russian", "rus")),
        ]);

        Assert.Equal(2, columns.Count);
        Assert.Equal(["Russian (rus)", "Russian 2 (rus)"], columns.Select(c => c.HeaderLabel));
        Assert.NotEqual(columns[0].Key, columns[1].Key);
    }

    [Fact]
    public void Build_keeps_occurrence_columns_for_files_missing_the_extra_track()
    {
        var columns = ColumnBuilder.Build([
            Video("a.mkv", ("Russian", "rus"), ("Russian", "rus")),
            Video("b.mkv", ("Russian", "rus")),
        ]);

        Assert.Equal(2, columns.Count);
        Assert.Equal(["Russian (rus)", "Russian 2 (rus)"], columns.Select(c => c.HeaderLabel));
    }

    [Fact]
    public void Build_numbers_untitled_duplicates_on_the_language_label()
    {
        var columns = ColumnBuilder.Build([
            Video("a.mkv", (null, "rus"), (null, "rus")),
        ]);

        Assert.Equal(2, columns.Count);
        Assert.Equal(["rus", "rus 2"], columns.Select(c => c.HeaderLabel));
    }

    [Fact]
    public void EnumerateTrackKeys_counts_occurrences_per_file()
    {
        var first = ColumnBuilder.EnumerateTrackKeys(
            Video("a.mkv", ("Russian", "rus"), ("English", "eng"), ("Russian", "rus"))).ToList();
        var second = ColumnBuilder.EnumerateTrackKeys(
            Video("b.mkv", ("Russian", "rus"))).ToList();

        var russianKey = TrackKey.Build("Russian", "rus");
        Assert.Equal(
            [
                TrackKey.BuildOccurrenceKey(russianKey, 0),
                TrackKey.BuildOccurrenceKey(TrackKey.Build("English", "eng"), 0),
                TrackKey.BuildOccurrenceKey(russianKey, 1),
            ],
            first.Select(entry => entry.ColumnKey));
        Assert.Equal([0, 1], first.Where(entry => entry.Track.Title == "Russian").Select(entry => entry.Occurrence));

        Assert.Equal(
            [TrackKey.BuildOccurrenceKey(russianKey, 0)],
            second.Select(entry => entry.ColumnKey));
    }
}
