namespace Translator;

/// <summary>
/// The texts of the hotel that can be translated, each once, up to a limit that keeps the plugin within its memory.
/// Each file and the catalogue have their own part, so that one can change without the others.
/// </summary>
/// <param name="parts">The parts that are known already. They do not change.</param>
public sealed class TextCollection(IEnumerable<TextIndex> parts)
{
    public const int MostTexts = 300_000;
    public const int MostCharacters = 16_000_000;

    private readonly List<TextIndex> _parts = [.. parts];

    public IReadOnlyList<TextIndex> Parts => _parts;

    /// <summary>A text did not fit, so this one and all later ones are left out.</summary>
    public bool IsFull { get; private set; }

    public int Count => _parts.Sum(part => part.Count);

    /// <summary>Starts the part that gets the next texts.</summary>
    public void Start() => Keep(new TextIndex());

    /// <summary>Takes over a part that is known already.</summary>
    public void Keep(TextIndex part) => _parts.Add(part);

    public void Add(string text)
    {
        if (IsFull || !HotelText.CanTranslate(text)) {
            return;
        }

        var hash = TextHash.Of(text);

        if (_parts.Any(part => part.Find(hash) == text)) {
            return;
        }

        if (Count == MostTexts || _parts.Sum(part => part.Characters) + text.Length > MostCharacters) {
            IsFull = true;
        }
        else {
            _parts[^1].Add(hash, text);
        }
    }

    /// <summary>Forgets the part of this moment, because its file could not be read to the end.</summary>
    public void Drop()
    {
        _parts.RemoveAt(_parts.Count - 1);
        IsFull = false;
    }

    /// <summary>The text with this hash, or null when there is none or when different texts share the hash.</summary>
    public string? Find(string hash)
    {
        var texts = _parts.Where(part => part.Contains(hash)).Select(part => part.Find(hash)).Distinct().Take(2).ToList();

        return texts.Count == 1 ? texts[0] : null;
    }
}
