using Plus.Plugin;

namespace Translator;

/// <summary>A hash that a player asked for.</summary>
/// <param name="From">The language of the hotel at that time.</param>
/// <param name="Language">The language of the player at that time.</param>
public sealed record TextAsk(IPlayer Player, string From, string Language, string Hash);

/// <summary>Keeps the hashes that were not found while the texts of the hotel were read. Only code on the plugin's queue uses it.</summary>
public sealed class KeptAsks : IEventHandler<PlayerLoggedOut>
{
    /// <summary>For all players together, so that they fit in the memory of the plugin.</summary>
    private const int MostHashes = 10_000;

    // With the number of each ask, because a dictionary does not keep the order after a removal.
    private readonly Dictionary<(PlayerId Player, string Hash), (TextAsk Ask, long Number)> _asks = [];
    private long _asked;

    public ValueTask HandleAsync(PlayerLoggedOut e, EventContext context)
    {
        foreach (var key in _asks.Keys.Where(key => key.Player == e.Player.Id)) {
            _asks.Remove(key);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>An ask that is kept already stays in its place. One for another language takes the place of the older one.</summary>
    public void Keep(TextAsk ask)
    {
        var key = (ask.Player.Id, ask.Hash);

        if (_asks.TryGetValue(key, out var kept) && kept.Ask == ask) {
            return;
        }

        _asks.Remove(key);

        if (_asks.Count < MostHashes) {
            _asks[key] = (ask, _asked++);
        }
    }

    /// <summary>The asks for the same texts and languages, in the order of the asks. They stay kept.</summary>
    public IEnumerable<TextAsk> Like(IEnumerable<TextAsk> asks)
    {
        var texts = asks.Select(TextOf).ToHashSet();

        return InOrder(_asks.Values.Where(kept => texts.Contains(TextOf(kept.Ask))));

        static (string, string, string) TextOf(TextAsk ask) => (ask.From, ask.Language, ask.Hash);
    }

    public void Remove(TextAsk ask) => _asks.Remove((ask.Player.Id, ask.Hash));

    /// <summary>Gives everything that is kept, in the order of the asks, and keeps it no longer.</summary>
    public IReadOnlyList<TextAsk> TakeAll()
    {
        var asks = InOrder(_asks.Values).ToList();
        Clear();

        return asks;
    }

    public void Clear() => _asks.Clear();

    private static IEnumerable<TextAsk> InOrder(IEnumerable<(TextAsk Ask, long Number)> asks) => asks.OrderBy(kept => kept.Number).Select(kept => kept.Ask);
}
