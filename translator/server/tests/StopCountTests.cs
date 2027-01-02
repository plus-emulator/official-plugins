using System.Diagnostics;
using System.Diagnostics.Tracing;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>The saved count of December 2026 and of its 7th day, which is the day at which the fake hotel starts.</summary>
public sealed record SavedCount(long Characters, long TextCharacters, long Calls, long DayCharacters, long DayTextCharacters);

public sealed class StopNotes
{
    /// <summary>What was saved when the stop of the plugin ended.</summary>
    public SavedCount? Saved { get; set; }

    /// <summary>The time that the stop gets until its cancellation token ends. Without it, the token of the hotel never ends.</summary>
    public TimeSpan? LessTime { get; set; }
}

/// <summary>
/// Notes what is saved at the moment its stop ends. The plugin process runs no other item of the queue during the stop, and it can
/// end right after it. So a count that is saved later does not count.
/// </summary>
public class PluginWatchingItsStop : TranslatorPlugin
{
    private IPluginContext? _context;

    public override void Configure(IPluginBuilder builder)
    {
        base.Configure(builder);
        builder.Services.AddSingleton<StopNotes>();
    }

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        _context = context;
        await base.StartAsync(context, cancellation);
    }

    public override async ValueTask StopAsync(CancellationToken cancellation)
    {
        var notes = _context!.Services.GetRequiredService<StopNotes>();
        using var less = notes.LessTime is { } time ? new CancellationTokenSource(time) : null;

        await base.StopAsync(less?.Token ?? cancellation);

        notes.Saved = await ReadAsync(_context.Services.GetRequiredService<IStorage>());
    }

    /// <summary>What the tables have now.</summary>
    public static async Task<SavedCount> ReadAsync(IStorage storage)
    {
        var month = await storage.Table<UsageRow>().GetAsync("2026-12") ?? new UsageRow();
        var day = await storage.Table<DayUsageRow>().GetAsync("2026-12-07") ?? new DayUsageRow();

        return new SavedCount(month.Characters, month.TextCharacters, month.Calls, day.Characters, day.TextCharacters);
    }
}

/// <summary>
/// Holds work that the plugin starts beside its queue, before that work runs. .NET carries the execution context from the code
/// that starts work to the thread that runs it, and tells an <see cref="AsyncLocal{T}"/> before the work runs. So a test needs no
/// name of the plugin for this.
/// </summary>
public sealed class HeldWork
{
    private readonly ManualResetEventSlim _released = new();
    private readonly AsyncLocal<bool> _marked;
    private volatile bool _holding;
    private int _waiting;

    public HeldWork() => _marked = new(change =>
    {
        // The threads of the test have a synchronization context. A thread that runs work beside the queue has none.
        if (change is { ThreadContextChanged: true, CurrentValue: true } && _holding && SynchronizationContext.Current == null) {
            Interlocked.Increment(ref _waiting);
            _released.Wait(TimeSpan.FromSeconds(30));
        }
    });

    /// <summary>Work that the caller starts from now on waits. This is not async, so that the mark stays with the caller.</summary>
    public void HoldNew()
    {
        _holding = true;
        _marked.Value = true;
    }

    /// <summary>Work that the caller starts from now on runs as always.</summary>
    public void HoldNoMore() => _marked.Value = false;

    public void Release()
    {
        _holding = false;
        _released.Set();
    }

    public async Task WaitForHeldWorkAsync()
    {
        var clock = Stopwatch.StartNew();

        while (Volatile.Read(ref _waiting) == 0) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "The plugin started no work beside its queue.");
            await Task.Delay(1);
        }
    }
}

/// <summary>
/// Runs an action while the stop of the plugin cancels a download: .NET closes the connection of that download on the thread that
/// cancels, and says so. It has to listen before the download starts.
/// </summary>
public sealed class CancelledDownload : EventListener
{
    private volatile int _thread;
    private Action? _then;

    public bool Ran { get; private set; }

    /// <summary>The action runs when a connection closes on the thread of the caller.</summary>
    public void Then(Action then)
    {
        _then = then;
        _thread = Environment.CurrentManagedThreadId;
    }

