using SubExtractor.Core.Extraction;

namespace SubExtractor.Core.Tests.TestHelpers;

public sealed class RecordingTextRuleSink : ITextRuleSink
{
    public List<string> Events { get; } = [];

    public void FileStarted(string path) => Events.Add($"FileStarted:{path}");

    public void LineReplaced(string? cueStart, string before, string after) =>
        Events.Add($"LineReplaced:[{cueStart ?? "-"}]{before}|{after}");

    public void LineDeleted(string? cueStart, string line) =>
        Events.Add($"LineDeleted:[{cueStart ?? "-"}]{line}");

    public void FileFinished(bool changed) => Events.Add($"FileFinished:{changed}");

    public void FileFailed() => Events.Add("FileFailed");
}
