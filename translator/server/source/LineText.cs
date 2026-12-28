using System.Text;
using System.Text.RegularExpressions;

namespace Translator;

/// <param name="From">The language that the service detected.</param>
public sealed record Translation(string Text, string From)
{
    /// <summary>The translation of a line, or null when it tells the reader nothing new.</summary>
    public static Translation? Of(string line, string language, string detected, string answer)
    {
        var text = LineText.Clean(answer);

        return !LineText.IsVisible(text) || LineText.SameLanguage(language, detected) || text.Equals(LineText.Clean(line), StringComparison.OrdinalIgnoreCase)
            ? null
            : new Translation(text, detected);
    }
}

public static partial class LineText
{
    /// <summary>No line with fewer letters goes to Azure.</summary>
    public const int FewestLetters = 2;

    private const int LongestTranslation = 1000;

    /// <summary>Letters that draw as an empty place.</summary>
    private static readonly int[] BlankLetters = [0x115F, 0x1160, 0x2800, 0x3164, 0xFFA0];

    /// <summary>False for a command and for a line without a word, such as a number or a smiley.</summary>
    public static bool HasWords(string line) => !line.StartsWith(':') && line.EnumerateRunes().Count(Rune.IsLetter) >= FewestLetters;

    /// <summary>One line of plain text without spaces around it and without hidden characters, short enough for a chat bubble.</summary>
    public static string Clean(string text) => Cut(Breaks().Replace(WithoutHidden(text), " ").Trim(), LongestTranslation).TrimEnd();

    public static string WithoutHidden(string text) => Hidden().Replace(text, "");

    /// <summary>False for a text that shows as nothing, such as joiners or blank letters alone.</summary>
    public static bool IsVisible(string text) => text.EnumerateRunes().Any(rune =>
        !BlankLetters.Contains(rune.Value) && (Rune.IsLetterOrDigit(rune) || Rune.IsNumber(rune) || Rune.IsPunctuation(rune) || Rune.IsSymbol(rune)));

    /// <summary>The line without spaces around it and with one space between words, so that extra spaces do not make another line.</summary>
    public static string OneSpaced(string line) => Spaces().Replace(line, " ").Trim();

    /// <summary>Cuts a text without splitting a character that takes two places.</summary>
    public static string Cut(string text, int longest) =>
        text.Length <= longest ? text : text[..(char.IsHighSurrogate(text[longest - 1]) ? longest - 1 : longest)];

    /// <summary>A code without a second part stands for every writing of its language: <c>zh</c> is <c>zh-Hans</c>, but <c>zh-Hans</c> is not <c>zh-Hant</c>.</summary>
    public static bool SameLanguage(string one, string other)
    {
        var (first, second) = (one.Split('-', 2), other.Split('-', 2));

        return one.Equals(other, StringComparison.OrdinalIgnoreCase)
            || (first.Length == 1 || second.Length == 1) && first[0].Equals(second[0], StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsLanguageCode(string text) => LanguageCode().IsMatch(text);

    [GeneratedRegex(@"^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}\z")]
    private static partial Regex LanguageCode();

    [GeneratedRegex(@"[\p{Cc}\p{Zl}\p{Zp}]+")]
    private static partial Regex Breaks();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    // The joiners U+200C and U+200D are not here, because some scripts and emoji need them.
    [GeneratedRegex(@"[\u202A-\u202E\u2066-\u2069\u200E\u200F\u061C\u200B\u2060\uFEFF]")]
    private static partial Regex Hidden();
}
