namespace SubExtractor.Core.Extraction;

public sealed class FolderSettingsCleaner
{
    private readonly SubtitleShiftStore _shifts;
    private readonly SubtitleTextStore _texts;

    public FolderSettingsCleaner(SubtitleShiftStore shifts, SubtitleTextStore texts)
    {
        _shifts = shifts;
        _texts = texts;
    }

    public int DeleteMissing()
    {
        var folders = _shifts.GetFolders()
            .Concat(_texts.GetFolders())
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var deleted = 0;

        foreach (var folder in folders)
        {
            if (Directory.Exists(folder))
            {
                continue;
            }

            _shifts.DeleteFolder(folder);
            _texts.DeleteFolder(folder);
            deleted++;
        }

        return deleted;
    }
}
