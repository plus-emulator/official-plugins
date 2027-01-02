using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>Takes calls for hotel texts, notes what each had and when it began, and answers none.</summary>
public sealed class RecordingAzure(TimeProvider clock) : AzureTranslator(clock)
{
    public ConcurrentQueue<(IReadOnlyList<string> Texts, long At)> Calls { get; } = new();

    public override Task<TranslateReply> TranslateTextsAsync(Connection connection, IReadOnlyList<string> texts, string from, string to, TimeSpan timeout)
    {
        Calls.Enqueue((texts, Stopwatch.GetTimestamp()));

        return Task.FromResult(new TranslateReply(CallResult.Done));
    }
}

public sealed class PluginWithRecordingAzure : PluginWithSlowHotel
{
    public override void Configure(IPluginBuilder builder)
    {
        base.Configure(builder);
        builder.Services.AddSingleton<AzureTranslator>(services => new RecordingAzure(services.GetRequiredService<TimeProvider>()));
    }
}

/// <summary>
/// The catalogue closes while the plugin checks the texts of a message or of a call, one after the other. Nothing of the plugin runs between
/// two of these checks that a test could use, so another thread closes the catalogue a short time after a moment just before them, and the
/// test tries many such times. Each try moves the time towards the checks: later when the catalogue closed before them, and earlier when it
/// closed after them.
/// </summary>
public sealed class CatalogueBatchTests
{
    private const int Tries = 150;

    private enum Closed
    {
        BeforeTheChecks,
        AfterTheChecks,
        DuringTheChecksAndTheBatchWentOut,
    }

    /// <summary>Closes the catalogue from its own thread, a given time after <see cref="Begin"/>.</summary>
    private sealed class TimedClosing
    {
        private readonly Thread _thread;
        private volatile bool _hasBegun;
        private long _doneAt;

        public TimedClosing(Action close, long delay)
        {
            _thread = new Thread(() =>
            {
                SpinWait.SpinUntil(() => _hasBegun, TimeSpan.FromSeconds(10));
                var from = Stopwatch.GetTimestamp();

                while (Stopwatch.GetTimestamp() - from < delay) {
                    Thread.SpinWait(5);
                }

                // The load takes the answer on this thread, so the catalogue is closed when this returns.
                close();
                Volatile.Write(ref _doneAt, Stopwatch.GetTimestamp());
            });
            _thread.Start();
        }

        public long DoneAt => Volatile.Read(ref _doneAt);

        public void Begin() => _hasBegun = true;

        public void Wait()
        {
            Begin();
            Assert.True(_thread.Join(TimeSpan.FromSeconds(30)), "The catalogue was not closed.");
        }
    }

    /// <summary>A catalogue in use, and a file that always fails, so that a load can be made to run at any time.</summary>
    private sealed class Hotel : IAsyncDisposable
    {
        private readonly FakeAzure _azure = new();
        private readonly TextServer _files = new();
        private HotelFile _late = null!;

        public FakeHotel Fake { get; private set; } = null!;

        private SteeredCatalog Catalogue => (SteeredCatalog)Fake.Services.GetRequiredService<ICatalog>();

        public static async Task<Hotel> StartAsync(IReadOnlyList<IReadOnlyList<string>> files, params CatalogPageInfo[] pages)
        {
            var hotel = new Hotel();
            hotel._late = hotel._files.Add("/late.json", HotelJson.Flat("Late words"));
            hotel._late.Status = 500;
            var addresses = files.Select((texts, number) => hotel._files.Texts($"/{number}.json", [.. texts])).Prepend(hotel._files.Address("/late.json"));
            hotel.Fake = await TextHotels.StartAsync<PluginWithRecordingAzure>(hotel._azure, string.Join(' ', addresses), ("monthly_characters", "0"),
                ("characters_per_minute", "0"), ("player_texts_per_minute", "0"), ("player_text_characters_per_day", "0"));
            hotel.Fake.LoadCatalog(pages);
            await hotel.Fake.PassMinutesAsync(2);

            return hotel;
        }

