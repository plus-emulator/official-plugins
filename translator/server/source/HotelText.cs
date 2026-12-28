using System.Text;
using System.Text.RegularExpressions;

namespace Translator;

/// <summary>The rules for hotel texts. They follow the rules of the client, which draws these texts as HTML and drops a replacement that breaks one.</summary>
public static partial class HotelText
{
    public const int LongestSource = 4000;

    /// <summary>False for a text that the client uses as a value, such as an address, and for a text whose tags are not safe to tell from its words.</summary>
    public static bool CanTranslate(string text)
    {
        if (text.Length > LongestSource || !text.EnumerateRunes().Any(Rune.IsLetter) || Logic().IsMatch(text)) {
            return false;
        }

        var words = Tag().Split(text);

        return !IsCode(string.Concat(words).Trim()) && !words.Any(OpenTag().IsMatch) && Tag().Matches(text).Count(tag => Link().IsMatch(tag.Value)) < 2;
    }

    /// <summary>A path, a file name or a code.</summary>
    private static bool IsCode(string words) => words.AsSpan().ContainsAny('/', '_') && !words.Any(char.IsWhiteSpace);

    /// <summary>Values that the client opens, parses or uses as a command.</summary>
    [GeneratedRegex(@"^[\s\p{C}]*(?:event:|https?://|[/:])|\$\{|%\{|<!", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Logic();

    [GeneratedRegex(@"</?[a-zA-Z][a-zA-Z0-9]*(?:\s+[a-zA-Z][a-zA-Z-]*(?:\s*=\s*(?:""[^""<>]*""|'[^'<>]*'|[^\s""'<>=`]+))?)*\s*/?>")]
    private static partial Regex Tag();

    /// <summary>A <c>&lt;</c> that starts a tag, or that can start one when more text comes after it.</summary>
    [GeneratedRegex(@"<(?![\s0-9=<-])")]
    private static partial Regex OpenTag();

    /// <summary>Two links in one text could trade their words, so that a link says something else than it does.</summary>
    [GeneratedRegex(@"^<[aA][\s>]")]
    private static partial Regex Link();
}
