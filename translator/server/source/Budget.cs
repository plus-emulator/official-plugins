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

    private readonly TaskCompletionSource<TranslateReply> _bill = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _isTaken;

    /// <summary>What counts of the answer of Azure, without the translations, because a reservation stays for a minute.</summary>
    public Task<TranslateReply> Bill => _bill.Task;

    /// <summary>True for the first caller only: the work that sends the call, or the stop that gives the reservation back. Any thread may call this.</summary>
    public bool TryTake() => Interlocked.Exchange(ref _isTaken, 1) == 0;

    /// <summary>Any thread may call this. Only the first answer counts.</summary>
    public void Answer(TranslateReply reply) => _bill.TrySetResult(new TranslateReply(reply.Result) { Metered = reply.Metered, Unbilled = reply.Unbilled });
}

/// <summary>
/// Counts the characters that go to Azure and says no when a call would pass a limit of the owner.
/// Only code on the plugin's queue uses it. It saves the count every second, when it changed, and at the stop.
/// </summary>
[Schedule("00:00:01")]
public sealed class Budget(CurrentConfig config, IStorage storage, TimeProvider clock, IPluginLog log) : IScheduledJob
{
    /// <summary>A month or day with this many characters is used up for every limit, because its count could soon grow no more.</summary>
    private const long UsedUp = long.MaxValue / 4;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    /// <summary>The time that the stop gives to all open calls together. It has to stay well below the time that the emulator gives to a stop.</summary>
    private static readonly TimeSpan LongestStop = TimeSpan.FromSeconds(3);

    private readonly Queue<Reservation> _lastMinute = new();
    private readonly HashSet<Reservation> _open = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<UsageRow> _unsavedMonths = [];
    private readonly HashSet<DayUsageRow> _unsavedDays = [];
    private readonly RareWarning _saveWarning = new(clock, log);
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
        _monthRefusal == new Refusal(Month.Month, config.Value.MonthlyCharacters) || Passes(config.Value.MonthlyCharacters, Used(Month.Characters, Month.Characters), LineText.FewestLetters);

    /// <summary>The same for the limit of the day, which is for chat only.</summary>
    public bool IsDayUsedUp =>
        _dayRefusal == new Refusal(Day.Day, config.Value.DailyCharacters) || Passes(config.Value.DailyCharacters, Used(Day.Characters, ChatToday), LineText.FewestLetters);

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

        if (_month.Calls < 0 || IsImpossible(_month.Characters, _month.TextCharacters)) {
            WarnOfImpossible(_month.Month, "usage");
            _month = new UsageRow { Month = _month.Month, Characters = UsedUp };
        }

        if (IsImpossible(_day.Characters, _day.TextCharacters)) {
            WarnOfImpossible(_day.Day, "usage_day");
            _day = new DayUsageRow { Day = _day.Day, Characters = UsedUp };
        }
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
        var passesMonth = limits.MonthlyCharacters > 0 && Used(Month.Characters, Month.TextCharacters) > limits.TextCharactersPerMonth - characters;
        var passesDay = Passes(limits.UiDailyCharacters, Used(Day.Characters, Day.TextCharacters), characters);

        if (passesMonth) {
            _textMonthRefusal = new Refusal(Month.Month, limits.MonthlyCharacters);
        }

        if (passesDay) {
            _textDayRefusal = new Refusal(Day.Day, limits.UiDailyCharacters);
        }

