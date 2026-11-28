using SubExtractor.Core.Extraction;

namespace SubExtractor.Core.Tests;

public class TextCaseTests
{
    [Theory]
    [InlineData(TextCaseVariant.LowerCaseWords, "hello, world!")]
    [InlineData(TextCaseVariant.FirstWordCapitalized, "Hello, world!")]
    [InlineData(TextCaseVariant.CapitalizedWords, "Hello, World!")]
    [InlineData(TextCaseVariant.UpperCaseWords, "HELLO, WORLD!")]
    public void Variants_transform_text(TextCaseVariant variant, string expected) =>
        Assert.Equal(expected, TextCase.Transform("hello, world!", variant));

    [Fact]
    public void Capitalized_words_treat_hyphens_as_word_boundaries() =>
        Assert.Equal("Jean-Luc Picard", TextCase.Transform("jean-luc picard", TextCaseVariant.CapitalizedWords));

    [Fact]
    public void Capitalized_words_keep_apostrophes_inside_the_word() =>
        Assert.Equal("Don't Stop", TextCase.Transform("don't stop", TextCaseVariant.CapitalizedWords));

    [Fact]
    public void First_word_capitalized_lowercases_the_rest() =>
        Assert.Equal("Jean-Luc picard", TextCase.Transform("jean-luc PICARD", TextCaseVariant.FirstWordCapitalized));

    [Fact]
    public void First_word_capitalized_skips_leading_dash_and_space() =>
        Assert.Equal("— Hello there", TextCase.Transform("— hello there", TextCaseVariant.FirstWordCapitalized));

    [Fact]
    public void First_word_capitalized_skips_leading_hyphen_space() =>
        Assert.Equal("- Hello", TextCase.Transform("- hello", TextCaseVariant.FirstWordCapitalized));

    [Fact]
    public void First_word_capitalized_uppercases_first_word_after_leading_whitespace() =>
        Assert.Equal("  Текст субтитров", TextCase.Transform("  ТЕКСТ СУБТИТРОВ", TextCaseVariant.FirstWordCapitalized));

    [Fact]
    public void Capitalized_words_uppercase_the_first_letter_of_the_word() =>
        Assert.Equal("Втф-Копс", TextCase.Transform("ВТФ-КОПС", TextCaseVariant.CapitalizedWords));

    [Fact]
    public void Em_dash_is_a_word_boundary() =>
        Assert.Equal("—Hello There", TextCase.Transform("—hello there", TextCaseVariant.CapitalizedWords));

    [Theory]
    [InlineData(TextCaseVariant.LowerCaseWords)]
    [InlineData(TextCaseVariant.FirstWordCapitalized)]
    [InlineData(TextCaseVariant.CapitalizedWords)]
    [InlineData(TextCaseVariant.UpperCaseWords)]
    public void Empty_text_stays_empty(TextCaseVariant variant) =>
        Assert.Equal("", TextCase.Transform("", variant));
}
