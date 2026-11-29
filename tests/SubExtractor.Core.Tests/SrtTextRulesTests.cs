using System.Text.RegularExpressions;
using SubExtractor.Core.Extraction;
using SubExtractor.Core.Tests.TestHelpers;

namespace SubExtractor.Core.Tests;

public class SrtTextRulesTests
{
    private const string Header = "1\n00:00:11,052 --> 00:00:12,251\n";

    private static TextRule Rule(
        string pattern,
        TextRuleAction action = TextRuleAction.ReplaceText,
        string replacement = "",
        bool matchCase = false,
        bool isRegex = false,
        RegexOptions options = RegexOptions.IgnoreCase,
        TextCaseVariant? caseVariant = null,
        bool enabled = true) =>
        new(
            enabled,
            new TextRuleCondition(pattern, matchCase, isRegex, options),
            action,
            replacement,
            caseVariant);

    [Fact]
    public void No_rules_returns_content_unchanged()
    {
        var content = Header + "Текст субтитров\n";

        Assert.Equal(content, SrtTextRules.Apply(content, []));
    }

    [Fact]
    public void Contains_match_replaces_every_fragment()
    {
        var content = Header + "abc ABC abc\n";

        var result = SrtTextRules.Apply(content, [Rule("abc", replacement: "x")]);

        Assert.Equal(Header + "x x x\n", result);
    }

    [Fact]
    public void Match_case_condition_matches_exactly()
    {
        var content = Header + "abc ABC abc\n";

        var result = SrtTextRules.Apply(content, [Rule("abc", replacement: "x", matchCase: true)]);

        Assert.Equal(Header + "x ABC x\n", result);
    }

    [Fact]
    public void Regex_replace_with_group_substitution()
    {
        var content = Header + "Love all love\n";

        var result = SrtTextRules.Apply(
            content,
            [Rule("l(ove)", replacement: "<$1>", isRegex: true, options: RegexOptions.IgnoreCase)]);

        Assert.Equal(Header + "<ove> all <ove>\n", result);
    }

    [Fact]
    public void Regex_metacharacters_are_literal_without_regex()
    {
        var content = Header + "hello{\\an8}world\n";
        var other = Header + "axb\n";

        var result = SrtTextRules.Apply(content, [Rule(@"{\an8}")]);
        var noMatch = SrtTextRules.Apply(other, [Rule("a.b")]);

        Assert.Equal(Header + "helloworld\n", result);
        Assert.Equal(other, noMatch);
    }

    [Fact]
    public void Dollar_in_replacement_is_literal_without_regex()
    {
        var content = Header + "a\n";

        var result = SrtTextRules.Apply(content, [Rule("a", replacement: "$1")]);

        Assert.Equal(Header + "$1\n", result);
    }

    [Fact]
    public void Regex_options_none_matches_case_sensitively()
    {
        var content = Header + "abc ABC\n";

        var result = SrtTextRules.Apply(
            content,
            [Rule("ABC", replacement: "x", isRegex: true, options: RegexOptions.None)]);

        Assert.Equal(Header + "abc x\n", result);
    }

    [Fact]
    public void Change_case_applies_to_every_fragment()
    {
        var content = Header + "cat and CAT\n";

        var result = SrtTextRules.Apply(
            content,
            [Rule("cat", action: TextRuleAction.ChangeCase, caseVariant: TextCaseVariant.CapitalizedWords)]);

        Assert.Equal(Header + "Cat and Cat\n", result);
    }

    [Fact]
    public void Delete_line_stops_remaining_rules()
    {
        var content = Header + "x y\n";
        var rules = new[] { Rule("x", action: TextRuleAction.DeleteLine), Rule("y", replacement: "z") };

        Assert.Equal(Header + "\n", SrtTextRules.Apply(content, rules));
    }

    [Fact]
    public void Rules_see_the_previous_result()
    {
        var content = Header + "x\n";
        var forward = new[] { Rule("x", replacement: "y"), Rule("y", action: TextRuleAction.DeleteLine) };
        var backward = new[] { Rule("y", action: TextRuleAction.DeleteLine), Rule("x", replacement: "y") };

        Assert.Equal(Header + "\n", SrtTextRules.Apply(content, forward));
        Assert.Equal(Header + "y\n", SrtTextRules.Apply(content, backward));
    }

    [Fact]
    public void Disabled_rules_are_skipped()
    {
        var content = Header + "Текст субтитров\n";

        var result = SrtTextRules.Apply(
            content,
            [Rule("Текст", action: TextRuleAction.DeleteLine, enabled: false)]);

        Assert.Equal(content, result);
    }

    [Fact]
    public void Regex_with_uncompilable_pattern_is_skipped()
    {
        var content = Header + "Текст субтитров\n";

        var result = SrtTextRules.Apply(content, [Rule("(", isRegex: true)]);

        Assert.Equal(content, result);
    }

    [Fact]
    public void Line_becoming_empty_is_removed()
    {
        var content = Header + "Текст\n\n2\n00:00:13,000 --> 00:00:14,000\nОсталось\n";

        var result = SrtTextRules.Apply(content, [Rule("Текст")]);

        Assert.Equal("1\n00:00:11,052 --> 00:00:12,251\n\n2\n00:00:13,000 --> 00:00:14,000\nОсталось\n", result);
    }

