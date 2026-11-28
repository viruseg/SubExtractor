using System.Collections.ObjectModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SubExtractor.Core.Extraction;
using SubExtractor.Core.Ffmpeg;
using SubExtractor.Services;
using SubExtractor.ViewModels;
using Windows.Foundation;
using Windows.Graphics;

namespace SubExtractor.Views;

public sealed partial class SettingsWindow : Window
{
    private readonly AppServices _services;
    private readonly Window _owner;
    private bool _checkStarted;
    private bool _isChecking;
    private bool _isUpdating;
    private bool _shiftReady;
    private bool _updatingShift;
    private bool _updatingRules;
    private readonly ObservableCollection<TextRuleRow> _folderRuleRows = [];
    private readonly ObservableCollection<TextRuleRow> _globalRuleRows = [];
    private string? _latestVersionDisplay;

    public SettingsWindow(AppServices services, Window owner)
    {
        _services = services;
        _owner = owner;
        ViewModel = new SettingsViewModel();
        InitializeComponent();
        FolderRulesList.ItemsSource = _folderRuleRows;
        GlobalRulesList.ItemsSource = _globalRuleRows;
        LoadTimeShift();
        LoadTextRules();
        _shiftReady = true;
        WindowOwner.SetOwner(this, owner);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.Dark;
        AppWindow.Resize(new SizeInt32(820, 620));
        WindowOwner.CenterOnOwner(this, owner);

        _services.Busy.Changed += Services_BusyChanged;
        _services.TimeShift.Changed += TimeShift_Changed;
        _services.TextRemoval.Changed += TextRemoval_Changed;
        SettingsRoot.Loaded += SettingsWindow_Loaded;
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

    private void ResizeToContent()
    {
        var scale = SettingsRoot.XamlRoot?.RasterizationScale ?? 1;
        var chromeHeight = AppWindow.Size.Height - AppWindow.ClientSize.Height;
        var contentHeight = SettingsRoot.DesiredSize.Height + GetBottomGapCompensation();
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var clientHeight = Math.Min((int)Math.Ceiling(contentHeight * scale), workArea.Height - chromeHeight);

        AppWindow.Resize(new SizeInt32(AppWindow.Size.Width, clientHeight + chromeHeight));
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
        _services.TextRemoval.Save();
        _services.Busy.Changed -= Services_BusyChanged;
        _services.TimeShift.Changed -= TimeShift_Changed;
        _services.TextRemoval.Changed -= TextRemoval_Changed;
    }

    private void TimeShift_Changed(object? sender, EventArgs e)
    {
        if (!_updatingShift)
        {
            LoadTimeShift();
        }
    }

    private void TextRemoval_Changed(object? sender, EventArgs e)
    {
        if (!_updatingRules)
        {
            LoadTextRules();
        }
    }

    private void LoadTextRules()
    {
        _updatingRules = true;

        var hasFolder = _services.TextRemoval.Folder is not null;
        FolderRulesList.IsEnabled = hasFolder;
        AddFolderRuleButton.IsEnabled = hasFolder;
        ResetRows(_folderRuleRows, _services.TextRemoval.FolderRules);
        ResetRows(_globalRuleRows, _services.TextRemoval.GlobalRules);
        UpdateTableVisibilities();

        _updatingRules = false;
        ScheduleResize();
    }

    private void UpdateTableVisibilities()
    {
        FolderRulesList.Visibility = _folderRuleRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        GlobalRulesList.Visibility = _globalRuleRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ScheduleResize() =>
        DispatcherQueue.TryEnqueue(ResizeToContent);

    private static void ResetRows(ObservableCollection<TextRuleRow> rows, IReadOnlyList<TextRule> rules)
    {
        rows.Clear();
        foreach (var rule in rules)
        {
            rows.Add(new TextRuleRow(rule));
        }
    }

    private void AddRuleButton_Click(object sender, RoutedEventArgs e) => _ = AddRuleAsync(sender, e);

    private async Task AddRuleAsync(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: var tag })
        {
            return;
        }

        var outcome = await RuleEditorWindow.EditAsync(this, null);
        if (outcome.Rule is null)
        {
            return;
        }

        Rows(tag).Add(new TextRuleRow(outcome.Rule));
        Commit(tag);
    }

    private void RuleRow_PointerEntered(object sender, PointerRoutedEventArgs e) =>
        RowHover(sender, hovered: true);

    private void RuleRow_PointerExited(object sender, PointerRoutedEventArgs e) =>
        RowHover(sender, hovered: false);

    private void RowHover(object sender, bool hovered)
    {
        if (sender is Grid row && SettingsRoot.Resources.TryGetValue("RuleHoverBrush", out var value))
        {
            row.Background = hovered ? (Brush)value : null;
        }
    }

