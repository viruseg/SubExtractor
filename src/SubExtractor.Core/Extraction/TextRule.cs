using System.Text.RegularExpressions;

namespace SubExtractor.Core.Extraction;

public enum TextRuleAction
{
    ReplaceText,
    DeleteLine,
    ChangeCase,
}

public enum TextCaseVariant
{
    LowerCaseWords,
    FirstWordCapitalized,
    CapitalizedWords,
    UpperCaseWords,
}

public sealed record TextRuleCondition(
    string Pattern,
    bool MatchCase,
    bool IsRegex,
    RegexOptions RegexOptions);

public sealed record TextRule(
    bool Enabled,
    TextRuleCondition Condition,
    TextRuleAction Action,
    string? Replacement,
    TextCaseVariant? CaseVariant,
    string? Title = null);