    protected override void OnEventSourceCreated(EventSource source)
    {
        if (source.Name == "System.Net.Http") {
            EnableEvents(source, EventLevel.Verbose);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs written)
    {
        if (written.EventName == "ConnectionClosed" && Environment.CurrentManagedThreadId == _thread) {
            _thread = 0;
            Ran = true;
            _then!();
        }
    }
}

/// <summary>Azure for hotel texts, whose one answer a test gives. Chat lines still go to the fake Azure.</summary>
public sealed class LaterTextAzure(TimeProvider clock) : AzureTranslator(clock)
{
    private int _calls;

    public TaskCompletionSource<TranslateReply> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int CallCount => Volatile.Read(ref _calls);

    public override Task<TranslateReply> TranslateTextsAsync(Connection connection, IReadOnlyList<string> texts, string from, string to, TimeSpan timeout)
    {
        Interlocked.Increment(ref _calls);

        return Reply.Task;
    }
}

public sealed class PluginWithLaterTextAnswer : PluginWatchingItsStop
{
    public override void Configure(IPluginBuilder builder)
    {
        base.Configure(builder);
        builder.Services.AddSingleton<AzureTranslator>(services => new LaterTextAzure(services.GetRequiredService<TimeProvider>()));
    }
}

/// <summary>A stop while calls to Azure run saves the characters that Azure counted.</summary>
public sealed class StopCountTests
{
    private const string Door = "Open the door";
    private const string Window = "Close the window";

    private static SavedCount? SavedAtTheStop(FakeHotel hotel) => hotel.Services.GetRequiredService<StopNotes>().Saved;

    private static async Task<FakeHotel> StartAsync<TPlugin>(FakeAzure azure, TextServer files) where TPlugin : PluginWatchingItsStop, new() =>
        await TextHotels.StartAsync<TPlugin>(azure, files.Texts("/texts.json", Door, Window));

    /// <summary>The count in memory after everything that waited in the queue ran. A call that is counted twice shows here.</summary>
    private static void AssertCountedOnce(FakeHotel hotel, SavedCount expected)
    {
        var budget = hotel.Services.GetRequiredService<Budget>();

        Assert.Equal(
            expected,
            new SavedCount(budget.Month.Characters, budget.Month.TextCharacters, budget.Month.Calls, budget.Day.Characters, budget.Day.TextCharacters));
    }

    private static async Task AssertAfterANewStartAsync(FakeAzure azure, SavedCount expected)
    {
        PluginWithSavedRows.Rows.Value = (
            new UsageRow { Month = "2026-12", Characters = expected.Characters, TextCharacters = expected.TextCharacters, Calls = expected.Calls },
            new DayUsageRow { Day = "2026-12-07", Characters = expected.DayCharacters, TextCharacters = expected.DayTextCharacters });
        await using var hotel = await Hotels.StartAsync<PluginWithSavedRows>(azure, ("mode", "Both"));

        AssertCountedOnce(hotel, expected);
    }

    private static async Task<TimeSpan> TimeOfAsync(Task stop)
    {
        var clock = Stopwatch.StartNew();
        await stop.WaitAsync(TimeSpan.FromSeconds(30));

        return clock.Elapsed;
    }

    /// <param name="metered">What Azure counts for the call. The plugin reserved the length of the line or text.</param>
    [Theory]
    [InlineData(false, "Hello", "9", 9)]
    [InlineData(true, Door, "20", 20)]
    public async Task TheStopWaitsForAnOpenCallAndSavesTheCountOfAzure(bool isHotelText, string text, string metered, long characters)
    {
        await using var azure = new FakeAzure { MeteredUsage = metered };
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.Hold();

        if (isHotelText) {
            await hotel.AskAsync(hans, text);
            await hotel.FlushTextsAsync(azure, 1);
        }
        else {
            await hotel.SayAsync(frank, text);
            await azure.WaitForTranslateCallsAsync(1);
        }

        var stop = hotel.StopAsync();
        await Task.Delay(200);
        azure.Release();
        await stop.WaitAsync(TimeSpan.FromSeconds(30));

        var expected = new SavedCount(characters, isHotelText ? characters : 0, 1, characters, isHotelText ? characters : 0);
        Assert.Equal(expected, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, expected);
        Assert.Empty(hans.Lines());
        Assert.Empty(hans.TextAnswers());
        Assert.Empty(hotel.Failures);
        await AssertAfterANewStartAsync(azure, expected);
    }

