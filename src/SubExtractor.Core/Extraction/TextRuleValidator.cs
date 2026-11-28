using System.Text.RegularExpressions;

namespace SubExtractor.Core.Extraction;

public static class TextRuleValidator
{
    public static string? Validate(
        string? conditionPattern,
        bool isRegex,
        RegexOptions options,
        TextRuleAction action,
        string? replacement)
    {
        if (string.IsNullOrWhiteSpace(conditionPattern))
        {
            return "Condition is required.";
        }

        if (!isRegex)
        {
            return null;
        }

        Regex regex;
        try
        {
            regex = new Regex(conditionPattern, options);
        }
        catch (ArgumentException exception)
        {
            return $"Invalid regex: {exception.Message}";
        }

        if (action == TextRuleAction.ReplaceText)
        {
            try
            {
                regex.Replace(string.Empty, replacement ?? "");
            }
            catch (ArgumentException)
            {
                return "Invalid replacement.";
            }
        }

        return null;
    }
}
