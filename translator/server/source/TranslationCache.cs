namespace Translator;

/// <summary>A line as the room saw it, and the language that it is translated to.</summary>
public readonly record struct LineKey(string Line, string Language);

/// <summary>
/// The answers of the last lines. An answer of null means that there is nothing to send for the line.
/// Only code on the plugin's queue uses it.
/// </summary>
public sealed class TranslationCache(CurrentConfig config, TimeProvider clock)
{
    private readonly Dictionary<LineKey, (Translation? Translation, DateTimeOffset At)> _answers = [];
    private readonly Queue<(LineKey Key, DateTimeOffset At)> _oldestFirst = new();

    /// <summary>The number of answers in memory.</summary>
    public int Count => _answers.Count;

    public bool TryGet(LineKey key, out Translation? translation)
    {
        var known = _answers.TryGetValue(key, out var answer) && clock.GetUtcNow() - answer.At < config.Value.CacheTime;
        translation = known ? answer.Translation : null;

        return known;
    }

    public void Add(LineKey key, Translation? translation)
    {
        var now = clock.GetUtcNow();
        var (most, time) = (config.Value.CacheLines, config.Value.CacheTime);

        while (_oldestFirst.TryPeek(out var oldest) && (_oldestFirst.Count >= most || now - oldest.At >= time)) {
            _oldestFirst.Dequeue();
            _answers.Remove(oldest.Key);
        }

        if (most > 0) {
            _oldestFirst.Enqueue((key, now));
            _answers[key] = (translation, now);
        }
    }
}
