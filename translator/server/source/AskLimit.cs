using Plus.Plugin;

namespace Translator;

/// <summary>Counts the hashes that each player asked for in the last minute. Only code on the plugin's queue uses it.</summary>
public sealed class AskLimit(TimeProvider clock)
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Queue<(long At, PlayerId Player, int Hashes)> _lastMinute = new();
    private readonly Dictionary<PlayerId, int> _hashes = [];

    /// <summary>Counts the hashes that still fit in the minute of the player, and returns how many these are.</summary>
    /// <param name="most">The limit for one player. 0 means no limit.</param>
    public int Take(PlayerId player, int wanted, int most)
    {
        while (_lastMinute.TryPeek(out var first) && clock.GetElapsedTime(first.At) >= Window) {
            _lastMinute.Dequeue();

            if ((_hashes[first.Player] -= first.Hashes) == 0) {
                _hashes.Remove(first.Player);
            }
        }

        var before = _hashes.GetValueOrDefault(player);
        var taken = most == 0 ? wanted : Math.Clamp(most - before, 0, wanted);

        if (taken > 0) {
            _lastMinute.Enqueue((clock.GetTimestamp(), player, taken));
            _hashes[player] = before + taken;
        }

        return taken;
    }
}
