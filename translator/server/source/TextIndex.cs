using System.Text;

namespace Translator;

/// <summary>
/// Finds a hotel text by its hash. Different texts with the same hash are both left out.
/// It keeps the texts as UTF-8 and the hashes as numbers, because a hotel can have hundreds of thousands of texts.
/// </summary>
public sealed class TextIndex
{
    // A hash that different texts share has null.
    private readonly Dictionary<ulong, byte[]?> _texts = [];

    public TextIndex()
    {
    }

    public TextIndex(IEnumerable<string> texts, Func<string, string> hash)
    {
        foreach (var text in texts) {
            Add(hash(text), text);
        }
    }

    /// <summary>The file that has these texts, or null for the catalogue.</summary>
    public TextFile? File { get; init; }

    /// <summary>The number of texts that can be found.</summary>
    public int Count { get; private set; }

    /// <summary>The length of these texts together.</summary>
    public int Characters { get; private set; }

    public void Add(string hash, string text)
    {
        if (_texts.TryAdd(TextHash.KeyOf(hash), Encoding.UTF8.GetBytes(text))) {
            Count++;
            Characters += text.Length;
        }
        else if (Find(hash) is { } other && other != text) {
            _texts[TextHash.KeyOf(hash)] = null;
            Count--;
            Characters -= other.Length;
        }
    }

    /// <summary>True also for a hash that different texts share.</summary>
    public bool Contains(string hash) => _texts.ContainsKey(TextHash.KeyOf(hash));

    public string? Find(string hash) => _texts.GetValueOrDefault(TextHash.KeyOf(hash)) is { } text ? Encoding.UTF8.GetString(text) : null;
}
