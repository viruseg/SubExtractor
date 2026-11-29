using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SubExtractor.Core.Extraction;

public static class TextRuleJson
{
    public static string Serialize(IReadOnlyList<TextRule> rules)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartArray();
            foreach (var rule in rules)
            {
                writer.WriteStartObject();
                writer.WriteBoolean("enabled", rule.Enabled);
                writer.WriteStartObject("condition");
                writer.WriteString("pattern", rule.Condition.Pattern);
                writer.WriteBoolean("matchCase", rule.Condition.MatchCase);
                writer.WriteBoolean("regex", rule.Condition.IsRegex);
                if (rule.Condition.IsRegex)
                {
                    writer.WriteString("regexOptions", rule.Condition.RegexOptions.ToString());
                }

                writer.WriteEndObject();
                writer.WriteString("action", rule.Action.ToString());
                if (rule.Action == TextRuleAction.ReplaceText)
                {
                    writer.WriteString("replacement", rule.Replacement ?? "");
                }

                if (rule.Action == TextRuleAction.ChangeCase)
                {
                    writer.WriteString("caseVariant", rule.CaseVariant?.ToString());
                }

                if (!string.IsNullOrWhiteSpace(rule.Title))
                {
                    writer.WriteString("title", rule.Title);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static IReadOnlyList<TextRule> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var rules = new List<TextRule>();
            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (element.ValueKind == JsonValueKind.Object && TryReadRule(element, out var rule))
                {
                    rules.Add(rule);
                }
            }

            return rules;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool TryReadRule(JsonElement element, [NotNullWhen(true)] out TextRule? rule)
    {
        rule = null;

        var pattern = element.TryGetProperty("condition", out var condition) &&
                      condition.ValueKind == JsonValueKind.Object &&
                      condition.TryGetProperty("pattern", out var patternElement) &&
                      patternElement.ValueKind == JsonValueKind.String
            ? patternElement.GetString()
            : null;
        if (string.IsNullOrEmpty(pattern))
        {
            return false;
        }

        if (!element.TryGetProperty("action", out var actionElement) ||
            actionElement.ValueKind != JsonValueKind.String ||
            !Enum.TryParse(actionElement.GetString(), out TextRuleAction action))
        {
            return false;
        }

        var matchCase = condition.TryGetProperty("matchCase", out var matchCaseElement) &&
                        matchCaseElement.ValueKind == JsonValueKind.True;
        var isRegex = condition.TryGetProperty("regex", out var regexElement) &&
                      regexElement.ValueKind == JsonValueKind.True;

        var options = RegexOptions.None;
        if (isRegex &&
            (!condition.TryGetProperty("regexOptions", out var optionsElement) ||
             optionsElement.ValueKind != JsonValueKind.String ||
             !Enum.TryParse(optionsElement.GetString(), out options)))
        {
            return false;
        }

        string? replacement = null;
        TextCaseVariant? caseVariant = null;
        if (action == TextRuleAction.ReplaceText)
        {
            if (!element.TryGetProperty("replacement", out var replacementElement) ||
                replacementElement.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            replacement = replacementElement.GetString();
        }
        else if (action == TextRuleAction.ChangeCase)
        {
            if (!element.TryGetProperty("caseVariant", out var variantElement) ||
                variantElement.ValueKind != JsonValueKind.String ||
                !Enum.TryParse(variantElement.GetString(), out TextCaseVariant variant))
            {
                return false;
            }

            caseVariant = variant;
        }

        var enabled = !element.TryGetProperty("enabled", out var enabledElement) ||
                      enabledElement.ValueKind != JsonValueKind.False;

        var title = element.TryGetProperty("title", out var titleElement) &&
                    titleElement.ValueKind == JsonValueKind.String
            ? titleElement.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(title))
        {
            title = null;
        }

        rule = new TextRule(
            enabled,
            new TextRuleCondition(pattern, matchCase, isRegex, options),
            action,
            replacement,
            caseVariant,
            title);

        return true;
    }
}