    [Theory]
    [InlineData("Текст субтитров", "текст субтитров")]
    [InlineData("  ТЕКСТ СУБТИТРОВ  ", "ТЕКСТ СУБТИТРОВ")]
    public void Removing_all_text_lines_removes_the_cue(string text, string pattern)
    {
        var content = Header + text + "\n";

        var result = SrtTextRules.Apply(content, [Rule(pattern, action: TextRuleAction.DeleteLine)]);

        Assert.Equal(Header + "\n", result);
    }

    [Fact]
    public void Timestamps_and_blank_lines_are_untouched()
    {
        var content = Header + "Текст\n";

        var result = SrtTextRules.Apply(content, [Rule("-->", action: TextRuleAction.DeleteLine)]);

        Assert.Equal(content, result);
    }

    [Fact]
    public void Mixed_line_endings_are_preserved()
    {
        var content = "1\r\n00:00:11,052 --> 00:00:12,251\r\nabc\r\n\r\n2\n00:00:13,000 --> 00:00:14,000\nabc\n";
        var expected = "1\r\n00:00:11,052 --> 00:00:12,251\r\nx\r\n\r\n2\n00:00:13,000 --> 00:00:14,000\nx\n";

        var result = SrtTextRules.Apply(content, [Rule("abc", replacement: "x")]);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Replaced_line_reports_before_after_and_cue_start()
    {
        var sink = new RecordingTextRuleSink();

        SrtTextRules.Apply(Header + "abc ABC abc\n", [Rule("abc", replacement: "x")], sink);

        Assert.Equal(["LineReplaced:[00:00:11]abc ABC abc|x x x"], sink.Events);
    }

    [Fact]
    public void Deleted_line_reports_the_original_text()
    {
        var sink = new RecordingTextRuleSink();

        SrtTextRules.Apply(Header + "x y\n", [Rule("x", action: TextRuleAction.DeleteLine)], sink);

        Assert.Equal(["LineDeleted:[00:00:11]x y"], sink.Events);
    }

    [Fact]
    public void Pipeline_line_yields_one_event_with_final_text()
    {
        var sink = new RecordingTextRuleSink();

        SrtTextRules.Apply(
            Header + "x\n",
            [Rule("x", replacement: "y"), Rule("y", replacement: "z")],
            sink);

        Assert.Equal(["LineReplaced:[00:00:11]x|z"], sink.Events);
    }

    [Fact]
    public void Line_deleted_by_a_later_rule_reports_the_original_text()
    {
        var sink = new RecordingTextRuleSink();

        SrtTextRules.Apply(
            Header + "x\n",
            [Rule("x", replacement: "y"), Rule("y", action: TextRuleAction.DeleteLine)],
            sink);

        Assert.Equal(["LineDeleted:[00:00:11]x"], sink.Events);
    }

    [Fact]
    public void Unchanged_line_reports_nothing()
    {
        var sink = new RecordingTextRuleSink();

        SrtTextRules.Apply(Header + "abc\n", [Rule("abc", replacement: "abc")], sink);

        Assert.Empty(sink.Events);
    }

    [Fact]
    public void No_rules_reports_nothing()
    {
        var sink = new RecordingTextRuleSink();

        SrtTextRules.Apply(Header + "abc\n", [], sink);

        Assert.Empty(sink.Events);
    }

    [Theory]
    [InlineData("100:00:11,052 --> 00:00:12,251", "100:00:11")]
    [InlineData("-1:00:11,052 --> 00:00:12,251", "-1:00:11")]
    public void Cue_start_keeps_multi_digit_and_negative_hours(string timestamp, string cueStart)
    {
        var sink = new RecordingTextRuleSink();
        var content = $"1\n{timestamp}\nabc\n";

        SrtTextRules.Apply(content, [Rule("abc", replacement: "x")], sink);

        Assert.Equal([$"LineReplaced:[{cueStart}]abc|x"], sink.Events);
    }

    [Fact]
    public void ApplyFile_reports_started_and_finished()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "movie.srt");
        File.WriteAllText(path, Header + "abc\n");
        var sink = new RecordingTextRuleSink();

        SrtTextRules.ApplyFile(path, [Rule("abc", replacement: "x")], sink);

        Assert.Equal(
            [$"FileStarted:{path}", "LineReplaced:[00:00:11]abc|x", "FileFinished:True"],
            sink.Events);
        Assert.Equal(Header + "x\n", File.ReadAllText(path));
    }

    [Fact]
    public void ApplyFile_unchanged_content_reports_finished_false()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "movie.srt");
        var content = Header + "abc\n";
        File.WriteAllText(path, content);
        var sink = new RecordingTextRuleSink();

        SrtTextRules.ApplyFile(path, [Rule("nope")], sink);

        Assert.Equal([$"FileStarted:{path}", "FileFinished:False"], sink.Events);
        Assert.Equal(content, File.ReadAllText(path));
    }

    [Fact]
    public void ApplyFile_reports_display_path_when_given()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "movie.srt");
        File.WriteAllText(path, Header + "abc\n");
        var sink = new RecordingTextRuleSink();

        SrtTextRules.ApplyFile(path, [Rule("abc", replacement: "x")], sink, displayPath: @"C:\x\movie.srt");

        Assert.Equal("FileStarted:C:\\x\\movie.srt", sink.Events[0]);
    }

    [Fact]
    public void ApplyFile_without_rules_reports_nothing()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "movie.srt");
        var content = Header + "abc\n";
        File.WriteAllText(path, content);
        var sink = new RecordingTextRuleSink();

        SrtTextRules.ApplyFile(path, [], sink);

        Assert.Empty(sink.Events);
        Assert.Equal(content, File.ReadAllText(path));
    }
}