        private async Task DriveUntilAsync(Func<bool> condition, string what)
        {
            var clock = Stopwatch.StartNew();

            while (!condition()) {
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), $"Waited too long for {what}.");
                await Fake.PublishAsync(new RoomLoaded(Hotels.Garden));
                await Task.Yield();
            }
        }

        /// <summary>
        /// Makes many tries. Each has a load that waits for the revision of the catalogue while the catalogue is in use, and lets
        /// <paramref name="batch"/> begin the closing and say when the catalogue closed.
        /// </summary>
        /// <param name="tooMany">The number of tries with a batch that went out and should not have, at which the test fails.</param>
        public async Task TryToCloseDuringTheChecksAsync(int tooMany, Func<TimedClosing, Task<Func<Closed>>> batch)
        {
            var (delay, least) = (0L, Stopwatch.Frequency / 500_000);
            var counts = new int[3];

            for (var number = 1; number <= Tries; number++) {
                var (requests, revisions) = (_files.RequestsFor("/late.json"), Catalogue.HeldRevisions);
                _late.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
                ((JumpingClock)Fake.Services.GetRequiredService<TimeProvider>()).Jump += TimeSpan.FromMinutes(10);
                await Fake.AdvanceAsync(TimeSpan.FromMinutes(1));
                await DriveUntilAsync(() => _files.RequestsFor("/late.json") > requests, "the file to be read again");
                Catalogue.HoldRevisions(inline: true);
                _late.Held.SetResult();
                await DriveUntilAsync(() => Catalogue.HeldRevisions > revisions, "the load to ask for the revision");

                // A failed call closes the catalogue, and the next run of the job reads it again.
                Catalogue.RevisionError = new PluginCallException(CallError.RateLimited, "Too many calls.");
                var closing = new TimedClosing(Catalogue.ReleaseRevision, delay);
                var outcome = await batch(closing);
                closing.Wait();
                var closed = outcome();
                Catalogue.RevisionError = null;

                counts[(int)closed]++;
                Assert.True(counts[(int)Closed.DuringTheChecksAndTheBatchWentOut] < tooMany,
                    $"Try {number}: {tooMany} batches with a catalogue text went out although the catalogue closed while their texts were checked.");

                if (closed != Closed.DuringTheChecksAndTheBatchWentOut) {
                    delay = Math.Max(0, delay + (closed == Closed.BeforeTheChecks ? 1 : -1) * (delay / 8 + least));
                }

                await Fake.SettleTextsAsync();
                await Fake.AdvanceAsync(TimeSpan.FromMinutes(1));
                await Fake.SettleTextsAsync();
            }

            // Without both, the catalogue never closed near the checks, and the tries say nothing.
            Assert.True(counts[(int)Closed.BeforeTheChecks] > 0 && counts[(int)Closed.AfterTheChecks] > 0,
                $"The catalogue closed {counts[0]} times before the checks and {counts[1]} times after them.");
        }

        public async ValueTask DisposeAsync()
        {
            await Fake.DisposeAsync();
            await _files.DisposeAsync();
            await _azure.DisposeAsync();
        }
    }

    [Fact]
    public async Task AMessageHasAllOrNoneOfTheCatalogueTextsThatCloseTogether()
    {
        // 300 captions under one page, which closes them all at once.
        var captions = Enumerable.Range(1, 300).Select(number => $"Chair number {number} of the summer house").ToArray();
        var pages = captions.Select((caption, number) => new CatalogPageInfo(number + 2, 1, caption, []))
            .Prepend(new CatalogPageInfo(1, -1, "All chairs", []));
        await using var hotel = await Hotel.StartAsync([], [.. pages]);

        foreach (var caption in captions) {
            await hotel.Fake.SaveAsync("de", caption, "[de] " + caption);
        }

        var kurt = await hotel.Fake.JoinAsync("Kurt", "de");
        var gates = hotel.Fake.Services.GetRequiredService<Gates>();

        // A message shows by itself that the catalogue closed in the middle of its checks, so one such message is too many.
        await hotel.TryToCloseDuringTheChecksAsync(1, async closing =>
        {
            var before = kurt.Messages.Count;
            // The plugin asks whether the client is there just before it puts the message together.
            gates.ReadyAsked = () =>
            {
                gates.ReadyAsked = () => { };
                closing.Begin();
            };
            await hotel.Fake.AskAsync(kurt, captions);
            var answered = kurt.Messages.Skip(before).OfType<TextsMessage>().Sum(message => message.Texts.Count);

            return () => answered == 0 ? Closed.BeforeTheChecks
                : answered == captions.Length ? Closed.AfterTheChecks : Closed.DuringTheChecksAndTheBatchWentOut;
        });
    }

    [Fact]
    public async Task ACallDoesNotBeginWithACatalogueTextThatClosedWhileTheOtherTextsWereChecked()
    {
        const string caption = "Summer chairs";
        // The texts of the files stay known, so only the caption, which is checked first, can close.
        var files = Enumerable.Range(1, 99).Select(number => $"Words number {number} of a file of the hotel").Chunk(6).ToArray();
        await using var hotel = await Hotel.StartAsync(files, new CatalogPageInfo(3, -1, caption, []));
        var kurt = await hotel.Fake.JoinAsync("Kurt", "de");
        var clock = (JumpingClock)hotel.Fake.Services.GetRequiredService<TimeProvider>();
        var azure = (RecordingAzure)hotel.Fake.Services.GetRequiredService<AzureTranslator>();
        string[] texts = [caption, .. files.SelectMany(some => some)];
        // A call that begins this long after the catalogue closed did not check the caption after that. A stop of the thread between the
        // last check and the begin of the call looks the same, so a few such calls are allowed.
        var most = Stopwatch.Frequency / 20_000;

        // The first call compiles code between the last check and its begin.
        for (var warmUp = 0; warmUp < 3; warmUp++) {
            await hotel.Fake.AskAsync(kurt, texts);
            await hotel.Fake.AdvanceAsync(TimeSpan.FromMilliseconds(250));
            await hotel.Fake.SettleTextsAsync();
        }

        Assert.Equal(3, azure.Calls.Count);

        await hotel.TryToCloseDuringTheChecksAsync(5, async closing =>
        {
            var before = azure.Calls.Count;
            await hotel.Fake.AskAsync(kurt, texts);
            // The job counts the call just before it starts it.
            clock.Reading = () =>
            {
                if (new StackTrace().GetFrames().Any(frame => frame.GetMethod() is { Name: nameof(Budget.ReserveTexts) } method && method.DeclaringType == typeof(Budget))) {
                    clock.Reading = () => { };
                    closing.Begin();
                }
            };
            await hotel.Fake.AdvanceAsync(TimeSpan.FromMilliseconds(250));
            closing.Wait();
            await hotel.Fake.SettleTextsAsync();
            var calls = azure.Calls.Skip(before).Where(call => call.Texts.Contains(caption)).ToList();

            return () => calls.Count == 0 ? Closed.BeforeTheChecks
                : calls[0].At - closing.DoneAt > most ? Closed.DuringTheChecksAndTheBatchWentOut : Closed.AfterTheChecks;
        });
    }
}
