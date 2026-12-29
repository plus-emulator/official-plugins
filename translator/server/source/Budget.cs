using System.Globalization;
using Plus.Plugin;

namespace Translator;

/// <summary>What one call counts: for its speaker, in the last minute, and in its day and its month.</summary>
/// <param name="At">When the call was made, as a timestamp of the clock.</param>
/// <param name="Speaker">Null for a call for hotel texts.</param>
public sealed record Reservation(long At, PlayerId? Speaker, UsageRow Month, DayUsageRow Day)
{
    /// <summary>The characters of the line itself. 0 for hotel texts.</summary>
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
    private Refusal? _monthRefusal;
    private Refusal? _dayRefusal;
    private Refusal? _textMonthRefusal;
    private Refusal? _textDayRefusal;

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

    /// <summary>The characters of chat of this day.</summary>
    public long ChatToday => Day.Characters - Day.TextCharacters;

    /// <summary>The limit of the month refused a line, or not even the shortest line fits in it any more.</summary>
    public bool IsMonthUsedUp =>
        _monthRefusal == new Refusal(Month.Month, config.Value.MonthlyCharacters) || Passes(config.Value.MonthlyCharacters, Month.Characters + LineText.FewestLetters);

    /// <summary>The same for the limit of the day, which is for chat only.</summary>
    public bool IsDayUsedUp =>
        _dayRefusal == new Refusal(Day.Day, config.Value.DailyCharacters) || Passes(config.Value.DailyCharacters, ChatToday + LineText.FewestLetters);

    /// <summary>The half of the month for hotel texts refused a text or a call in this month. Fewer texts can still fit.</summary>
    public bool IsTextMonthRefused => _textMonthRefusal == new Refusal(Month.Month, config.Value.MonthlyCharacters);

    /// <summary>The same for the own limit of hotel texts on this day.</summary>
    public bool IsTextDayRefused => _textDayRefusal == new Refusal(Day.Day, config.Value.UiDailyCharacters);

    /// <summary>The characters of hotel texts that still fit in this minute.</summary>
    public long TextRoom
    {
        get
        {
            DropOldCalls();
            var limits = config.Value;
            var ofTexts = limits.TextCharactersPerMinute - _lastMinute.Where(call => call.Speaker == null).Sum(call => call.Characters);

            // Chat can use more than its half.
            return limits.CharactersPerMinute == 0 ? ofTexts : Math.Min(ofTexts, limits.CharactersPerMinute - _lastMinute.Sum(call => call.Characters));
        }
    }

    public async ValueTask LoadAsync()
    {
        _month = await storage.Table<UsageRow>().GetAsync(MonthNow) ?? new UsageRow { Month = MonthNow };
        _day = await storage.Table<DayUsageRow>().GetAsync(DayNow) ?? new DayUsageRow { Day = DayNow };
    }

    /// <summary>Counts a line that goes to Azure for a number of languages, or returns null when the call would pass a limit.</summary>
    public Reservation? Reserve(PlayerId speaker, long lineCharacters, int languages) => Reserve(speaker, lineCharacters, lineCharacters * languages);

    /// <summary>Counts hotel texts that go to Azure for one language, or returns null when the call would pass a limit.</summary>
    public Reservation? ReserveTexts(long characters) => FitsTextLimits(characters) ? Reserve(null, 0, characters) : null;

    /// <summary>
    /// Says whether more hotel texts fit in their half of this month and in their own limit of this day.
    /// It remembers a no for <see cref="IsTextMonthRefused"/> and <see cref="IsTextDayRefused"/>.
    /// </summary>
    public bool FitsTextLimits(long characters)
    {
        var limits = config.Value;
        var passesMonth = Month.TextCharacters + characters > limits.TextCharactersPerMonth;
        var passesDay = Passes(limits.UiDailyCharacters, Day.TextCharacters + characters);

        if (passesMonth) {
            _textMonthRefusal = new Refusal(Month.Month, limits.MonthlyCharacters);
        }

        if (passesDay) {
            _textDayRefusal = new Refusal(Day.Day, limits.UiDailyCharacters);
        }

        return !passesMonth && !passesDay;
    }

    /// <summary>Counts what Azure billed for the call: nothing, the number that Azure gives, or else what was reserved.</summary>
    public void Settle(Reservation reservation, TranslateReply reply)
    {
        if (reply.Unbilled) {
            reservation.LineCharacters = 0;
            Count(reservation, 0);
        }
        else if (reply.Metered is { } metered) {
            // A wrong number of Azure must not empty or fill the count.
            Count(reservation, Math.Clamp(metered, reservation.Characters, 2 * reservation.Characters));
        }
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

    /// <summary>A limit that refused a line or a call for hotel texts in that month or day.</summary>
    private sealed record Refusal(string Period, long Limit);

    private static bool Passes(long limit, long characters) => limit > 0 && characters > limit;

    private Reservation? Reserve(PlayerId? speaker, long lineCharacters, long characters)
    {
        var limits = config.Value;
        DropOldCalls();
        var passesMonth = Passes(limits.MonthlyCharacters, Month.Characters + characters);

        // A call for hotel texts can be much larger than a line, so lines can still fit after it.
        if (passesMonth && speaker != null) {
            _monthRefusal = new Refusal(Month.Month, limits.MonthlyCharacters);
        }

        if (speaker != null && Passes(limits.DailyCharacters, ChatToday + characters)) {
            _dayRefusal = new Refusal(Day.Day, limits.DailyCharacters);
        }

        if (passesMonth
            || IsMonthUsedUp
            || speaker != null && IsDayUsedUp
            || Passes(limits.CharactersPerMinute, _lastMinute.Sum(call => call.Characters) + characters)
            || speaker != null && Passes(limits.PlayerCharactersPerMinute, _lastMinute.Where(call => call.Speaker == speaker).Sum(call => call.LineCharacters) + lineCharacters)) {
            return null;
        }

        var reservation = new Reservation(clock.GetTimestamp(), speaker, Month, Day) { LineCharacters = lineCharacters };
        Count(reservation, characters);
        reservation.Month.Calls++;
        _lastMinute.Enqueue(reservation);

        return reservation;
    }

    private void DropOldCalls()
    {
        while (_lastMinute.TryPeek(out var first) && clock.GetElapsedTime(first.At) >= Window) {
            _lastMinute.Dequeue();
        }
    }

    private void Count(Reservation reservation, long characters)
    {
        reservation.Month.Characters += characters - reservation.Characters;
        reservation.Day.Characters += characters - reservation.Characters;

        if (reservation.Speaker == null) {
            reservation.Month.TextCharacters += characters - reservation.Characters;
            reservation.Day.TextCharacters += characters - reservation.Characters;
        }

        reservation.Characters = characters;
        _unsavedMonths.Add(reservation.Month);
        _unsavedDays.Add(reservation.Day);
    }
}
