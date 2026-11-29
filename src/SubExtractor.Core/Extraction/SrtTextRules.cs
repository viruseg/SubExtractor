using System.Text;
using System.Text.RegularExpressions;

namespace SubExtractor.Core.Extraction;

public static class SrtTextRules
{
    private static readonly Regex TimestampLine = new(
        @"^\s*-?\d+:\d{2}:\d{2}[,.]\d{3}\s*-->\s*-?\d+:\d{2}:\d{2}[,.]\d{3}.*$",
        RegexOptions.Compiled);

    private static readonly Regex CueStart = new(@"^(-?\d+:\d{2}:\d{2})", RegexOptions.Compiled);

    public static string Apply(string content, IReadOnlyList<TextRule> rules, ITextRuleSink? sink = null)
    {
        var pipeline = BuildPipeline(rules);
        if (pipeline.Count == 0)
        {
            return content;
        }

        var lines = SplitLines(content);
        var output = new List<Line>(lines.Count);

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            output.Add(line);

            if (!TimestampLine.IsMatch(line.Text))
            {
                continue;
            }

            var textStart = index + 1;
            var textEnd = textStart;
            while (textEnd < lines.Count && !IsBlank(lines[textEnd].Text))
            {
                textEnd++;
            }

            if (textEnd == textStart)
            {
                continue;
            }

            var cueStart = CueStart.Match(line.Text) is { Success: true } match
                ? match.Groups[1].Value
                : null;

            var remaining = ProcessTextLines(lines, textStart, textEnd, pipeline, cueStart, sink);
            if (remaining.Count > 0)
            {
                output.AddRange(remaining);
            }
            else
            {
                var nextIsBlank = textEnd < lines.Count && IsBlank(lines[textEnd].Text);
                if (!nextIsBlank)
                {
                    output.Add(new Line(string.Empty, line.Ending.Length > 0 ? line.Ending : "\n"));
                }
            }

            index = textEnd - 1;
        }

        return string.Concat(output.Select(line => line.Text + line.Ending));
    }

    public static void ApplyFile(
        string path,
        IReadOnlyList<TextRule> rules,
        ITextRuleSink? sink = null,
        string? displayPath = null)
    {
        if (rules.Count == 0)
        {
            return;
        }

        sink?.FileStarted(displayPath ?? path);
        var bytes = File.ReadAllBytes(path);
        var (encoding, preambleLength) = SrtFileEncoding.Detect(bytes);
        var content = encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength);
        var cleaned = Apply(content, rules, sink);
        if (cleaned == content)
        {
            sink?.FileFinished(changed: false);
            return;
        }

        var output = encoding.GetBytes(cleaned);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(bytes, 0, preambleLength);
        stream.Write(output, 0, output.Length);
        sink?.FileFinished(changed: true);
    }

    private static List<PipelineStep> BuildPipeline(IReadOnlyList<TextRule> rules)
    {
        var steps = new List<PipelineStep>();
        foreach (var rule in rules)
        {
            if (!rule.Enabled ||
                string.IsNullOrWhiteSpace(rule.Condition.Pattern) ||
                (rule.Action == TextRuleAction.ChangeCase && rule.CaseVariant is null))
            {
                continue;
            }

            Regex? regex = null;
            if (rule.Condition.IsRegex)
            {
                try
                {
                    regex = new Regex(rule.Condition.Pattern, rule.Condition.RegexOptions);
                }
                catch (ArgumentException)
                {
                    continue;
                }
            }

            steps.Add(new PipelineStep(rule, regex));
        }

        return steps;
    }

    private static List<Line> ProcessTextLines(
        List<Line> lines,
        int start,
        int end,
        List<PipelineStep> pipeline,
        string? cueStart,
        ITextRuleSink? sink)
    {
        var result = new List<Line>(end - start);
        for (var index = start; index < end; index++)
        {
            var before = lines[index].Text;
            var text = before;
            var removed = false;
            foreach (var step in pipeline)
            {
                if (!Matches(text, step))
                {
                    continue;
                }

                if (step.Rule.Action == TextRuleAction.DeleteLine)
                {
                    removed = true;
                    break;
                }

                text = step.Rule.Action == TextRuleAction.ReplaceText
                    ? ReplaceMatches(text, step)
                    : TransformMatches(text, step);

                if (text.Length == 0)
                {
                    removed = true;
                    break;
                }
            }

            if (removed)
            {
                sink?.LineDeleted(cueStart, before);
                continue;
            }

            if (!string.Equals(text, before, StringComparison.Ordinal))
            {
                sink?.LineReplaced(cueStart, before, text);
            }

            result.Add(new Line(text, lines[index].Ending));
        }

        return result;
    }

    private static bool Matches(string text, PipelineStep step) =>
        step.Regex is { } regex
            ? regex.IsMatch(text)
            : text.Contains(step.Rule.Condition.Pattern, Comparison(step.Rule.Condition));

    private static string ReplaceMatches(string text, PipelineStep step) =>
        step.Regex is { } regex
            ? regex.Replace(text, step.Rule.Replacement ?? "")
            : text.Replace(
                step.Rule.Condition.Pattern,
                step.Rule.Replacement ?? "",
                Comparison(step.Rule.Condition));

    private static string TransformMatches(string text, PipelineStep step)
    {
        var variant = step.Rule.CaseVariant!.Value;
        var builder = new StringBuilder(text.Length);
        var cursor = 0;

        if (step.Regex is { } regex)
        {
            foreach (Match match in regex.Matches(text))
            {
                builder.Append(text, cursor, match.Index - cursor);
                builder.Append(TextCase.Transform(match.Value, variant));
                cursor = match.Index + match.Length;
            }
        }
        else
        {
            var pattern = step.Rule.Condition.Pattern;
            int found;
            while ((found = text.IndexOf(pattern, cursor, Comparison(step.Rule.Condition))) >= 0)
            {
                builder.Append(text, cursor, found - cursor);
                builder.Append(TextCase.Transform(text.Substring(found, pattern.Length), variant));
                cursor = found + pattern.Length;
            }
        }

        builder.Append(text[cursor..]);
        return builder.ToString();
    }

    private static StringComparison Comparison(TextRuleCondition condition) =>
        condition.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private static List<Line> SplitLines(string content)
    {
        var lines = new List<Line>();
        var index = 0;

        while (index < content.Length)
        {
            var start = index;
            while (index < content.Length && content[index] is not ('\r' or '\n'))
            {
                index++;
            }

            var text = content[start..index];
            var ending = string.Empty;

            if (index < content.Length)
            {
                if (content[index] == '\r' && index + 1 < content.Length && content[index + 1] == '\n')
                {
                    ending = "\r\n";
                    index += 2;
                }
                else
                {
                    ending = content[index].ToString();
                    index++;
                }
            }

            lines.Add(new Line(text, ending));
        }

        return lines;
    }

    private static bool IsBlank(string text) => string.IsNullOrWhiteSpace(text);

    private sealed record PipelineStep(TextRule Rule, Regex? Regex);

    private readonly record struct Line(string Text, string Ending);
}
