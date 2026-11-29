using SubExtractor.Core.Models;
using SubExtractor.Core.Processing;

namespace SubExtractor.Core.Extraction;

public sealed class ExtractionService
{
    private readonly IProcessRunner _processRunner;
    private readonly string _ffmpegPath;

    public ExtractionService(IProcessRunner processRunner, string ffmpegPath)
    {
        _processRunner = processRunner;
        _ffmpegPath = ffmpegPath;
    }

    public Task<ExtractionSummary> ExtractAsync(
        IReadOnlyList<OutputPlan> plans,
        TimeSpan subtitleTimeShift,
        IExtractionProgressSink progress,
        CancellationToken cancellationToken) =>
        ExtractAsync(plans, subtitleTimeShift, [], progress, cancellationToken);

    public async Task<ExtractionSummary> ExtractAsync(
        IReadOnlyList<OutputPlan> plans,
        TimeSpan subtitleTimeShift,
        IReadOnlyList<TextRule> textRemovalRules,
        IExtractionProgressSink progress,
        CancellationToken cancellationToken,
        ITextRuleSink? textRuleSink = null)
    {
        var totalOverall = plans.Count;
        var completedOverall = 0;
        var succeeded = 0;
        var failed = 0;

        foreach (var file in plans.GroupBy(plan => plan.Track.VideoPath))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var totalInFile = file.Count();
            var completedInFile = 0;
            progress.FileStarted(file.Key, completedOverall, totalOverall);

            foreach (var plan in file)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Action<double>? onProgress = plan.Track.VideoDuration is { Ticks: > 0 }
                    ? fraction => progress.TrackProgress(
                        file.Key, completedInFile, totalInFile, fraction,
                        completedOverall, totalOverall)
                    : null;

                var error = await ExtractTrackAsync(
                        plan, subtitleTimeShift, textRemovalRules, onProgress,
                        cancellationToken, textRuleSink)
                    .ConfigureAwait(false);
                completedInFile++;
                completedOverall++;

                if (error is null)
                {
                    succeeded++;
                    progress.TrackFinished(
                        file.Key, completedInFile, totalInFile, completedOverall, totalOverall);
                }
                else
                {
                    failed++;
                    progress.TrackFailed(
                        file.Key, completedInFile, totalInFile, completedOverall, totalOverall, error);
                }
            }

            progress.FileFinished(file.Key);
        }

        return new ExtractionSummary(succeeded, failed);
    }

    private async Task<string?> ExtractTrackAsync(
        OutputPlan plan,
        TimeSpan subtitleTimeShift,
        IReadOnlyList<TextRule> textRemovalRules,
        Action<double>? onProgress,
        CancellationToken cancellationToken,
        ITextRuleSink? textRuleSink)
    {
        var tempPath = plan.FinalPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var rulesReported = false;

        try
        {
            var duration = plan.Track.VideoDuration;
            var lastFraction = -1.0;
            Action<string>? onLine = onProgress is null || duration is not { Ticks: > 0 } trackDuration
                ? null
                : line =>
                {
                    if (!FfmpegProgressParser.TryParsePosition(line, out var position))
                    {
                        return;
                    }

                    var fraction = Math.Clamp(
                        position.Ticks / (double)trackDuration.Ticks, 0, 1);
                    if (fraction > lastFraction)
                    {
                        lastFraction = fraction;
                        onProgress(fraction);
                    }
                };

            var result = await _processRunner
                .RunAsync(
                    _ffmpegPath, BuildArguments(plan, tempPath), onLine, cancellationToken)
                .ConfigureAwait(false);

            if (result.ExitCode != 0)
            {
                DeleteTemp(tempPath);
                return $"ffmpeg failed with exit code {result.ExitCode}: {result.StandardError.Trim()}";
            }

            if (!File.Exists(tempPath))
            {
                return $"ffmpeg did not produce an output file for '{plan.FinalPath}'.";
            }

            if (plan.Extension.Equals(".srt", StringComparison.OrdinalIgnoreCase))
            {
                if (subtitleTimeShift != TimeSpan.Zero)
                {
                    SrtTimeShifter.ShiftFile(tempPath, subtitleTimeShift);
                }

                if (textRemovalRules.Count > 0)
                {
                    rulesReported = true;
                    SrtTextRules.ApplyFile(tempPath, textRemovalRules, textRuleSink, displayPath: plan.FinalPath);
                }
            }

            File.Move(tempPath, plan.FinalPath, overwrite: true);
            return null;
        }
        catch (OperationCanceledException)
        {
            DeleteTemp(tempPath);
            throw;
        }
        catch (Exception ex)
        {
            if (rulesReported)
            {
                textRuleSink?.FileFailed();
            }

            DeleteTemp(tempPath);
            return $"Could not write '{plan.FinalPath}': {ex.Message}";
        }
    }

    private static IReadOnlyList<string> BuildArguments(OutputPlan plan, string tempPath) =>
    [
        "-nostdin",
        "-hide_banner",
        "-loglevel", "error",
        "-progress", "pipe:1",
        "-nostats",
        "-y",
        "-i", plan.Track.VideoPath,
        "-map", $"0:{plan.Track.StreamIndex}",
        "-c:s", plan.Mode == SubtitleWriteMode.Copy ? "copy" : "srt",
        "-f", plan.FfmpegFormat,
        tempPath,
    ];

    private static void DeleteTemp(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
        }
    }
}
