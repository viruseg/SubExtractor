using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SubExtractor.Core.Ffmpeg;
using SubExtractor.Services;
using SubExtractor.ViewModels;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace SubExtractor.Views;

public sealed partial class SettingsWindow : Window
{
    private readonly AppServices _services;
    private readonly Window _owner;
    private bool _checkStarted;
    private bool _isChecking;
    private bool _isUpdating;
    private string? _latestVersionDisplay;

    public SettingsWindow(AppServices services, Window owner)
    {
        _services = services;
        _owner = owner;
        ViewModel = new SettingsViewModel();
        InitializeComponent();
        WindowOwner.SetOwner(this, owner);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.Dark;
        AppWindow.Resize(new SizeInt32(820, 620));
        WindowOwner.CenterOnOwner(this, owner);

        _services.Busy.Changed += Services_BusyChanged;
        SettingsRoot.Loaded += SettingsWindow_Loaded;
        SettingsRoot.SizeChanged += SettingsRoot_SizeChanged;
        AppWindow.Closing += SettingsWindow_Closing;
        Closed += SettingsWindow_Closed;
    }

    public SettingsViewModel ViewModel { get; }

    private void SettingsWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ResizeToContent();

        if (_checkStarted)
        {
            return;
        }

        _checkStarted = true;
        _ = CheckVersionsAsync();
    }

    private void SettingsRoot_SizeChanged(object sender, SizeChangedEventArgs e) => ResizeToContent();

    private void ResizeToContent()
    {
        var scale = SettingsRoot.XamlRoot?.RasterizationScale ?? 1;
        var chromeWidth = AppWindow.Size.Width - AppWindow.ClientSize.Width;
        var chromeHeight = AppWindow.Size.Height - AppWindow.ClientSize.Height;

        // WHY: the stretched grid reports the window width as its desired size;
        // an unconstrained measure is the only way to see the natural content width.
        SettingsRoot.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var contentWidth = SettingsRoot.DesiredSize.Width;
        var contentHeight = SettingsRoot.DesiredSize.Height + GetBottomGapCompensation();
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var clientWidth = Math.Min((int)Math.Ceiling(contentWidth * scale), workArea.Width - chromeWidth);
        var clientHeight = Math.Min((int)Math.Ceiling(contentHeight * scale), workArea.Height - chromeHeight);

        AppWindow.Resize(new SizeInt32(clientWidth + chromeWidth, clientHeight + chromeHeight));
        WindowOwner.CenterOnOwner(this, _owner);
    }

    private double GetBottomGapCompensation()
    {
        if (SettingsRoot.Children[0] is not FrameworkElement first)
        {
            return 0;
        }

        // WHY: The first row centers its label, so mirror that visible inset at the bottom.
        var firstTop = first.TransformToVisual(SettingsRoot).TransformPoint(new Point(0, 0)).Y;
        return Math.Max(0, firstTop - SettingsRoot.Padding.Bottom);
    }

    private void Services_BusyChanged(object? sender, EventArgs e) =>
        SettingsRoot.IsHitTestVisible = !_services.Busy.IsBusy;

    private void SettingsWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_services.Busy.IsUpdate)
        {
            args.Cancel = true;
        }
    }

    private void SettingsWindow_Closed(object sender, WindowEventArgs args)
    {
        _services.Busy.Changed -= Services_BusyChanged;
        SettingsRoot.SizeChanged -= SettingsRoot_SizeChanged;
    }

    private async Task CheckVersionsAsync()
    {
        if (_isChecking || _isUpdating)
        {
            return;
        }

        _isChecking = true;
        ViewModel.BeginCheck();

        try
        {
            var local = await _services.FfmpegUpdates.ReadLocalAsync();
            if (local.Display is { Length: > 0 })
            {
                ViewModel.SetVersion(local.Display);
            }
            else
            {
                ViewModel.ShowVersionError();
            }

            if (local.ErrorMessage is not null)
            {
                _services.Log.Program.Add(local.ErrorMessage, isError: true);
                return;
            }

            var check = await _services.FfmpegUpdates.CheckForUpdateAsync(local);
            _latestVersionDisplay = check.LatestDisplay ?? _latestVersionDisplay;

            if (check.UpdateAvailable)
            {
                ViewModel.ShowUpdateAvailable(check.LatestDisplay!);
                _services.Log.Program.Add(FfmpegUpdateLog.UpdateAvailableText(check.LatestDisplay!));
            }
            else
            {
                _services.Log.Program.Add(FfmpegUpdateLog.UpToDateText(local.Display!));
            }

            if (check.ErrorMessage is not null)
            {
                _services.Log.Program.Add(check.ErrorMessage, isError: true);
            }
        }
        catch (Exception ex)
        {
            _services.Log.Program.Add($"Couldn't check for ffmpeg updates: {ex.Message}", isError: true);
        }
        finally
        {
            _isChecking = false;
        }
    }

    private void UpdateButton_Click(object sender, RoutedEventArgs e) => _ = UpdateAsync();

    private async Task UpdateAsync()
    {
        if (_isUpdating || _isChecking || _services.Busy.IsBusy)
        {
            return;
        }

        _isUpdating = true;
        SettingsRoot.IsHitTestVisible = false;
        ViewModel.BeginUpdate();
        IDisposable? busy = null;

        try
        {
            busy = _services.Busy.Begin(isUpdate: true);
            var result = await _services.FfmpegUpdates.UpdateAsync(
                new UpdateProgress(this),
                _latestVersionDisplay ?? ViewModel.VersionText);

            if (result.WarningMessage is not null)
            {
                _services.Log.Program.Add(result.WarningMessage, isError: true);
            }

            _services.Log.Program.Add(FfmpegUpdateLog.UpdatedText(result.Display));
            ViewModel.ShowUpdateSucceeded(result.Display);
        }
        catch (Exception ex)
        {
            _services.Log.Program.Add($"Couldn't update ffmpeg: {ex.Message}", isError: true);
            ViewModel.ShowUpdateFailed();
        }
        finally
        {
            busy?.Dispose();
            _isUpdating = false;
            SettingsRoot.IsHitTestVisible = true;
        }
    }

    private void ApplyUpdateProgress(FfmpegInstallProgress progress)
    {
        if (_isUpdating)
        {
            ViewModel.ApplyUpdateProgress(progress);
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e) => _ = ExportAsync();

    private void ImportButton_Click(object sender, RoutedEventArgs e) => _ = ImportAsync();

    private void DeleteMissingFoldersButton_Click(object sender, RoutedEventArgs e) =>
        _ = DeleteMissingFoldersAsync();

    private void InitializeWithWindow(object picker) =>
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));

    private async Task ExportAsync()
    {
        _services.TextRemoval.Save();

        var picker = new FileSavePicker
        {
            SuggestedFileName = "SubExtractor-settings",
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
        };
        picker.FileTypeChoices.Add("Zip archive", new List<string> { ".zip" });
        InitializeWithWindow(picker);

        var file = await picker.PickSaveFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            _services.SettingsBackup.Export(file.Path);
            _services.Log.Program.Add($"Settings exported to {file.Path}.");
        }
        catch (Exception exception)
        {
            _services.Log.Program.Add($"Couldn't export settings: {exception.Message}", isError: true);
        }
    }

    private async Task ImportAsync()
    {
        if (!await ConfirmAsync(
                "Import settings?",
                "Importing overwrites all current settings: subtitle time shifts, folder rules, and global rules. Continue?"))
        {
            return;
        }

        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            ViewMode = PickerViewMode.List,
        };
        picker.FileTypeFilter.Add(".zip");
        InitializeWithWindow(picker);

        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            _services.SettingsBackup.Import(file.Path);
            _services.TimeShift.SelectFolder(_services.TimeShift.Folder);
            _services.TextRemoval.Reload();
            _services.Log.Program.Add("Settings imported.");
        }
        catch (Exception exception)
        {
            _services.Log.Program.Add($"Couldn't import settings: {exception.Message}", isError: true);
        }
    }

    private async Task DeleteMissingFoldersAsync()
    {
        if (!await ConfirmAsync(
                "Delete settings for missing folders?",
                "Each folder with saved settings is checked, and settings for folders that no longer exist are deleted. Continue?"))
        {
            return;
        }

        try
        {
            var deleted = _services.FolderSettingsCleaner.DeleteMissing();
            _services.Log.Program.Add(deleted > 0
                ? $"Deleted settings for {deleted} missing folders."
                : "All saved folders exist.");
        }
        catch (Exception exception)
        {
            _services.Log.Program.Add(
                $"Couldn't delete settings for missing folders: {exception.Message}", isError: true);
        }
    }

    private async Task<bool> ConfirmAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = SettingsRoot.XamlRoot,
            Title = title,
            Content = message,
            PrimaryButtonText = "Continue",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private sealed class UpdateProgress(SettingsWindow window) : IProgress<FfmpegInstallProgress>
    {
        public void Report(FfmpegInstallProgress value)
        {
            if (window.DispatcherQueue.HasThreadAccess)
            {
                window.ApplyUpdateProgress(value);
            }
            else
            {
                window.DispatcherQueue.TryEnqueue(() => window.ApplyUpdateProgress(value));
            }
        }
    }
}
