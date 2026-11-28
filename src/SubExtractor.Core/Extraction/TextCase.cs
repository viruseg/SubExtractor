using System.Text;

namespace SubExtractor.Core.Extraction;

public static class TextCase
{
    public static string Transform(string text, TextCaseVariant variant)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return variant switch
        {
            TextCaseVariant.LowerCaseWords => MapLetters(text, char.ToLowerInvariant),
            TextCaseVariant.UpperCaseWords => MapLetters(text, char.ToUpperInvariant),
            _ => CapitalizeWords(text, capitalizeEveryWord: variant == TextCaseVariant.CapitalizedWords),
        };
    }

    private static string MapLetters(string text, Func<char, char> map)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            builder.Append(char.IsLetter(character) ? map(character) : character);
        }

        return builder.ToString();
    }

    private static string CapitalizeWords(string text, bool capitalizeEveryWord)
    {
        var builder = new StringBuilder(text.Length);
        var inWord = false;
        var sawWord = false;
        var firstLetterSeen = false;
        var chunkEnded = false;

        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                builder.Append(character);
                inWord = false;
                chunkEnded |= sawWord;
                continue;
            }

            if (IsDash(character))
            {
                builder.Append(character);
                inWord = false;
                continue;
            }

            if (!inWord)
            {
                inWord = true;
                sawWord = true;
                firstLetterSeen = false;
            }

            if (char.IsLetter(character))
            {
                builder.Append(firstLetterSeen || (!capitalizeEveryWord && chunkEnded)
                    ? char.ToLowerInvariant(character)
                    : char.ToUpperInvariant(character));
                firstLetterSeen = true;
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static bool IsDash(char character) => character is '-' or '–' or '—';
}
