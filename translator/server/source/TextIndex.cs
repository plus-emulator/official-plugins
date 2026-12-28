namespace Translator;

/// <summary>Finds a hotel text by its hash. Different texts with the same hash are both left out.</summary>
public sealed class TextIndex
{
    public TextIndex(IEnumerable<string> texts, Func<string, string> hash)
    {
    }

    public string? Find(string hash) => null;
}
