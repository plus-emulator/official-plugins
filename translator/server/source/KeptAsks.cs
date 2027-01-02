using Plus.Plugin;

namespace Translator;

/// <summary>What a player asked for while the texts of the hotel were read.</summary>
/// <param name="From">The language of the hotel at that time.</param>
/// <param name="Language">The language of the player at that time.</param>
public sealed record KeptAsk(IPlayer Player, string From, string Language, HashSet<string> Hashes);

/// <summary>Keeps the hashes that were not found while the texts of the hotel were read. Only code on the plugin's queue uses it.</summary>
public sealed class KeptAsks : IEventHandler<PlayerLoggedOut>
{
    /// <summary>For all players together, so that they fit in the memory of the plugin.</summary>
    private const int MostHashes = 10_000;

    private readonly Dictionary<PlayerId, KeptAsk> _asks = [];
    private int _hashes;

    public ValueTask HandleAsync(PlayerLoggedOut e, EventContext context)
    {
        Drop(e.Player.Id);

        return ValueTask.CompletedTask;
    }

    public void Keep(IPlayer player, string from, string language, string hash)
    {
        if (_asks.TryGetValue(player.Id, out var ask) && (ask.From, ask.Language) != (from, language)) {
            Drop(player.Id);
            ask = null;
        }

        if (_hashes == MostHashes) {
            return;
        }

        if (ask == null) {
            _asks[player.Id] = ask = new KeptAsk(player, from, language, []);
        }

        if (ask.Hashes.Add(hash)) {
            _hashes++;
        }
    }

    public IReadOnlyList<KeptAsk> TakeAll()
    {
        var asks = _asks.Values.ToList();
        Clear();

        return asks;
    }

    public void Clear()
    {
        _asks.Clear();
        _hashes = 0;
    }

    private void Drop(PlayerId player)
    {
        if (_asks.Remove(player, out var ask)) {
            _hashes -= ask.Hashes.Count;
        }
    }
}
