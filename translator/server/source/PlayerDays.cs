using Plus.Plugin;

namespace Translator;

/// <summary>What one hotel text counts for the player because of whom it goes to Azure.</summary>
public sealed record TextCharge(PlayerId Player, DateOnly Day, long Characters);

/// <summary>Counts the characters of hotel texts that each player caused in this UTC day. Only code on the plugin's queue uses it.</summary>
public sealed class PlayerDays(TimeProvider clock)
{
    private readonly Dictionary<PlayerId, long> _characters = [];
    private DateOnly _day;

    /// <param name="most">The limit for one player. 0 means no limit.</param>
    public bool Fits(PlayerId player, long characters, long most)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        // A clock that is set back must not start the day again at 0.
        if (today > _day) {
            _day = today;
            _characters.Clear();
        }

        return most == 0 || _characters.GetValueOrDefault(player) + characters <= most;
    }

    public TextCharge Take(PlayerId player, long characters)
    {
        _characters[player] = _characters.GetValueOrDefault(player) + characters;

        return new TextCharge(player, _day, characters);
    }

    /// <summary>Takes back a charge of this day, because Azure does not bill its text.</summary>
    public void GiveBack(TextCharge charge)
    {
        if (charge.Day == _day) {
            _characters[charge.Player] -= charge.Characters;
        }
    }
}