    // The line has 11 characters and the text 13. Azure counts 17 for each call that it answers.
    [Theory]
    [InlineData(true, true, 34, 17)]
    [InlineData(true, false, 30, 13)]
    [InlineData(false, true, 28, 17)]
    [InlineData(false, false, 24, 13)]
    public async Task WithTwoOpenCallsEachAnswerInTimeCountsAndTheStopWaitsNoMoreThan3SecondsInTotal(
        bool lineIsAnswered, bool textIsAnswered, long characters, long textCharacters)
    {
        await using var azure = new FakeAzure { MeteredUsage = "17" };
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        var line = azure.Hold();
        await hotel.SayAsync(frank, "Hello there");
        await azure.WaitForTranslateCallsAsync(1);
        var text = azure.Hold();
        await hotel.AskAsync(hans, Door);
        await hotel.FlushTextsAsync(azure, 2);

        // This text still waits for its call. It does not go out any more.
        await hotel.AskAsync(hans, Window);

        var stop = hotel.StopAsync();
        var time = TimeOfAsync(stop);
        await Task.Delay(200);

        if (lineIsAnswered) {
            line.SetResult();
        }

        if (textIsAnswered) {
            text.SetResult();
        }

        var elapsed = await time;

        if (lineIsAnswered && textIsAnswered) {
            Assert.InRange(elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2.5));
        }
        else {
            Assert.InRange(elapsed, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4.5));
        }

