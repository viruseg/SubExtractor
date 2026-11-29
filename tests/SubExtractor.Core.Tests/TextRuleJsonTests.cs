using System.Text.RegularExpressions;
using SubExtractor.Core.Extraction;

namespace SubExtractor.Core.Tests;

public class TextRuleJsonTests
{
    private static readonly TextRule[] Rules =
    [
        new(
            false,
            new TextRuleCondition("l(ove)", false, true, RegexOptions.IgnoreCase | RegexOptions.Multiline),
            TextRuleAction.ReplaceText,
            "<$1>",
            null,
            "Openers «love» \"v1\""),
        new(
            true,
            new TextRuleCondition("[A-ZА-Я]{2,}", false, true, RegexOptions.IgnoreCase),
            TextRuleAction.ChangeCase,
            null,
            TextCaseVariant.CapitalizedWords),
        new(
            true,
            new TextRuleCondition("word", true, false, RegexOptions.None),
            TextRuleAction.DeleteLine,
            null,
            null,
            "The word word"),
        new(
            true,
            new TextRuleCondition(@"{\an8}", false, false, RegexOptions.None),
            TextRuleAction.ReplaceText,
            "",
            null),
    ];

    [Fact]
    public void Round_trip_preserves_all_fields()
    {
        var parsed = TextRuleJson.Deserialize(TextRuleJson.Serialize(Rules));

        Assert.Equal(Rules, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"a\":1}")]
    [InlineData("[1]")]
    public void Non_json_value_yields_no_rules(string? json) =>
        Assert.Empty(TextRuleJson.Deserialize(json));

    [Fact]
    public void Unknown_action_skips_only_that_item() =>
        Assert.Equal(
            [Rules[2]],
            TextRuleJson.Deserialize(
                """[{"enabled":true,"condition":{"pattern":"a","matchCase":false,"regex":false},"action":"Banana"},""" +
                RulesJson(Rules[2]) + "]"));

    [Fact]
    public void Missing_pattern_skips_item() =>
        Assert.Empty(TextRuleJson.Deserialize(
            """[{"enabled":true,"condition":{"matchCase":false,"regex":false},"action":"DeleteLine"}]"""));

    [Fact]
    public void Replace_text_without_replacement_skips_item() =>
        Assert.Empty(TextRuleJson.Deserialize(
            """[{"enabled":true,"condition":{"pattern":"a","matchCase":false,"regex":false},"action":"ReplaceText"}]"""));

    [Theory]
    [InlineData("""[{"enabled":true,"condition":{"pattern":"a"},"action":"ChangeCase"}]""")]
    [InlineData("""[{"enabled":true,"condition":{"pattern":"a"},"action":"ChangeCase","caseVariant":"TitleCase"}]""")]
    public void Change_case_without_known_variant_skips_item(string json) =>
        Assert.Empty(TextRuleJson.Deserialize(json));

    [Theory]
    [InlineData("IgnoreCase, Banana")]
    [InlineData(null)]
    public void Unknown_regex_options_skip_item(string? options)
    {
        var optionsJson = options is null ? "null" : $"\"{options}\"";
        var json = "[{\"enabled\":true,\"condition\":{\"pattern\":\"a\",\"regex\":true,\"regexOptions\":" +
                   optionsJson + "},\"action\":\"DeleteLine\"}]";

        Assert.Empty(TextRuleJson.Deserialize(json));
    }

    [Fact]
    public void Valid_regex_options_keep_item()
    {
        var json = "[{\"enabled\":true,\"condition\":{\"pattern\":\"a\",\"regex\":true,\"regexOptions\":\"IgnoreCase\"},\"action\":\"DeleteLine\"}]";

        Assert.Single(TextRuleJson.Deserialize(json));
    }

    [Fact]
    public void Extra_fields_are_ignored() =>
        Assert.Equal(
            [Rules[2]],
            TextRuleJson.Deserialize(
                """[{"note":"x","enabled":true,"condition":{"pattern":"word","matchCase":true,"regex":false,"hint":"y"},"action":"DeleteLine","priority":3,"title":"The word word"}]"""));

    [Fact]
    public void Missing_title_yields_null_title() =>
        Assert.Null(TextRuleJson.Deserialize(
            """[{"enabled":true,"condition":{"pattern":"a","matchCase":false,"regex":false},"action":"DeleteLine"}]""")[0].Title);

    [Fact]
    public void Blank_title_is_normalized_to_null()
    {
        var rule = Rules[2] with { Title = "   " };

        Assert.Null(TextRuleJson.Deserialize(TextRuleJson.Serialize([rule]))[0].Title);
    }

    private static string RulesJson(TextRule rule) => TextRuleJson.Serialize([rule])[1..^1];
}
