using Plus.Plugin;

namespace Translator;

/// <param name="Line">The line as <see cref="LineText.OneSpaced"/> writes it.</param>
/// <param name="Language">The language that the line is translated to.</param>
public readonly record struct LineKey(string Line, string Language);

/// <summary>
/// The answers of the last lines. An answer of null means that there is nothing to send for the line.
/// Only code on the plugin's queue uses it. Old lines leave every minute, also when nobody talks.
/// </summary>
[Schedule("00:01:00")]
public sealed class TranslationCache(CurrentConfig config, TimeProvider clock) : IScheduledJob
{
    private readonly Dictionary<LineKey, (Translation? Translation, long At)> _answers = [];
    private readonly Queue<(LineKey Key, long At)> _oldestFirst = new();

    /// <summary>The number of answers in memory.</summary>
    public int Count => _answers.Count;

    public bool TryGet(LineKey key, out Translation? translation)
    {
        var known = _answers.TryGetValue(key, out var answer) && clock.GetElapsedTime(answer.At) < config.Value.CacheTime;
        translation = known ? answer.Translation : null;

        return known;
    }

    public void Add(LineKey key, Translation? translation)
    {
        var (now, most) = (clock.GetTimestamp(), config.Value.CacheLines);
        Shrink(most - 1);

        if (most > 0) {
            _oldestFirst.Enqueue((key, now));
            _answers[key] = (translation, now);
        }
    }

    public ValueTask RunAsync(CancellationToken cancellation)
    {
        Shrink(config.Value.CacheLines);

        return ValueTask.CompletedTask;
    }

    /// <summary>Forgets the lines that are too old, and the oldest ones until no more than this number are left.</summary>
    private void Shrink(int most)
    {
        while (_oldestFirst.TryPeek(out var oldest) && (_oldestFirst.Count > most || clock.GetElapsedTime(oldest.At) >= config.Value.CacheTime)) {
            _oldestFirst.Dequeue();
            _answers.Remove(oldest.Key);
        }
    }
}