        return !passesMonth && !passesDay;
    }

    /// <summary>Counts what Azure billed for the call: nothing, the number that Azure gives, or else what was reserved. Only the first time counts.</summary>
    public void Settle(Reservation reservation, TranslateReply reply)
    {
        if (!_open.Remove(reservation)) {
            return;
        }

        if (reply.Unbilled) {
            reservation.LineCharacters = 0;
            Count(reservation, 0);

            if (reply.Result == CallResult.NotSent) {
                reservation.Month.Calls = Add(reservation.Month.Calls, -1);
            }
        }
        else if (reply.Metered is { } metered) {
            // A wrong number of Azure must not empty or fill the count.
            Count(reservation, Math.Clamp(metered, reservation.Characters, 2 * reservation.Characters));
        }
    }

    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        try {
            await SaveAsync();
        }
        catch (PluginCallException) {
            _saveWarning.Write("The count of the characters could not be saved. The plugin tries it again every second. The log shows this at most once a minute.");
        }
    }

    /// <summary>Gives back the calls that did not start yet. They do not start any more.</summary>
    public void GiveBackUnsent()
    {
        foreach (var call in _open.Where(call => call.TryTake()).ToList()) {
            Settle(call, TranslateReply.Unsent);
        }
    }

    /// <summary>
    /// Counts the open calls that get their answer now, and saves. The others count as reserved, also when the emulator ends the process during the wait.
    /// The answers that the calls post to the queue run only after the stop, so this does not wait for them.
    /// </summary>
    public async ValueTask StopAsync(CancellationToken cancellation)
    {
        await RunAsync(cancellation);

        try {
            await Task.WhenAll(_open.Select(call => call.Bill)).WaitAsync(LongestStop, cancellation);
        }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException) {
        }

        foreach (var call in _open.Where(call => call.Bill.IsCompleted).ToList()) {
            Settle(call, await call.Bill);
        }

        await SaveAsync();
    }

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

    /// <param name="used">What is counted already. It can be so large that a sum with it does not fit in a number.</param>
    private static bool Passes(long limit, long used, long characters) => limit > 0 && used > limit - characters;

    /// <param name="total">All characters of the month or day.</param>
    /// <param name="part">Those that the limit is for.</param>
    private static long Used(long total, long part) => total >= UsedUp ? long.MaxValue : part;

    private static bool IsImpossible(long characters, long textCharacters) => textCharacters < 0 || textCharacters > characters;

    /// <summary>A count that reached the largest number stays there, so that it never gets too low.</summary>
    private static long Add(long count, long change) => count == long.MaxValue || change > 0 && count > long.MaxValue - change ? long.MaxValue : count + change;

    private void WarnOfImpossible(string period, string table) =>
        log.Warning($"The saved count of {period} in the table plg_translator_{table} cannot be right, so the plugin treats it as used up. Where a limit is set for it, nothing new is translated until this time is over.");

    private Reservation? Reserve(PlayerId? speaker, long lineCharacters, long characters)
    {
        var limits = config.Value;
        DropOldCalls();
        var passesMonth = Passes(limits.MonthlyCharacters, Used(Month.Characters, Month.Characters), characters);

        // A call for hotel texts can be much larger than a line, so lines can still fit after it.
        if (passesMonth && speaker != null) {
            _monthRefusal = new Refusal(Month.Month, limits.MonthlyCharacters);
        }

        if (speaker != null && Passes(limits.DailyCharacters, Used(Day.Characters, ChatToday), characters)) {
            _dayRefusal = new Refusal(Day.Day, limits.DailyCharacters);
        }

        if (passesMonth
            || IsMonthUsedUp
            || speaker != null && IsDayUsedUp
            || Passes(limits.CharactersPerMinute, _lastMinute.Sum(call => call.Characters), characters)
            || speaker != null && Passes(limits.PlayerCharactersPerMinute, _lastMinute.Where(call => call.Speaker == speaker).Sum(call => call.LineCharacters), lineCharacters)) {
            return null;
        }

        var reservation = new Reservation(clock.GetTimestamp(), speaker, Month, Day) { LineCharacters = lineCharacters };
        Count(reservation, characters);
        reservation.Month.Calls = Add(reservation.Month.Calls, 1);
        _lastMinute.Enqueue(reservation);
        _open.Add(reservation);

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
        var (month, day, change) = (reservation.Month, reservation.Day, characters - reservation.Characters);
        month.Characters = Add(month.Characters, change);
        day.Characters = Add(day.Characters, change);

        if (reservation.Speaker == null) {
            month.TextCharacters = Add(month.TextCharacters, change);
            day.TextCharacters = Add(day.TextCharacters, change);
        }

        reservation.Characters = characters;
        _unsavedMonths.Add(month);
        _unsavedDays.Add(day);
    }
}
