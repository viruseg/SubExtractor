using System.Text.RegularExpressions;
using SubExtractor.Core.Extraction;

namespace SubExtractor.Core.Tests;

public class TextRuleValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_condition_is_rejected(string? pattern) =>
        Assert.Equal(
            "Condition is required.",
            TextRuleValidator.Validate(pattern, false, RegexOptions.None, TextRuleAction.DeleteLine, null));

    [Fact]
    public void Uncompilable_regex_is_rejected()
    {
        var message = TextRuleValidator.Validate(
            "(", true, RegexOptions.IgnoreCase, TextRuleAction.DeleteLine, null);

        Assert.StartsWith("Invalid regex:", message);
    }

    [Fact]
    public void Valid_regex_passes() =>
        Assert.Null(TextRuleValidator.Validate(
            "l(ove)", true, RegexOptions.IgnoreCase | RegexOptions.Multiline, TextRuleAction.DeleteLine, null));

    [Theory]
    [InlineData("$1")]
    [InlineData("${")]
    [InlineData("${a b}")]
    [InlineData("$<a>")]
    [InlineData("$$")]
    public void Exotic_substitutions_pass_validation(string replacement) =>
        Assert.Null(TextRuleValidator.Validate(
            "(a)", true, RegexOptions.IgnoreCase, TextRuleAction.ReplaceText, replacement));

    [Fact]
    public void Non_regex_replacement_is_never_validated() =>
        Assert.Null(TextRuleValidator.Validate(
            "a", false, RegexOptions.None, TextRuleAction.ReplaceText, "${"));
}
