using System.Text.RegularExpressions;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using SubExtractor.Core.Extraction;
using SubExtractor.Services;

namespace SubExtractor.Views;

public sealed record RuleEditorOutcome(TextRule? Rule, bool Deleted);

public sealed partial class RuleEditorWindow : Window
{
    private readonly bool _ruleEnabled;
    private readonly Window _ownerWindow;
    private RegexOptions _selectedOptions;
    private TextRule? _result;
    private bool _deleteRequested;

    private RuleEditorWindow(Window owner, TextRule? existing)
    {
        InitializeComponent();
        _ownerWindow = owner;
        WindowOwner.SetOwner(this, owner);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.Dark;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(670, 320));
        EditorRoot.Loaded += EditorRoot_Loaded;
        DeleteButton.Visibility = existing is null ? Visibility.Collapsed : Visibility.Visible;

        _ruleEnabled = existing?.Enabled ?? true;
        _selectedOptions = existing?.Condition.RegexOptions ?? RegexOptions.IgnoreCase;
        TitleBox.Text = existing?.Title ?? string.Empty;
        ConditionBox.Text = existing?.Condition.Pattern ?? string.Empty;
        MatchCaseButton.IsChecked = existing?.Condition.MatchCase ?? false;
        RegexButton.IsChecked = existing?.Condition.IsRegex ?? false;
        ActionBox.SelectedIndex = existing is null ? (int)TextRuleAction.ReplaceText : (int)existing.Action;
        ReplacementBox.Text = existing?.Replacement ?? string.Empty;
        CaseBox.SelectedIndex = (int)(existing?.CaseVariant ?? TextCaseVariant.LowerCaseWords);

        ApplyRegexMode();
        ApplyActionMode();
        ApplyOptionChecks();
        RefreshValidation();
    }

    private void EditorRoot_Loaded(object sender, RoutedEventArgs e) => ResizeToContent();

    private void ResizeToContent()
    {
        if (EditorRoot.XamlRoot is null)
        {
            return;
        }

        EditorRoot.UpdateLayout();
        EditorRoot.Measure(new Windows.Foundation.Size(EditorRoot.ActualWidth, double.PositiveInfinity));
        var scale = EditorRoot.XamlRoot.RasterizationScale;
        var chromeHeight = AppWindow.Size.Height - AppWindow.ClientSize.Height;
        var clientHeight = Math.Min(
            (int)Math.Ceiling(EditorRoot.DesiredSize.Height * scale) + chromeHeight,
            DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea.Height);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(670, clientHeight));
        WindowOwner.CenterOnOwner(this, _ownerWindow);
    }

    public static Task<RuleEditorOutcome> EditAsync(Window owner, TextRule? existing)
    {
        var completion = new TaskCompletionSource<RuleEditorOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = new RuleEditorWindow(owner, existing);
        window.Closed += (_, _) =>
            completion.TrySetResult(new RuleEditorOutcome(window._result, window._deleteRequested));
        window.Activate();
        WindowOwner.CenterOnOwner(window, owner);

        return completion.Task;
    }

    private void ConditionBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshValidation();

    private void ReplacementBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshValidation();

    private void MatchCaseButton_Click(object sender, RoutedEventArgs e) => RefreshValidation();

    private void RegexButton_Click(object sender, RoutedEventArgs e)
    {
        ApplyRegexMode();
        RefreshValidation();
    }

    private void Option_Click(object sender, RoutedEventArgs e)
    {
        _selectedOptions =
            (OptionIgnoreCase.IsChecked == true ? RegexOptions.IgnoreCase : RegexOptions.None) |
            (OptionCultureInvariant.IsChecked == true ? RegexOptions.CultureInvariant : RegexOptions.None) |
            (OptionMultiline.IsChecked == true ? RegexOptions.Multiline : RegexOptions.None) |
            (OptionSingleline.IsChecked == true ? RegexOptions.Singleline : RegexOptions.None) |
            (OptionExplicitCapture.IsChecked == true ? RegexOptions.ExplicitCapture : RegexOptions.None) |
            (OptionIgnorePatternWhitespace.IsChecked == true ? RegexOptions.IgnorePatternWhitespace : RegexOptions.None);

        RefreshValidation();
    }

    private void ActionBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyActionMode();
        RefreshValidation();
    }

    private void CaseBox_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        RefreshValidation();

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        _deleteRequested = true;
        Close();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        if (!OkButton.IsEnabled)
        {
            return;
        }

        var action = (TextRuleAction)ActionBox.SelectedIndex;
        var title = TitleBox.Text.Trim();
        _result = new TextRule(
            _ruleEnabled,
            new TextRuleCondition(
                ConditionBox.Text,
                MatchCaseButton.IsChecked == true,
                RegexButton.IsChecked == true,
                _selectedOptions),
            action,
            action == TextRuleAction.ReplaceText ? ReplacementBox.Text : null,
            action == TextRuleAction.ChangeCase ? (TextCaseVariant)CaseBox.SelectedIndex : null,
            title.Length > 0 ? title : null);

        Close();
    }

    private void ApplyRegexMode()
    {
        var isRegex = RegexButton.IsChecked == true;
        MatchCaseButton.Visibility = isRegex ? Visibility.Collapsed : Visibility.Visible;
        RegexOptionsButton.Visibility = isRegex ? Visibility.Visible : Visibility.Collapsed;
        ResizeToContent();
    }

    private void ApplyActionMode()
    {
        var action = (TextRuleAction)ActionBox.SelectedIndex;
        var showReplacement = action == TextRuleAction.ReplaceText;
        var showCase = action == TextRuleAction.ChangeCase;
        ReplacementLabel.Visibility = showReplacement ? Visibility.Visible : Visibility.Collapsed;
        ReplacementBox.Visibility = showReplacement ? Visibility.Visible : Visibility.Collapsed;
        CaseLabel.Visibility = showCase ? Visibility.Visible : Visibility.Collapsed;
        CaseBox.Visibility = showCase ? Visibility.Visible : Visibility.Collapsed;
        ResizeToContent();
    }

    private void ApplyOptionChecks()
    {
        OptionIgnoreCase.IsChecked = _selectedOptions.HasFlag(RegexOptions.IgnoreCase);
        OptionCultureInvariant.IsChecked = _selectedOptions.HasFlag(RegexOptions.CultureInvariant);
        OptionMultiline.IsChecked = _selectedOptions.HasFlag(RegexOptions.Multiline);
        OptionSingleline.IsChecked = _selectedOptions.HasFlag(RegexOptions.Singleline);
        OptionExplicitCapture.IsChecked = _selectedOptions.HasFlag(RegexOptions.ExplicitCapture);
        OptionIgnorePatternWhitespace.IsChecked = _selectedOptions.HasFlag(RegexOptions.IgnorePatternWhitespace);
    }

    private void RefreshValidation()
    {
        var message = TextRuleValidator.Validate(
            ConditionBox.Text,
            RegexButton.IsChecked == true,
            _selectedOptions,
            (TextRuleAction)ActionBox.SelectedIndex,
            ReplacementBox.Text);

        ValidationMessage.Text = message ?? string.Empty;
        ValidationMessage.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        OkButton.IsEnabled = message is null;
        ResizeToContent();
    }
}
