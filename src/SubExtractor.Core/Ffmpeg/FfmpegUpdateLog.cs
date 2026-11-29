namespace SubExtractor.Core.Ffmpeg;

public static class FfmpegUpdateLog
{
    public static string UpToDateText(string display) => $"FFmpeg {display} is up to date.";

    public static string UpdateAvailableText(string latest) => $"FFmpeg update available: {latest}.";

    public static string UpdatedText(string display) => $"FFmpeg updated to {display}.";
}
