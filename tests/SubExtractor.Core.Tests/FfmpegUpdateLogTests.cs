using SubExtractor.Core.Ffmpeg;

namespace SubExtractor.Core.Tests;

public sealed class FfmpegUpdateLogTests
{
    [Fact]
    public void UpToDateText_names_the_current_version() =>
        Assert.Equal("FFmpeg 7.1.1 is up to date.", FfmpegUpdateLog.UpToDateText("7.1.1"));

    [Fact]
    public void UpdateAvailableText_names_the_latest_version() =>
        Assert.Equal("FFmpeg update available: 8.0.", FfmpegUpdateLog.UpdateAvailableText("8.0"));

    [Fact]
    public void UpdatedText_names_the_new_version() =>
        Assert.Equal("FFmpeg updated to 8.0.1.", FfmpegUpdateLog.UpdatedText("8.0.1"));
}
