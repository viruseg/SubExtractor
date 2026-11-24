using SubExtractor.Core.Models;

namespace SubExtractor.Core.Formatting;

public static class ColumnBuilder
{
    public static IReadOnlyList<ColumnDefinition> Build(IEnumerable<VideoItem> videos)
    {
        var columns = new Dictionary<string, ColumnDefinition>(StringComparer.Ordinal);

        foreach (var video in videos)
        {
            foreach (var (track, columnKey, occurrence) in EnumerateTrackKeys(video))
            {
                columns.TryAdd(columnKey, CreateDefinition(columnKey, track, occurrence));
            }
        }

        return columns.Values
            .OrderBy(column => column.DisplayLanguage, StringComparer.OrdinalIgnoreCase)
            .ThenBy(column => column.DisplayTitle, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IEnumerable<(SubtitleTrack Track, string ColumnKey, int Occurrence)> EnumerateTrackKeys(VideoItem video)
    {
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var track in video.Tracks)
        {
            var baseKey = TrackKey.Build(track.Title, track.Language);
            var occurrence = occurrences.TryGetValue(baseKey, out var count) ? count : 0;
            occurrences[baseKey] = occurrence + 1;

            yield return (track, TrackKey.BuildOccurrenceKey(baseKey, occurrence), occurrence);
        }
    }

    private static ColumnDefinition CreateDefinition(string columnKey, SubtitleTrack track, int occurrence)
    {
        var title = track.Title?.Trim() ?? string.Empty;
        var language = string.IsNullOrWhiteSpace(track.Language) ? "und" : track.Language.Trim();

        if (occurrence > 0)
        {
            if (title.Length > 0)
            {
                title = $"{title} {occurrence + 1}";
            }
            else
            {
                language = $"{language} {occurrence + 1}";
            }
        }

        return new ColumnDefinition(columnKey, title, language);
    }
}
