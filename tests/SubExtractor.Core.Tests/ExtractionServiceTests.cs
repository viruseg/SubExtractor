using SubExtractor.Core.Extraction;
using SubExtractor.Core.Models;
using SubExtractor.Core.Processing;
using SubExtractor.Core.Tests.TestHelpers;

namespace SubExtractor.Core.Tests;

public class ExtractionServiceTests
{
    private static TextRule TextRule(string pattern) =>
        new(
            true,
            new TextRuleCondition(pattern, false, false, System.Text.RegularExpressions.RegexOptions.None),
            TextRuleAction.ReplaceText,
            "",
            null);

    [Fact]
    public async Task Extract_moves_temp_to_final_and_removes_temp()
    {
        using var temp = new TempDirectory();
        var video = Path.Combine(temp.Path, "Movie.mkv");
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        var plan = new OutputPlan(
            new SubtitleTrack(video, 2, "subrip", "Full", "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, false);
        var runner = new WritingProcessRunner("SUB");

        var summary = await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, new RecordingExtractionSink(), CancellationToken.None);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal("SUB", File.ReadAllText(final));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
        Assert.Contains("copy", runner.Calls[0]);
    }

    [Fact]
    public async Task Extract_overwrites_existing_file_after_success()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        File.WriteAllText(final, "OLD");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, true);

        await new ExtractionService(new WritingProcessRunner("NEW"), "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, new RecordingExtractionSink(), CancellationToken.None);

        Assert.Equal("NEW", File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_failure_keeps_old_file_and_cleans_temp()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        File.WriteAllText(final, "OLD");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, true);
        var sink = new RecordingExtractionSink();

        var summary = await new ExtractionService(new WritingProcessRunner("NEW", 1), "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, sink, CancellationToken.None);

        Assert.Equal(1, summary.Failed);
        Assert.Equal("OLD", File.ReadAllText(final));
        Assert.Single(sink.Failures);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    [Fact]
    public async Task Extract_uses_srt_encoding_for_mov_text()
    {
        using var temp = new TempDirectory();
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mp4"), 2, "mov_text", null, "eng"),
            Path.Combine(temp.Path, "Movie.eng.srt"), ".srt", "srt", SubtitleWriteMode.EncodeSrt, false);
        var runner = new WritingProcessRunner("SUB");

        await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, new RecordingExtractionSink(), CancellationToken.None);

        Assert.Contains("srt", runner.Calls[0]);
        Assert.DoesNotContain("copy", runner.Calls[0]);
    }

