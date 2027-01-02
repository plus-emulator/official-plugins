using Plus.Plugin;

namespace Translator;

/// <summary>A hash that a player asked for.</summary>
/// <param name="From">The language of the hotel at that time.</param>
/// <param name="Language">The language of the player at that time.</param>
public sealed record TextAsk(IPlayer Player, string From, string Language, string Hash)
{
    /// <summary>A player can log out or pick another language while an ask is kept, and the owner can change the language of the hotel.</summary>
    public bool IsWanted(Config now) => Player.IsOnline && now.HotelLanguage == From && now.LanguageOf(Player) == Language;
}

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
        Drop(ask => ask.Player.Id == e.Player.Id);

        return ValueTask.CompletedTask;
    }

    /// <summary>An ask that is kept already stays in its place. One for another language takes the place of the older one.</summary>
    public void Keep(TextAsk ask)
    {
        var key = (ask.Player.Id, ask.Hash);

        if (Has(ask)) {
            return;
        }

        _asks.Remove(key);

        if (_asks.Count < MostHashes) {
            _asks[key] = (ask, _asked++);
        }
    }

    /// <summary>The asks for some of the hashes, in the order of the asks. They stay kept.</summary>
    public List<TextAsk> For(Func<string, bool> isWanted) => InOrder(_asks.Values.Where(kept => isWanted(kept.Ask.Hash))).ToList();

    public bool Has(TextAsk ask) => _asks.TryGetValue((ask.Player.Id, ask.Hash), out var kept) && kept.Ask == ask;

    public int Count => _asks.Count;

    public void Remove(TextAsk ask) => _asks.Remove((ask.Player.Id, ask.Hash));

    public void Drop(Func<TextAsk, bool> isDropped)
    {
        foreach (var (key, _) in _asks.Where(kept => isDropped(kept.Value.Ask))) {
            _asks.Remove(key);
        }
    }

    public void Clear() => _asks.Clear();

    private static IEnumerable<TextAsk> InOrder(IEnumerable<(TextAsk Ask, long Number)> asks) => asks.OrderBy(kept => kept.Number).Select(kept => kept.Ask);
}
