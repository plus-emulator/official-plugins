using Plus.Plugin;

namespace Translator;

/// <summary>The characters that a call was allowed to use, and the month that they count for.</summary>
public sealed record Reservation(UsageRow Month, long Characters);

/// <summary>
/// Counts the characters that go to Azure and says no when a call would pass a limit of the owner.
/// Only code on the plugin's queue uses it. It saves the count every minute and at the stop.
/// </summary>
[Schedule("00:01:00")]
public sealed class Budget(CurrentConfig config, IStorage storage, TimeProvider clock) : IScheduledJob
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Queue<(DateTimeOffset At, long Characters)> _lastMinute = new();
    private readonly HashSet<UsageRow> _unsaved = [];
    private UsageRow _month = new();

    private string MonthNow => clock.GetUtcNow().ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The usage of this month.</summary>
    public UsageRow Month
    {
        get
        {
            // A clock that is set back must not start the old month again at 0.
            if (string.CompareOrdinal(MonthNow, _month.Month) > 0) {
                _month = new UsageRow { Month = MonthNow };
            }

            return _month;
        }
    }

    public async ValueTask LoadAsync() => _month = await storage.Table<UsageRow>().GetAsync(MonthNow) ?? new UsageRow { Month = MonthNow };

    /// <summary>Counts the characters of a call, or returns null when the call would pass a limit.</summary>
    public Reservation? Reserve(long characters)
    {
        var now = clock.GetUtcNow();
        var (month, limits) = (Month, config.Value);

        while (_lastMinute.TryPeek(out var first) && now - first.At >= Window) {
            _lastMinute.Dequeue();
        }

        if (limits.MonthlyCharacters > 0 && month.Characters + characters > limits.MonthlyCharacters
            || limits.CharactersPerMinute > 0 && _lastMinute.Sum(call => call.Characters) + characters > limits.CharactersPerMinute) {
            return null;
        }

        _lastMinute.Enqueue((now, characters));
        month.Characters += characters;
        month.Calls++;
        _unsaved.Add(month);

        return new Reservation(month, characters);
    }

    /// <summary>Takes over the number of characters that Azure counted for the call.</summary>
    public void Correct(Reservation reservation, long metered)
    {
        reservation.Month.Characters += metered - reservation.Characters;
        _unsaved.Add(reservation.Month);
    }

    public ValueTask RunAsync(CancellationToken cancellation) => SaveAsync();

    public async ValueTask SaveAsync()
    {
        foreach (var month in _unsaved.ToList()) {
            await storage.Table<UsageRow>().UpsertAsync(month);
            _unsaved.Remove(month);
        }
    }
}
