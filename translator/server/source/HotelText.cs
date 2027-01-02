using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Translator;

/// <summary>The rules for hotel texts. They follow the rules of the client, which draws these texts as HTML and drops a replacement that breaks one.</summary>
public static partial class HotelText
{
    public const int LongestSource = 4000;

    private const int LongestTranslation = 8000;

    /// <summary>A translation in one message must stay well below the largest message to a client.</summary>
    private const int LargestTranslation = 40_000;

    private const string Percent = "%[a-zA-Z0-9_.-]+%";

    private const string Braces = @"\{[a-zA-Z0-9_.-]+\}";

    /// <summary>The first halves of the Han signs outside the basic plane.</summary>
    private const string FarHan = @"\uD840-\uD8BF";

    /// <summary>Scripts that are written without spaces or that attach particles to a name.</summary>
    private const string UnspacedScripts = @"\p{IsThai}\p{IsLao}\p{IsKhmer}\p{IsMyanmar}\p{IsHiragana}\p{IsKatakana}\p{IsKatakanaPhoneticExtensions}\uFF66-\uFFDC"
        + @"\p{IsHangulJamo}\p{IsHangulCompatibilityJamo}\p{IsHangulSyllables}"
        + @"\p{IsCJKSymbolsandPunctuation}\p{IsCJKUnifiedIdeographsExtensionA}\p{IsCJKUnifiedIdeographs}\p{IsCJKCompatibilityIdeographs}" + FarHan;

    /// <summary>Parameters that are joined like a name, with the short unit after them, such as <c>%from%-%to%</c> and <c>%hours%h</c>. A combining mark is a part of its letter.</summary>
    private const string MarkedPart = "(?:" + Percent + "(?:[a-zA-Z0-9_.-]*" + Percent + ")*|" + Braces + @")(?:[\p{L}\p{Nd}-[" + UnspacedScripts + @"]]{1,3}(?![\p{L}\p{Nd}\p{M}" + FarHan + "]))?";

    /// <summary>
    /// False for a text without a word of its own, for a text that the client uses as a value, such as an address,
    /// for a placeholder of furni, and for a text whose tags are not safe to tell from its words.
    /// </summary>
    public static bool CanTranslate(string text)
    {
        if (text.Length > LongestSource || Logic().IsMatch(text) || Placeholder().IsMatch(text)) {
            return false;
        }

        var (tags, words) = Split(text);

        return words.Any(HasWord) && !IsCode(string.Concat(words).Trim()) && !words.Any(OpenTag().IsMatch) && tags.Count(Link().IsMatch) < 2;
    }

