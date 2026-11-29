namespace SubExtractor.Core.Extraction;

public interface ITextRuleSink
{
    void FileStarted(string path);

    void LineReplaced(string? cueStart, string before, string after);

    void LineDeleted(string? cueStart, string line);

    void FileFinished(bool changed);

    void FileFailed();
}
