using System.Globalization;
using Plus.Plugin;

namespace Translator;

/// <summary>What one call counts: for its speaker, in the last minute, and in its day and its month.</summary>
/// <param name="At">When the call was made, as a timestamp of the clock.</param>
public sealed record Reservation(long At, PlayerId Speaker, UsageRow Month, DayUsageRow Day)
{
    /// <summary>The characters of the line itself.</summary>
    public long LineCharacters { get; set; }

    /// <summary>The characters that Azure counts: those of the line, once for each language.</summary>
    public long Characters { get; set; }
}

/// <summary>
/// Counts the characters that go to Azure and says no when a call would pass a limit of the owner.
/// Only code on the plugin's queue uses it. It saves the count every minute and at the stop.
/// </summary>
[Schedule("00:01:00")]
public sealed class Budget(CurrentConfig config, IStorage storage, TimeProvider clock) : IScheduledJob
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Queue<Reservation> _lastMinute = new();
    private readonly HashSet<UsageRow> _unsavedMonths = [];
    private readonly HashSet<DayUsageRow> _unsavedDays = [];
    private UsageRow _month = new();
    private DayUsageRow _day = new();

    private string MonthNow => clock.GetUtcNow().ToString("yyyy-MM", CultureInfo.InvariantCulture);
    private string DayNow => clock.GetUtcNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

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

    /// <summary>The usage of this day. It follows the clock like <see cref="Month"/>.</summary>
    public DayUsageRow Day
    {
        get
        {
            if (string.CompareOrdinal(DayNow, _day.Day) > 0) {
                _day = new DayUsageRow { Day = DayNow };
            }

            return _day;
        }
    }

    /// <summary>Not even the shortest line fits in the limit of the month any more.</summary>
    public bool IsMonthUsedUp => Passes(config.Value.MonthlyCharacters, Month.Characters + LineText.FewestLetters);

    /// <summary>Not even the shortest line fits in the limit of the day any more.</summary>
    public bool IsDayUsedUp => Passes(config.Value.DailyCharacters, Day.Characters + LineText.FewestLetters);

    public async ValueTask LoadAsync()
    {
        _month = await storage.Table<UsageRow>().GetAsync(MonthNow) ?? new UsageRow { Month = MonthNow };
        _day = await storage.Table<DayUsageRow>().GetAsync(DayNow) ?? new DayUsageRow { Day = DayNow };
    }

    /// <summary>Counts a line that goes to Azure for a number of languages, or returns null when the call would pass a limit.</summary>
    public Reservation? Reserve(PlayerId speaker, long lineCharacters, int languages)
    {
        var (limits, characters) = (config.Value, lineCharacters * languages);

        while (_lastMinute.TryPeek(out var first) && clock.GetElapsedTime(first.At) >= Window) {
            _lastMinute.Dequeue();
        }

        if (Passes(limits.MonthlyCharacters, Month.Characters + characters)
            || Passes(limits.DailyCharacters, Day.Characters + characters)
            || Passes(limits.CharactersPerMinute, _lastMinute.Sum(call => call.Characters) + characters)
            || Passes(limits.PlayerCharactersPerMinute, _lastMinute.Where(call => call.Speaker == speaker).Sum(call => call.LineCharacters) + lineCharacters)) {
            return null;
        }

        var reservation = new Reservation(clock.GetTimestamp(), speaker, Month, Day) { LineCharacters = lineCharacters };
        Count(reservation, characters);
        reservation.Month.Calls++;
        _lastMinute.Enqueue(reservation);

        return reservation;
    }

    /// <summary>Takes over the number of characters that Azure counted for the call. A wrong number of Azure must not empty or fill the count.</summary>
    public void Correct(Reservation reservation, long metered) =>
        Count(reservation, Math.Clamp(metered, reservation.Characters, 2 * reservation.Characters));

    /// <summary>Takes the characters of a call that Azure did not bill out of every count.</summary>
    public void GiveBack(Reservation reservation)
    {
        reservation.LineCharacters = 0;
        Count(reservation, 0);
    }

    public ValueTask RunAsync(CancellationToken cancellation) => SaveAsync();

    public async ValueTask SaveAsync()
    {
        foreach (var month in _unsavedMonths.ToList()) {
            await storage.Table<UsageRow>().UpsertAsync(month);
            _unsavedMonths.Remove(month);
        }

        foreach (var day in _unsavedDays.ToList()) {
            await storage.Table<DayUsageRow>().UpsertAsync(day);
            _unsavedDays.Remove(day);
        }
    }

    private static bool Passes(long limit, long characters) => limit > 0 && characters > limit;

    private void Count(Reservation reservation, long characters)
    {
        reservation.Month.Characters += characters - reservation.Characters;
        reservation.Day.Characters += characters - reservation.Characters;
        reservation.Characters = characters;
        _unsavedMonths.Add(reservation.Month);
        _unsavedDays.Add(reservation.Day);
    }
}