    private void RuleList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not TextRuleRow row)
        {
            return;
        }

        var tag = ReferenceEquals(sender, FolderRulesList) ? "folder" : "global";
        _ = EditRuleAsync(row, tag);
    }

    private async Task EditRuleAsync(TextRuleRow row, object? tag)
    {
        var outcome = await RuleEditorWindow.EditAsync(this, row.Rule);
        if (outcome.Deleted)
        {
            Rows(tag).Remove(row);
            Commit(tag);
            return;
        }

        if (outcome.Rule is null)
        {
            return;
        }

        var rows = Rows(tag);
        var index = rows.IndexOf(row);
        if (index < 0)
        {
            return;
        }

        rows[index] = new TextRuleRow(outcome.Rule);
        Commit(tag);
    }

    private void DeleteRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: var tag, DataContext: TextRuleRow row })
        {
            return;
        }

        Rows(tag).Remove(row);
        Commit(tag);
    }

    private void RuleEnabled_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { Tag: var tag, DataContext: TextRuleRow row, IsChecked: var isChecked })
        {
            return;
        }

        row.Enabled = isChecked == true;
        Commit(tag);
    }

    private void FolderRulesList_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args) =>
        Commit("folder");

    private void GlobalRulesList_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args) =>
        Commit("global");

    private ObservableCollection<TextRuleRow> Rows(object? tag) =>
        tag is "folder" ? _folderRuleRows : _globalRuleRows;

    private void Commit(object? tag)
    {
        if (_updatingRules)
        {
            return;
        }

        var rules = Rows(tag).Select(row => row.Rule).ToList();
        _updatingRules = true;
        if (tag is "folder")
        {
            _services.TextRemoval.UpdateFolderRules(rules);
        }
        else
        {
            _services.TextRemoval.UpdateGlobalRules(rules);
        }

        _updatingRules = false;
        UpdateTableVisibilities();
        ScheduleResize();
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
                _services.Log.Add(local.ErrorMessage, isError: true);
                return;
            }

            var check = await _services.FfmpegUpdates.CheckForUpdateAsync(local);
            _latestVersionDisplay = check.LatestDisplay ?? _latestVersionDisplay;

            if (check.UpdateAvailable)
            {
                ViewModel.ShowUpdateAvailable();
            }

            if (check.ErrorMessage is not null)
            {
                _services.Log.Add(check.ErrorMessage, isError: true);
            }
        }
        catch (Exception ex)
        {
            _services.Log.Add($"Couldn't check for ffmpeg updates: {ex.Message}", isError: true);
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
                _services.Log.Add(result.WarningMessage, isError: true);
            }

            ViewModel.ShowUpdateSucceeded(result.Display);
        }
        catch (Exception ex)
        {
            _services.Log.Add($"Couldn't update ffmpeg: {ex.Message}", isError: true);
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

    private void ShiftSignBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_shiftReady)
        {
            UpdateTimeShift();
        }
    }

    private void ShiftPart_BeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args) =>
        args.Cancel = args.NewText.Any(character => !char.IsAsciiDigit(character));

    private void ShiftPart_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_shiftReady || _updatingShift || sender is not TextBox box)
        {
            return;
        }

        UpdateTimeShift();

        if (box.Text.Length == box.MaxLength)
        {
            MoveToNextShiftPart(box);
        }
    }

    private void ShiftPart_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
        {
            box.SelectAll();
        }
    }

    private void ShiftPart_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox box)
        {
            return;
        }

        var part = PartOf(box);

        _updatingShift = true;
        box.Text = TimeShiftText.NormalizePart(part, box.Text);
        _updatingShift = false;

        UpdateTimeShift();
    }

    private void MoveToNextShiftPart(TextBox box)
    {
        var next = box == ShiftHoursBox ? ShiftMinutesBox
            : box == ShiftMinutesBox ? ShiftSecondsBox
            : box == ShiftSecondsBox ? ShiftMillisecondsBox
            : null;

        next?.Focus(FocusState.Programmatic);
    }

    private void LoadTimeShift()
    {
        _updatingShift = true;

        var hasFolder = _services.TimeShift.Folder is not null;
        ShiftSignBox.IsEnabled = hasFolder;
        ShiftHoursBox.IsEnabled = hasFolder;
        ShiftMinutesBox.IsEnabled = hasFolder;
        ShiftSecondsBox.IsEnabled = hasFolder;
        ShiftMillisecondsBox.IsEnabled = hasFolder;

        var fields = TimeShiftText.Format(_services.TimeShift.Shift);
        ShiftSignBox.SelectedIndex = fields.IsNegative ? 1 : 0;
        ShiftHoursBox.Text = fields.Hours;
        ShiftMinutesBox.Text = fields.Minutes;
        ShiftSecondsBox.Text = fields.Seconds;
        ShiftMillisecondsBox.Text = fields.Milliseconds;

        _updatingShift = false;
    }

    private void UpdateTimeShift()
    {
        if (_updatingShift)
        {
            return;
        }

        var fields = new TimeShiftFields(
            ShiftSignBox.SelectedIndex == 1,
            ShiftHoursBox.Text,
            ShiftMinutesBox.Text,
            ShiftSecondsBox.Text,
            ShiftMillisecondsBox.Text);

        _updatingShift = true;
        _services.TimeShift.SetShift(TimeShiftText.Parse(fields));
        _updatingShift = false;
    }

    private TimeShiftPart PartOf(TextBox box) =>
        box == ShiftHoursBox ? TimeShiftPart.Hours
        : box == ShiftMinutesBox ? TimeShiftPart.Minutes
        : box == ShiftSecondsBox ? TimeShiftPart.Seconds
        : box == ShiftMillisecondsBox ? TimeShiftPart.Milliseconds
        : throw new ArgumentOutOfRangeException(nameof(box), box.Name, "Unknown time-shift field.");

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
