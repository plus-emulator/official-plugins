namespace Translator;

public static class TextHash
{
    /// <summary>
    /// The hash of a hotel text, the same in the client part: FNV-1a with 64 bits over the UTF-16 code units, low byte first,
    /// written as 16 lower case hex characters.
    /// </summary>
    public static string Of(string text) => throw new NotImplementedException();
}