    /// <summary>The text as HTML for Azure, with its parameters marked so that they stay as they are.</summary>
    public static string Prepare(string text)
    {
        var (tags, words) = Split(text);

        if (tags.Count == 0) {
            text = text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        return tags.Count == 0 ? Protect(text) : string.Concat(words.Select((part, index) => Protect(part) + (index < tags.Count ? tags[index] : "")));
    }

    /// <summary>The translation in an answer of Azure to a prepared text, or null when the client cannot show it in the place of the source.</summary>
    public static string? Read(string source, string answer)
    {
        var prepared = Prepare(source);

        if (!IsSameSet(ProtectedNames(prepared), ProtectedNames(answer))) {
            return null;
        }

        var glued = Protected().Matches(prepared).Where(match => Rune.IsLetterOrDigit(SignAfter(prepared, match))).Select(match => match.Groups[1].Value).ToHashSet();
        var plain = Protected().Replace(answer, match =>
        {
            var name = match.Groups[1].Value;

            return !glued.Contains(name) && NeedsSpace(SignAfter(answer, match)) ? name + " " : name;
        });

        return Check(source, Split(source).Tags.Count == 0 ? WebUtility.HtmlDecode(plain) : plain);
    }

    /// <summary>The translation without hidden characters, or null when the client cannot show it in the place of the source.</summary>
    public static string? Check(string source, string translation)
    {
        var text = HiddenReference().Replace(LineText.WithoutHidden(translation), "");
        var (sourceTags, _) = Split(source);
        var (tags, words) = Split(text);
        var usable = text != source
            && LineText.IsVisible(WebUtility.HtmlDecode(string.Concat(words)))
            && text.Length <= Math.Min(LongestTranslation, 5 * source.Length + 40)
            && JsonBytes(text) <= LargestTranslation
            && !IsAddress(text)
            && !WebUtility.HtmlDecode(text).Any(IsControl)
            && !HiddenReference().IsMatch(text)
            && HasOnlyReferencesOf(source, text)
            && tags.SequenceEqual(sourceTags)
            && !words.Any(OpenTag().IsMatch)
            && text.AsSpan().Count('<') <= source.AsSpan().Count('<')
            && text.AsSpan().Count('{') <= source.AsSpan().Count('{')
            && IsSameSet(Names(source), Names(text))
            && LineBreak().Count(text) <= LineBreak().Count(source);

        return usable ? text : null;
    }

    /// <summary>The size of the text in a message to a client.</summary>
    public static int JsonBytes(string text) => JsonSerializer.SerializeToUtf8Bytes(text).Length;

    private static (List<string> Tags, string[] Words) Split(string text) => (Tag().Matches(text).Select(tag => tag.Value).ToList(), Tag().Split(text));

    private static string Protect(string words) => Parameter().Replace(words, "<span class=\"notranslate\">$0</span>");

    private static bool HasWord(string words) => Parameter().Replace(words, "").EnumerateRunes().Any(Rune.IsLetter);

    private static IEnumerable<string> ProtectedNames(string html) => Protected().Matches(html).Select(match => match.Groups[1].Value);

    private static Rune SignAfter(string html, Match match)
    {
        Rune.DecodeFromUtf16(html.AsSpan(match.Index + match.Length), out var sign, out _);

        return sign;
    }

    private static bool NeedsSpace(Rune sign) => Rune.IsLetterOrDigit(sign) && !Unspaced().IsMatch(sign.ToString());

    private static IEnumerable<string> Names(string text) => ParameterStart().Matches(text).Select(match => match.Groups[1].Value);

    private static bool IsSameSet(IEnumerable<string> one, IEnumerable<string> other) =>
        one.Order(StringComparer.Ordinal).SequenceEqual(other.Order(StringComparer.Ordinal));

    private static bool HasOnlyReferencesOf(string source, string text)
    {
        var left = References(source).ToList();

        return References(text).All(left.Remove);
    }

    private static IEnumerable<string> References(string text) => Reference().Matches(text).Select(match => match.Value.ToLowerInvariant());

    private static bool IsControl(char sign) => char.IsControl(sign) && sign is not ('\t' or '\n' or '\r');

    /// <summary>True for a text that the client or a browser can read as an address or a command.</summary>
    private static bool IsAddress(string text)
    {
        var seen = UnseenStart().Replace(text, "");

        return Logic().IsMatch(seen) || Address().IsMatch(seen) || Scheme().IsMatch(seen.Replace("\t", "").Replace("\r", "").Replace("\n", ""));
    }

    /// <summary>A path, a file name or a code.</summary>
    private static bool IsCode(string words) => words.AsSpan().ContainsAny('/', '_') && !words.Any(char.IsWhiteSpace);

    /// <summary>Values that the client opens, parses or uses as a command.</summary>
    [GeneratedRegex(@"^[\s\p{C}]*(?:event:|https?://|[/:])|\$\{|%\{|<!", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Logic();

    /// <summary>The name or description of furni that nobody wrote yet, such as <c>hween_c21_chair desc</c>.</summary>
    [GeneratedRegex(@"^[a-zA-Z0-9*]+(?:_[a-zA-Z0-9*]+)+ (?:desc|name)\z")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"</?[a-zA-Z][a-zA-Z0-9]*(?:\s+[a-zA-Z][a-zA-Z-]*(?:\s*=\s*(?:""[^""<>]*""|'[^'<>]*'|[^\s""'<>=`]+))?)*\s*/?>")]
    private static partial Regex Tag();

    /// <summary>A <c>&lt;</c> that starts a tag, or that can start one when more text comes after it.</summary>
    [GeneratedRegex(@"<(?![\s0-9=<-])")]
    private static partial Regex OpenTag();

    /// <summary>Two links in one text could trade their words, so that a link says something else than it does.</summary>
    [GeneratedRegex(@"^<[aA][\s>]")]
    private static partial Regex Link();

    [GeneratedRegex(MarkedPart)]
    private static partial Regex Parameter();

    /// <summary>Two parameters can share a <c>%</c>, so each <c>%</c> that starts a name counts.</summary>
    [GeneratedRegex($"(?=({Percent}|{Braces}))")]
    private static partial Regex ParameterStart();

    [GeneratedRegex($"<span class=\"notranslate\">({MarkedPart})</span>")]
    private static partial Regex Protected();

    [GeneratedRegex("^[" + UnspacedScripts + "]")]
    private static partial Regex Unspaced();

    /// <summary>A character reference by number, also when it is not complete.</summary>
    [GeneratedRegex(@"&#(?:(?:[0-9]+|x[0-9a-f]+);?)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Reference();

    /// <summary>The character references by name for the signs that <see cref="LineText.WithoutHidden"/> removes.</summary>
    [GeneratedRegex("&(?:lrm|rlm|ZeroWidthSpace|Negative(?:VeryThin|Thin|Medium|Thick)Space|NoBreak);")]
    private static partial Regex HiddenReference();

    /// <summary>Signs at the start that show nothing.</summary>
    [GeneratedRegex(@"^[\s\p{C}\p{M}]+")]
    private static partial Regex UnseenStart();

    /// <summary>A scheme with no space after it, a host name or a network path.</summary>
    [GeneratedRegex(@"^(?:[a-z][a-z0-9+.-]*:\S|www\.|\\\\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Address();

    /// <summary>A browser removes tabs and line breaks from an address, so these are looked for in a text without them.</summary>
    [GeneratedRegex("^(?:javascript|vbscript|data|event|https?|file|blob):", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Scheme();

    /// <summary>Some windows of the client also read a backslash and a letter, or a character reference, as a line break.</summary>
    [GeneratedRegex(@"\r\n|[\r\n\v\f\u0085\u2028\u2029]|\\[rn]|&(?:#0*1[03]|#x0*[ad]|newline);?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LineBreak();
}
