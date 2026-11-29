namespace SubExtractor.Core.Extraction;

public sealed class TextRemovalSettings
{
    private readonly SubtitleTextStore _store;
    private bool _folderDirty;
    private bool _globalDirty;

    public TextRemovalSettings(SubtitleTextStore store)
    {
        _store = store;
        GlobalRules = LoadGlobalRules();
    }

    public event EventHandler? Changed;

    public event EventHandler<Exception>? PersistenceFailed;

    public string? Folder { get; private set; }

    public IReadOnlyList<TextRule> FolderRules { get; private set; } = [];

    public IReadOnlyList<TextRule> GlobalRules { get; private set; }

    public IReadOnlyList<TextRule> EffectiveRules => [.. FolderRules, .. GlobalRules];

    public void SelectFolder(string? folder)
    {
        SaveFolderRules();
        Folder = folder;
        FolderRules = folder is null ? [] : LoadFolderRules(folder);
        _folderDirty = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateFolderRules(IReadOnlyList<TextRule> rules)
    {
        if (Folder is null)
        {
            return;
        }

        if (FolderRules.SequenceEqual(rules))
        {
            return;
        }

        FolderRules = rules;
        _folderDirty = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateGlobalRules(IReadOnlyList<TextRule> rules)
    {
        if (GlobalRules.SequenceEqual(rules))
        {
            return;
        }

        GlobalRules = rules;
        _globalDirty = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Save()
    {
        SaveFolderRules();
        SaveGlobalRules();
    }

    public void Reload()
    {
        FolderRules = Folder is null ? [] : LoadFolderRules(Folder);
        GlobalRules = LoadGlobalRules();
        _folderDirty = false;
        _globalDirty = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SaveFolderRules()
    {
        if (!_folderDirty || Folder is not { } folder)
        {
            return;
        }

        try
        {
            _store.SetFolderRules(folder, FolderRules);
            _folderDirty = false;
        }
        catch (Exception exception)
        {
            PersistenceFailed?.Invoke(this, exception);
        }
    }

    private void SaveGlobalRules()
    {
        if (!_globalDirty)
        {
            return;
        }

        try
        {
            _store.SetGlobalRules(GlobalRules);
            _globalDirty = false;
        }
        catch (Exception exception)
        {
            PersistenceFailed?.Invoke(this, exception);
        }
    }

    private IReadOnlyList<TextRule> LoadFolderRules(string folder)
    {
        try
        {
            return _store.GetFolderRules(folder);
        }
        catch (Exception exception)
        {
            PersistenceFailed?.Invoke(this, exception);
            return [];
        }
    }

    private IReadOnlyList<TextRule> LoadGlobalRules()
    {
        try
        {
            return _store.GetGlobalRules();
        }
        catch (Exception exception)
        {
            PersistenceFailed?.Invoke(this, exception);
            return [];
        }
    }
}