    [Fact]
    public async Task Extract_locked_target_is_a_failure_and_keeps_old_file()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        File.WriteAllText(final, "OLD");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, true);
        var sink = new RecordingExtractionSink();

        using (var locked = new FileStream(final, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var summary = await new ExtractionService(new WritingProcessRunner("NEW"), "ffmpeg.exe")
                .ExtractAsync([plan], TimeSpan.Zero, sink, CancellationToken.None);

            Assert.Equal(1, summary.Failed);
            Assert.Single(sink.Failures);
            Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
        }

        Assert.Equal("OLD", File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_cancellation_keeps_completed_outputs_and_cleans_current_temp()
    {
        using var temp = new TempDirectory();
        var video = Path.Combine(temp.Path, "Movie.mkv");
        var firstFinal = Path.Combine(temp.Path, "Movie.eng.srt");
        var secondFinal = Path.Combine(temp.Path, "Movie.rus.srt");
        File.WriteAllText(secondFinal, "OLD");
        var plans = new[]
        {
            new OutputPlan(new SubtitleTrack(video, 2, "subrip", null, "eng"),
                firstFinal, ".srt", "srt", SubtitleWriteMode.Copy, false),
            new OutputPlan(new SubtitleTrack(video, 3, "subrip", null, "rus"),
                secondFinal, ".srt", "srt", SubtitleWriteMode.Copy, true),
        };
        var runner = new SucceedThenCancelRunner();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new ExtractionService(runner, "ffmpeg.exe")
                .ExtractAsync(plans, TimeSpan.Zero, new RecordingExtractionSink(), CancellationToken.None));

        Assert.Equal("OK", File.ReadAllText(firstFinal));
        Assert.Equal("OLD", File.ReadAllText(secondFinal));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    [Fact]
    public async Task Extract_reports_per_file_and_overall_progress()
    {
        using var temp = new TempDirectory();
        var video = Path.Combine(temp.Path, "Movie.mkv");
        var plans = new[]
        {
            new OutputPlan(new SubtitleTrack(video, 2, "subrip", null, "eng"),
                Path.Combine(temp.Path, "Movie.eng.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false),
            new OutputPlan(new SubtitleTrack(video, 3, "subrip", null, "rus"),
                Path.Combine(temp.Path, "Movie.rus.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false),
        };
        var sink = new RecordingExtractionSink();

        await new ExtractionService(new WritingProcessRunner("SUB"), "ffmpeg.exe")
            .ExtractAsync(plans, TimeSpan.Zero, sink, CancellationToken.None);

        Assert.Equal([(1, 2, 1, 2), (2, 2, 2, 2)], sink.FinishedTrackProgress);
    }

    [Fact]
    public async Task Extract_continues_with_next_file_after_a_failure()
    {
        using var temp = new TempDirectory();
        var firstVideo = Path.Combine(temp.Path, "First.mkv");
        var secondVideo = Path.Combine(temp.Path, "Second.mkv");
        var firstFinal = Path.Combine(temp.Path, "First.eng.srt");
        var secondFinal = Path.Combine(temp.Path, "Second.rus.srt");
        var plans = new[]
        {
            new OutputPlan(new SubtitleTrack(firstVideo, 2, "subrip", null, "eng"),
                firstFinal, ".srt", "srt", SubtitleWriteMode.Copy, false),
            new OutputPlan(new SubtitleTrack(secondVideo, 3, "subrip", null, "rus"),
                secondFinal, ".srt", "srt", SubtitleWriteMode.Copy, false),
        };
        var sink = new RecordingExtractionSink();

        var summary = await new ExtractionService(new FailThenSucceedRunner(), "ffmpeg.exe")
            .ExtractAsync(plans, TimeSpan.Zero, sink, CancellationToken.None);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal(1, summary.Failed);
        Assert.False(File.Exists(firstFinal));
        Assert.Equal("OK", File.ReadAllText(secondFinal));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
        Assert.Contains("boom", Assert.Single(sink.Failures));
        Assert.Equal(
            [
                "FileStarted:First.mkv:0/2",
                "TrackFailed:First.mkv:1/1:1/2",
                "FileFinished:First.mkv",
                "FileStarted:Second.mkv:1/2",
                "TrackFinished:Second.mkv:1/1:2/2",
                "FileFinished:Second.mkv",
            ],
            sink.Events);
    }

    [Fact]
    public async Task Extract_applies_time_shift_to_srt()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, false);
        var runner = new WritingProcessRunner("1\n00:00:05,052 --> 00:00:06,251\nText\n");

        var summary = await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.FromMilliseconds(1500), new RecordingExtractionSink(),
                CancellationToken.None);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal("1\n00:00:06,552 --> 00:00:07,751\nText\n", File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_applies_time_shift_to_srt_encoded_from_mov_text()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mp4"), 2, "mov_text", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.EncodeSrt, false);
        var runner = new WritingProcessRunner("1\n00:00:05,052 --> 00:00:06,251\nText\n");

        await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.FromSeconds(1), new RecordingExtractionSink(),
                CancellationToken.None);

        Assert.Equal("1\n00:00:06,052 --> 00:00:07,251\nText\n", File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_does_not_apply_time_shift_to_non_srt()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.ass");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "ass", null, "eng"),
            final, ".ass", "ass", SubtitleWriteMode.Copy, false);
        const string content = "1\n00:00:05,052 --> 00:00:06,251\nText\n";
        var runner = new WritingProcessRunner(content);

        var summary = await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.FromMilliseconds(1500), new RecordingExtractionSink(),
                CancellationToken.None);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal(content, File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_applies_text_removal_to_srt()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, false);
        var runner = new WritingProcessRunner("1\n00:00:05,052 --> 00:00:06,251\nText\n");

        var summary = await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, [TextRule("Text")], new RecordingExtractionSink(),
                CancellationToken.None);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal("1\n00:00:05,052 --> 00:00:06,251\n\n", File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_applies_time_shift_and_text_removal_to_srt()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, false);
        var runner = new WritingProcessRunner("1\n00:00:05,052 --> 00:00:06,251\nText\n");

        var summary = await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.FromSeconds(1), [TextRule("Text")], new RecordingExtractionSink(),
                CancellationToken.None);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal("1\n00:00:06,052 --> 00:00:07,251\n\n", File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_does_not_apply_text_removal_to_non_srt()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.ass");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "ass", null, "eng"),
            final, ".ass", "ass", SubtitleWriteMode.Copy, false);
        const string content = "1\n00:00:05,052 --> 00:00:06,251\nText\n";
        var runner = new WritingProcessRunner(content);

        var summary = await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, [TextRule("Text")], new RecordingExtractionSink(),
                CancellationToken.None);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal(content, File.ReadAllText(final));
    }

    [Fact]
    public async Task Extract_reports_live_progress_from_ffmpeg_position()
    {
        using var temp = new TempDirectory();
        var video = Path.Combine(temp.Path, "Movie.mkv");
        var plan = new OutputPlan(
            new SubtitleTrack(video, 2, "subrip", null, "eng", TimeSpan.FromSeconds(100)),
            Path.Combine(temp.Path, "Movie.eng.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false);
        var sink = new RecordingExtractionSink();
        var runner = new ReportingProcessRunner([0, 25, 50, 80, 150]);

        await new ExtractionService(runner, "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, sink, CancellationToken.None);

        Assert.Equal([0.0, 0.25, 0.5, 0.8, 1.0],
            sink.LiveProgress.Select(entry => entry.CurrentFraction));
        Assert.Contains("-progress", runner.Calls[0]);
        Assert.Contains("pipe:1", runner.Calls[0]);
    }

    [Fact]
    public async Task Extract_skips_live_progress_when_video_duration_is_unknown()
    {
        using var temp = new TempDirectory();
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            Path.Combine(temp.Path, "Movie.eng.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false);
        var sink = new RecordingExtractionSink();

        await new ExtractionService(new ReportingProcessRunner([50]), "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, sink, CancellationToken.None);

        Assert.Empty(sink.LiveProgress);
        Assert.Contains("TrackFinished:Movie.mkv:1/1:1/1", sink.Events);
    }

    [Fact]
    public async Task Extract_reports_completed_file_tracks_to_live_progress()
    {
        using var temp = new TempDirectory();
        var video = Path.Combine(temp.Path, "Movie.mkv");
        var duration = TimeSpan.FromSeconds(100);
        var plans = new[]
        {
            new OutputPlan(new SubtitleTrack(video, 2, "subrip", null, "eng", duration),
                Path.Combine(temp.Path, "Movie.eng.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false),
            new OutputPlan(new SubtitleTrack(video, 3, "subrip", null, "rus", duration),
                Path.Combine(temp.Path, "Movie.rus.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false),
        };
        var sink = new RecordingExtractionSink();

        await new ExtractionService(new ReportingProcessRunner([50]), "ffmpeg.exe")
            .ExtractAsync(plans, TimeSpan.Zero, sink, CancellationToken.None);

        Assert.Equal([(0, 0.5), (1, 0.5)],
            sink.LiveProgress.Select(entry => (entry.CompletedInFile, entry.CurrentFraction)));
    }

    [Fact]
    public async Task Extract_handles_known_duration_when_ffmpeg_reports_no_progress()
    {
        using var temp = new TempDirectory();
        var plan = new OutputPlan(
            new SubtitleTrack(
                Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng",
                TimeSpan.FromSeconds(100)),
            Path.Combine(temp.Path, "Movie.eng.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false);
        var sink = new RecordingExtractionSink();

        await new ExtractionService(new ReportingProcessRunner([]), "ffmpeg.exe")
            .ExtractAsync([plan], TimeSpan.Zero, sink, CancellationToken.None);

        Assert.Empty(sink.LiveProgress);
        Assert.Contains("FileStarted:Movie.mkv:0/1", sink.Events);
        Assert.Contains("TrackFinished:Movie.mkv:1/1:1/1", sink.Events);
        Assert.Contains("FileFinished:Movie.mkv", sink.Events);
    }

    [Fact]
    public async Task Extract_reports_replacements_with_the_final_path()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, false);
        var textRuleSink = new RecordingTextRuleSink();

        await new ExtractionService(
                new WritingProcessRunner("1\n00:00:11,052 --> 00:00:12,251\nabc\n"), "ffmpeg.exe")
            .ExtractAsync(
                [plan], TimeSpan.Zero, [ReplacementRule("abc", "x")],
                new RecordingExtractionSink(), CancellationToken.None, textRuleSink);

        Assert.Contains("FileStarted:" + final, textRuleSink.Events);
        Assert.Contains("LineReplaced:[00:00:11]abc|x", textRuleSink.Events);
        Assert.Contains("FileFinished:True", textRuleSink.Events);
        Assert.DoesNotContain("FileFailed", textRuleSink.Events);
        Assert.Equal("1\n00:00:11,052 --> 00:00:12,251\nx\n", File.ReadAllText(final));
    }

    [Fact]
    public async Task Move_failure_after_rules_closes_the_file_as_failed()
    {
        using var temp = new TempDirectory();
        var final = Path.Combine(temp.Path, "Movie.eng.srt");
        Directory.CreateDirectory(final);
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            final, ".srt", "srt", SubtitleWriteMode.Copy, false);
        var textRuleSink = new RecordingTextRuleSink();

        var summary = await new ExtractionService(
                new WritingProcessRunner("1\n00:00:11,052 --> 00:00:12,251\nabc\n"), "ffmpeg.exe")
            .ExtractAsync(
                [plan], TimeSpan.Zero, [ReplacementRule("abc", "x")],
                new RecordingExtractionSink(), CancellationToken.None, textRuleSink);

        Assert.Equal(1, summary.Failed);
        Assert.Equal(
            ["FileStarted:" + final, "LineReplaced:[00:00:11]abc|x", "FileFinished:True", "FileFailed"],
            textRuleSink.Events);
    }

    [Fact]
    public async Task Ffmpeg_failure_reports_no_rule_events()
    {
        using var temp = new TempDirectory();
        var plan = new OutputPlan(
            new SubtitleTrack(Path.Combine(temp.Path, "Movie.mkv"), 2, "subrip", null, "eng"),
            Path.Combine(temp.Path, "Movie.eng.srt"), ".srt", "srt", SubtitleWriteMode.Copy, false);
        var textRuleSink = new RecordingTextRuleSink();

        await new ExtractionService(
                new WritingProcessRunner("1\n00:00:11,052 --> 00:00:12,251\nabc\n", 1), "ffmpeg.exe")
            .ExtractAsync(
                [plan], TimeSpan.Zero, [ReplacementRule("abc", "x")],
                new RecordingExtractionSink(), CancellationToken.None, textRuleSink);

        Assert.Empty(textRuleSink.Events);
    }

    private static TextRule ReplacementRule(string pattern, string replacement) =>
        new(
            true,
            new TextRuleCondition(pattern, false, false, System.Text.RegularExpressions.RegexOptions.None),
            TextRuleAction.ReplaceText,
            replacement,
            null);

    private sealed class WritingProcessRunner(string content, int exitCode = 0) : IProcessRunner
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];

        public Task<ProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments, CancellationToken ct)
            => RunAsync(executablePath, arguments, null, ct);

        public Task<ProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments,
            Action<string>? onStandardOutputLine, CancellationToken ct)
        {
            Calls.Add(arguments);
            File.WriteAllText(arguments[^1], content);
            return Task.FromResult(new ProcessResult(exitCode, "", exitCode == 0 ? "" : "boom"));
        }
    }

    private sealed class SucceedThenCancelRunner : IProcessRunner
    {
        private int _calls;

        public Task<ProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments, CancellationToken ct)
            => RunAsync(executablePath, arguments, null, ct);

        public Task<ProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments,
            Action<string>? onStandardOutputLine, CancellationToken ct)
        {
            _calls++;
            File.WriteAllText(arguments[^1], _calls == 1 ? "OK" : "PARTIAL");
            if (_calls == 2)
                throw new OperationCanceledException();
            return Task.FromResult(new ProcessResult(0, "", ""));
        }
    }

    private sealed class FailThenSucceedRunner : IProcessRunner
    {
        private int _calls;

        public Task<ProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments, CancellationToken ct)
            => RunAsync(executablePath, arguments, null, ct);

        public Task<ProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments,
            Action<string>? onStandardOutputLine, CancellationToken ct)
        {
            _calls++;
            if (_calls == 1)
                return Task.FromResult(new ProcessResult(1, "", "boom"));

            File.WriteAllText(arguments[^1], "OK");
            return Task.FromResult(new ProcessResult(0, "", ""));
        }
    }

    private sealed class ReportingProcessRunner(double[] positions) : IProcessRunner
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];

        public Task<ProcessResult> RunAsync(string executablePath,
            IReadOnlyList<string> arguments, CancellationToken ct)
            => RunAsync(executablePath, arguments, null, ct);

        public Task<ProcessResult> RunAsync(string executablePath,
            IReadOnlyList<string> arguments, Action<string>? onStandardOutputLine,
            CancellationToken ct)
        {
            Calls.Add(arguments);
            foreach (var position in positions)
            {
                onStandardOutputLine?.Invoke($"out_time_us={(long)(position * 1_000_000)}");
            }

            File.WriteAllText(arguments[^1], "SUB");
            return Task.FromResult(new ProcessResult(0, "", ""));
        }
    }

    private sealed class RecordingExtractionSink : IExtractionProgressSink
    {
        public List<string> Failures { get; } = [];
        public List<(int InFile, int InFileTotal, int Overall, int OverallTotal)> FinishedTrackProgress { get; } = [];
        public List<(string File, int CompletedInFile, int TotalInFile, double CurrentFraction,
            int CompletedOverall, int TotalOverall)> LiveProgress { get; } = [];
        public List<string> Events { get; } = [];

        public void FileStarted(string videoPath, int completedOverall, int totalOverall)
            => Events.Add($"FileStarted:{Path.GetFileName(videoPath)}:{completedOverall}/{totalOverall}");

        public void TrackProgress(string videoPath, int completedInFile, int totalInFile,
            double currentFraction, int completedOverall, int totalOverall)
            => LiveProgress.Add((Path.GetFileName(videoPath), completedInFile, totalInFile,
                currentFraction, completedOverall, totalOverall));

        public void TrackFinished(string videoPath, int completedInFile, int totalInFile,
            int completedOverall, int totalOverall)
        {
            FinishedTrackProgress.Add((completedInFile, totalInFile, completedOverall, totalOverall));
            Events.Add(
                $"TrackFinished:{Path.GetFileName(videoPath)}:{completedInFile}/{totalInFile}:{completedOverall}/{totalOverall}");
        }

        public void TrackFailed(string videoPath, int completedInFile, int totalInFile,
            int completedOverall, int totalOverall, string error)
        {
            Failures.Add(error);
            Events.Add(
                $"TrackFailed:{Path.GetFileName(videoPath)}:{completedInFile}/{totalInFile}:{completedOverall}/{totalOverall}");
        }

        public void FileFinished(string videoPath)
            => Events.Add($"FileFinished:{Path.GetFileName(videoPath)}");
    }
}
