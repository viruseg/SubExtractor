using System.ComponentModel;
using Microsoft.UI.Xaml;
using SubExtractor.Core.Extraction;

namespace SubExtractor.Views;

public sealed class TextRuleRow : INotifyPropertyChanged
{
    private TextRule _rule;

    public TextRuleRow(TextRule rule)
    {
        _rule = rule;
        Summary = Summarize(rule);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public TextRule Rule => _rule;

    public string Summary { get; }

    public string TitlePrefix => _rule.Title is null ? string.Empty : $"{_rule.Title}:";

    public Visibility TitleVisibility => _rule.Title is null ? Visibility.Collapsed : Visibility.Visible;

    public double RowOpacity => _rule.Enabled ? 1.0 : 0.5;

    public bool Enabled
    {
        get => _rule.Enabled;
        set
        {
            if (_rule.Enabled == value)
            {
                return;
            }

            _rule = _rule with { Enabled = value };
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RowOpacity)));
        }
    }

    public static string Summarize(TextRule rule)
    {
        var condition = rule.Condition.IsRegex
            ? $"{rule.Condition.Pattern} .*"
            : rule.Condition.MatchCase ? $"{rule.Condition.Pattern} Cc" : rule.Condition.Pattern;

        return rule.Action switch
        {
            TextRuleAction.ReplaceText => $"{condition} → Replace with \"{rule.Replacement ?? ""}\"",
            TextRuleAction.DeleteLine => $"{condition} → Delete line",
            TextRuleAction.ChangeCase => $"{condition} → Change case: {VariantText(rule.CaseVariant!.Value)}",
            _ => condition,
        };
    }

    private static string VariantText(TextCaseVariant variant) =>
        variant switch
        {
            TextCaseVariant.LowerCaseWords => "lower case words",
            TextCaseVariant.FirstWordCapitalized => "First word capitalized",
            TextCaseVariant.CapitalizedWords => "Capitalized Words",
            _ => "UPPER CASE WORDS",
        };
}