        var expected = new SavedCount(characters, textCharacters, 2, characters, textCharacters);
        Assert.Equal(expected, SavedAtTheStop(hotel));
        Assert.Equal(2, azure.TranslateCalls.Count);
        Assert.Empty(hans.Lines());
        Assert.Empty(hans.TextAnswers());
        Assert.Empty(hotel.Failures);
        line.TrySetResult();
        text.TrySetResult();
    }

    [Fact]
    public async Task ALineThatAzureRefusesWhileThePluginStopsCostsNothing()
    {
        await using var azure = new FakeAzure { FailWith = 429 };
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.Hold();
        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);

        var stop = hotel.StopAsync();
        await Task.Delay(200);
        azure.Release();
        await stop.WaitAsync(TimeSpan.FromSeconds(30));

        var expected = new SavedCount(0, 0, 1, 0, 0);
        Assert.Equal(expected, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, expected);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    // A call that the plugin did not make is not counted as a call either.
    [Theory]
    [InlineData(CallResult.Failed, 1)]
    [InlineData(CallResult.NotSent, 0)]
    public async Task ACallThatDoesNotReachAzureGivesItsReservationBackAtTheStop(CallResult result, long calls)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWithLaterTextAnswer>(azure, files);
        var later = (LaterTextAzure)hotel.Services.GetRequiredService<AzureTranslator>();
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, Door);
        await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        var clock = Stopwatch.StartNew();

        while (later.CallCount == 0) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "The plugin did not call Azure.");
            await Task.Delay(1);
        }

        var stop = hotel.StopAsync();
        await Task.Delay(200);
        later.Reply.SetResult(new TranslateReply(result) { Unbilled = true });
        await stop.WaitAsync(TimeSpan.FromSeconds(30));

        var expected = new SavedCount(0, 0, calls, 0, 0);
        Assert.Equal(expected, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, expected);
        Assert.Empty(hans.TextAnswers());
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnAnswerThatWaitsInTheQueueWhenTheStopBeginsIsCountedOnce(bool isNotSent)
    {
        await using var azure = new FakeAzure { MeteredUsage = "9" };
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWithLaterTextAnswer>(azure, files);
        var later = (LaterTextAzure)hotel.Services.GetRequiredService<AzureTranslator>();
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");

        if (isNotSent) {
            later.Reply.SetResult(new TranslateReply(CallResult.NotSent) { Unbilled = true });
            await hotel.AskAsync(hans, Door);
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        }
        else {
            await hotel.SayAsync(frank, "Hello");
            await azure.WaitForTranslateCallsAsync(1);
        }

        // The answer is in the queue now, and nothing runs the queue before the stop.
        await Task.Delay(1000);
        await hotel.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));

        var expected = isNotSent ? new SavedCount(0, 0, 0, 0, 0) : new SavedCount(9, 0, 1, 9, 0);
        Assert.Equal(expected, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, expected);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task AStopThatGetsLessTimeEndsThenAndSavesTheReservedCount()
    {
        await using var azure = new FakeAzure { MeteredUsage = "9" };
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        await hotel.JoinAsync("Hans", "de");
        hotel.Services.GetRequiredService<StopNotes>().LessTime = TimeSpan.FromMilliseconds(300);
        azure.Hold();
        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);

        var elapsed = await TimeOfAsync(hotel.StopAsync());

        Assert.InRange(elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        Assert.Equal(new SavedCount(5, 0, 1, 5, 0), SavedAtTheStop(hotel));
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("after a translated line")]
    [InlineData("while the text files are read")]
    [InlineData("while a hotel text waits for its call")]
    public async Task AStopWithoutAnOpenCallDoesNotWait(string when)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var address = files.Texts("/texts.json", Door);
        var file = files.Add("/slow.json", HotelJson.Flat(Window));
        file.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hotel = await Hotels.StartAsync<PluginWatchingItsStop>(
            azure, ("mode", "Both"), ("text_files", when == "while the text files are read" ? files.Address("/slow.json") : address));
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        var expected = new SavedCount(0, 0, 0, 0, 0);

        if (when == "after a translated line") {
            await hotel.ChatAsync(frank, "Hello");
            expected = new SavedCount(5, 0, 1, 5, 0);
        }
        else if (when == "while a hotel text waits for its call") {
            await hotel.WaitWithQueueAsync(hotel.Services.GetRequiredService<KnownTexts>().IdleAsync);
            await hotel.AskAsync(hans, Door);
        }

        var elapsed = await TimeOfAsync(hotel.StopAsync());

        Assert.InRange(elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        Assert.Equal(expected, SavedAtTheStop(hotel));
        Assert.Empty(hotel.Failures);
    }

    // The line has 11 characters and the text 13. Azure counts 17 for each call.
    [Fact]
    public async Task TheReservedCountIsSavedWhileTheStopStillWaitsForAzure()
    {
        await using var azure = new FakeAzure { MeteredUsage = "17" };
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.Hold();
        await hotel.SayAsync(frank, "Hello there");
        await hotel.AskAsync(hans, Door);
        await hotel.FlushTextsAsync(azure, 2);
        var reserved = new SavedCount(24, 13, 2, 24, 13);

        var stop = hotel.StopAsync();
        var clock = Stopwatch.StartNew();

        // The host can end the process at any moment of the wait.
        while (await PluginWatchingItsStop.ReadAsync(hotel.Storage) != reserved && clock.Elapsed < TimeSpan.FromSeconds(2)) {
            await Task.Delay(10);
        }

        Assert.Equal(reserved, await PluginWatchingItsStop.ReadAsync(hotel.Storage));
        Assert.False(stop.IsCompleted);
        azure.Release();
        await stop.WaitAsync(TimeSpan.FromSeconds(30));

        var counted = new SavedCount(34, 17, 2, 34, 17);
        Assert.Equal(counted, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, counted);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task WorkThatDidNotStartWhenTheStopBeginsSendsNoRequestAndCostsNothing(bool isHotelText, bool runsAfterTheStop)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        var work = new HeldWork();
        work.HoldNew();

        if (isHotelText) {
            await hotel.AskAsync(hans, Door);
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        }
        else {
            await hotel.SayAsync(frank, "Hello");
        }

        work.HoldNoMore();
        await work.WaitForHeldWorkAsync();

        var stop = hotel.StopAsync();

        if (!runsAfterTheStop) {
            await Task.Delay(200);
            work.Release();
        }

        await stop.WaitAsync(TimeSpan.FromSeconds(30));
        work.Release();
        await Task.Delay(500);

        var nothing = new SavedCount(0, 0, 0, 0, 0);
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(nothing, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, nothing);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task OnlyTheCallThatWasSentBeforeTheStopCounts()
    {
        await using var azure = new FakeAzure { MeteredUsage = "17" };
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        await hotel.JoinAsync("Hans", "de");
        azure.Hold();
        await hotel.SayAsync(frank, "Hello there");
        await azure.WaitForTranslateCallsAsync(1);
        var work = new HeldWork();
        work.HoldNew();
        await hotel.SayAsync(frank, "Second line");
        work.HoldNoMore();
        await work.WaitForHeldWorkAsync();

        var stop = hotel.StopAsync();
        await Task.Delay(200);
        work.Release();
        azure.Release();
        await stop.WaitAsync(TimeSpan.FromSeconds(30));
        await Task.Delay(500);

        var first = new SavedCount(17, 0, 1, 17, 0);
        Assert.Single(azure.TranslateCalls);
        Assert.Equal(first, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, first);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IdleAsyncEndsWhenTheAnswerComesAfterTheStopHasEnded(bool isAskedBeforeTheStop)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        hotel.Services.GetRequiredService<StopNotes>().LessTime = TimeSpan.FromMilliseconds(200);
        azure.Hold();
        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);
        var translations = hotel.Services.GetRequiredService<Translations>();
        var askedBefore = translations.IdleAsync();

        // The fake hotel runs nothing of the queue after the stop, as a plugin process that ended.
        await hotel.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));
        azure.Release();

        await (isAskedBeforeTheStop ? askedBefore : translations.IdleAsync()).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new SavedCount(5, 0, 1, 5, 0), SavedAtTheStop(hotel));
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    // A file is still read, so the stop cancels a download. The work runs at that moment.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkThatRunsWhileTheStopCancelsTheFileLoadSendsNothingAndCostsNothing(bool isHotelText)
    {
        using var download = new CancelledDownload();
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var slow = files.Add("/slow.json", HotelJson.Flat(Window));
        slow.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hotel = await Hotels.StartAsync<PluginWatchingItsStop>(
            azure, ("mode", "Both"), ("text_files", $"{files.Texts("/texts.json", Door)} {files.Address("/slow.json")}"));
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        var clock = Stopwatch.StartNew();

        while (files.RequestsFor("/slow.json") == 0 || known.Find(TextHotels.HashOf(Door)) == null) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "The files were not read.");
            await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            await Task.Delay(1);
        }

        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        var work = new HeldWork();
        work.HoldNew();

        if (isHotelText) {
            await hotel.AskAsync(hans, Door);
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        }
        else {
            await hotel.SayAsync(frank, "Hello");
        }

        work.HoldNoMore();
        await work.WaitForHeldWorkAsync();
        download.Then(() =>
        {
            work.Release();

            // The stop stays here until the work has sent its request, or had the time for it.
            SpinWait.SpinUntil(() => azure.TranslateCalls.Count > 0, TimeSpan.FromSeconds(2));
        });

        await hotel.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));

        var nothing = new SavedCount(0, 0, 0, 0, 0);
        Assert.True(download.Ran, "The stop cancelled no download on its own thread.");
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(nothing, SavedAtTheStop(hotel));
        AssertCountedOnce(hotel, nothing);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AScheduledQuestionForTheLanguagesDoesNotGoOutAfterTheStop(bool runsAfterTheStop)
    {
        await using var azure = new FakeAzure();
        await using var other = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var work = new HeldWork();
        work.HoldNew();

        // A new endpoint is asked for its languages.
        await hotel.ChangeSettingAsync("azure_endpoint", other.Url);
        work.HoldNoMore();
        await work.WaitForHeldWorkAsync();

        var stop = hotel.StopAsync();

        if (!runsAfterTheStop) {
            work.Release();
        }

        await stop.WaitAsync(TimeSpan.FromSeconds(30));
        work.Release();
        await Task.Delay(500);

        Assert.Empty(other.Calls);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task AJobThatRunsAfterTheStopStartsNoCall()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await StartAsync<PluginWatchingItsStop>(azure, files);
        var hans = await hotel.JoinAsync("Hans", "de");

        // The text waits for the next run of the job.
        await hotel.AskAsync(hans, Door);
        await hotel.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));
        await hotel.Services.GetRequiredService<HotelTexts>().RunAsync(CancellationToken.None);
        await Task.Delay(500);

        var nothing = new SavedCount(0, 0, 0, 0, 0);
        Assert.Empty(azure.TranslateCalls);
        AssertCountedOnce(hotel, nothing);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task TheLanguagesAreNotAskedAgainAfterTheStop()
    {
        await using var azure = new FakeAzure { FailLanguagesWith = 500 };
        await using var hotel = await Hotels.StartAsync<PluginWithSteeredReload>(azure, ("mode", "Both"));
        Assert.Single(azure.LanguageCalls);
        await hotel.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));

        // The plugin asks again a minute after a question that failed.
        ((JumpingClock)hotel.Services.GetRequiredService<TimeProvider>()).Jump = TimeSpan.FromMinutes(2);
        await hotel.Services.GetRequiredService<Translations>().RefreshAsync();
        await Task.Delay(500);

        Assert.Single(azure.LanguageCalls);
        Assert.Empty(hotel.Failures);
    }
}
