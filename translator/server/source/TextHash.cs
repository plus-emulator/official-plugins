namespace Translator;

public static class TextHash
{
    private const int Length = 16;

    /// <summary>
    /// The hash of a hotel text, the same in the client part: FNV-1a with 64 bits over the UTF-16 code units, low byte first,
    /// written as 16 lower case hex characters.
    /// </summary>
    public static string Of(string text) => KeyOf(text).ToString("x16");

    /// <summary>The same hash as a number.</summary>
    public static ulong KeyOf(string text)
    {
        var hash = 0xcbf29ce484222325UL;

        foreach (var unit in text) {
            hash = Add(Add(hash, (byte)unit), (byte)(unit >> 8));
        }

        return hash;
    }

    /// <summary>True for a text that <see cref="Of"/> can write.</summary>
    public static bool IsHash(string? text) => text is { Length: Length } && text.All(char.IsAsciiHexDigitLower);

    private static ulong Add(ulong hash, byte part) => unchecked((hash ^ part) * 0x100000001b3UL);
}
