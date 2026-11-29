using Microsoft.UI.Dispatching;
using SubExtractor.Core.Extraction;

namespace SubExtractor.Services;

public sealed class ReplacementLogSink(LogChannel channel, DispatcherQueue dispatcher) : ITextRuleSink
{
    public void FileStarted(string path) =>
        Post(() =>
        {
            channel.AddSeparator();
            channel.Add(NameOf(path));
        });

    public void LineReplaced(string? cueStart, string before, string after) =>
        Post(() => channel.Add(Format(cueStart, $"\"{before}\" → \"{after}\"")));

    public void LineDeleted(string? cueStart, string line) =>
        Post(() => channel.Add(Format(cueStart, $"deleted: \"{line}\"")));

    public void FileFinished(bool changed) =>
        Post(() =>
        {
            if (!changed)
            {
                channel.Add("no changes");
            }
        });

    public void FileFailed() =>
        Post(() => channel.Add("failed — changes not saved", isError: true));

    private void Post(Action action) => dispatcher.TryEnqueue(() => action());

    private static string Format(string? cueStart, string message) =>
        cueStart is null ? message : $"[{cueStart}]   {message}";

    private static string NameOf(string filePath) =>
        Path.GetFileName(filePath) is { Length: > 0 } name ? name : filePath;
}
