using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>The plugin in a hotel whose catalogue, storage and messages a test can hold.</summary>
public sealed class PluginWithSlowHotel : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        T Of<T>() => (T)builder.Services.Last(service => service.ServiceType == typeof(T)).ImplementationInstance!;

        var gates = new Gates();
        var (clock, catalogue, queue, storage, client) = (Of<TimeProvider>(), Of<ICatalog>(), Of<IPluginQueue>(), Of<IStorage>(), Of<IClientMessages>());
        builder.Services.AddSingleton(gates);
        builder.Services.AddSingleton<TimeProvider>(new JumpingClock(clock));
        builder.Services.AddSingleton<ICatalog>(new SteeredCatalog(catalogue));
        builder.Services.AddSingleton<IPluginQueue>(new CountingQueue(queue));
        builder.Services.AddSingleton<IStorage>(new GatedStorage(storage, gates));
        builder.Services.AddSingleton<IClientMessages>(new GatedClients(client, gates));
        base.Configure(builder);
    }
}

/// <summary>
/// What the plugin learns about the catalogue while a player's answer waits for storage or for the message before it, what it does with a
/// page that is too large, and what its state says.
/// </summary>
public sealed class CatalogueClosingTests
{
    private const string Staff = "catalog.staff";
    private const string FileText = "Words of a file";
    private const string Caption = "Summer chairs";
    private const string Saved = "For warm days.";
    private const string Unsaved = "Look at these.";

    private static string Translated(string text) => $"[de] {text}";

    private static CatalogPageInfo Summer(string permission = "") => new(3, -1, Caption, [Saved, Unsaved], permission);

    /// <summary>A catalogue in use, with a load that reads a failed file again and now waits for the revision of the catalogue.</summary>
    private sealed class SlowHotel : IAsyncDisposable
    {
        public FakeAzure Azure { get; } = new();

        private TextServer Files { get; } = new();

        public FakeHotel Hotel { get; private set; } = null!;

        public SteeredCatalog Catalogue => (SteeredCatalog)Hotel.Services.GetRequiredService<ICatalog>();

        public Gates Gates => Hotel.Services.GetRequiredService<Gates>();

        private CountingQueue Queue => (CountingQueue)Hotel.Services.GetRequiredService<IPluginQueue>();

        public static Task<SlowHotel> StartAsync(params CatalogPageInfo[] pages) => StartAsync([], pages);

        public static async Task<SlowHotel> StartAsync((string Name, string Value)[] settings, params CatalogPageInfo[] pages)
        {
            var slow = new SlowHotel();
            var late = slow.Files.Add("/late.json", HotelJson.Flat("Late words"));
            late.Status = 500;
            var hotel = slow.Hotel = await TextHotels.StartAsync<PluginWithSlowHotel>(slow.Azure,
                $"{slow.Files.Address("/late.json")} {slow.Files.Texts("/good.json", FileText)}", settings);
            hotel.LoadCatalog(pages);
            await hotel.PassMinutesAsync(2);
            await hotel.SaveAsync("de", FileText, Translated(FileText));

            late.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
            late.Status = 200;
            ((JumpingClock)hotel.Services.GetRequiredService<TimeProvider>()).Jump += TimeSpan.FromMinutes(10);
            await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
            await slow.DriveUntilAsync(() => slow.Files.RequestsFor("/late.json") == 2, "the file to be read again");
            slow.Catalogue.HoldRevisions();
            late.Held.SetResult();
            await slow.DriveUntilAsync(() => slow.Catalogue.HeldRevisions == 1, "the load to ask for the revision");

            return slow;
        }

        private async Task DriveUntilAsync(Func<bool> condition, string what)
        {
            var clock = Stopwatch.StartNew();

            while (!condition()) {
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), $"Waited too long for {what}.");
                await Hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
                await Task.Delay(1);
            }
        }

        /// <summary>Lets the queue run until a step of it waits for this gate, and returns the task of that step.</summary>
        public async Task<Task> RunUntilHeldAsync(Task step, Gate gate)
        {
            var clock = Stopwatch.StartNew();

            while (gate.Waiting == 0) {
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "Nothing waited for the gate.");

                if (step.IsCompleted) {
                    await step;
                    step = Hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
                }

                await Task.Delay(1);
            }

            return step;
        }

        /// <summary>Hands the load its revision, and waits until the load has it. The queue does not run for this.</summary>
        public Task LetTheRevisionArriveAsync() => Task.Run(LetTheRevisionArrive);

        /// <summary>The same for code that cannot wait with <c>await</c>.</summary>
        public void LetTheRevisionArrive()
        {
            var (posts, asked) = (Queue.Posts, Catalogue.PagesAsked);
            Catalogue.ReleaseRevision();

            // The load shows that it has the answer: it hands something to the queue, or it asks for the pages.
            Assert.True(SpinWait.SpinUntil(() => Queue.Posts != posts || Catalogue.PagesAsked != asked, TimeSpan.FromSeconds(30)),
                "The load did not go on after the revision.");
        }

        public static async Task ReleaseAsync(Gate gate, Task step)
        {
            gate.Holds = false;
            gate.Release();
            await step.WaitAsync(TimeSpan.FromSeconds(30));
        }

        public async ValueTask DisposeAsync()
        {
            Gates.Reads.Holds = Gates.Saves.Holds = Gates.Sends.Holds = false;
            Gates.Release();
            Catalogue.ReleaseRevision();
            await Hotel.DisposeAsync();
            await Files.DisposeAsync();
            await Azure.DisposeAsync();
        }
    }

    private static List<string?> AnswersTo(FakePlayer player, params string[] texts) =>
        texts.Select(text => player.TextAnswers().LastOrDefault(answer => answer.Hash == HashOf(text))?.Text).ToList();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AClosingWhileSavedTextsAreReadStopsTheirAnswers(bool isFailedCall)
    {
        await using var slow = await SlowHotel.StartAsync(Summer());
        var hotel = slow.Hotel;
        await hotel.SaveAsync("de", Caption, Translated(Caption));
        // An empty row says that the text has no translation.
        await hotel.SaveAsync("de", Saved, "");
        var kurt = await hotel.JoinAsync("Kurt", "de");
        slow.Gates.Reads.Holds = true;
        var asking = hotel.AskAsync(kurt, Caption, Saved, FileText);
        Assert.Equal(1, slow.Gates.Reads.Waiting);

        if (isFailedCall) {
            slow.Catalogue.RevisionError = new PluginCallException(CallError.RateLimited, "Too many calls.");
        }
        else {
            hotel.LoadCatalog(Summer(Staff));
        }

        await slow.LetTheRevisionArriveAsync();
        await SlowHotel.ReleaseAsync(slow.Gates.Reads, asking);

        Assert.Equal([null, null, Translated(FileText)], AnswersTo(kurt, Caption, Saved, FileText));

        slow.Catalogue.RevisionError = null;
        await hotel.PassMinutesAsync(1);
        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal(isFailedCall ? [Translated(Caption), ""] : ["", ""], await hotel.TranslateTextsAsync(gina, Caption, Saved));
    }

    [Fact]
    public async Task AClosingWhileAFreshTranslationIsSavedStopsItsAnswer()
    {
        await using var slow = await SlowHotel.StartAsync(Summer());
        var hotel = slow.Hotel;
        var kurt = await hotel.JoinAsync("Kurt", "de");
        await hotel.AskAsync(kurt, Unsaved);
        slow.Gates.Saves.Holds = true;
        var saving = await slow.RunUntilHeldAsync(hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250)), slow.Gates.Saves);

        hotel.LoadCatalog(Summer(Staff));
        await slow.LetTheRevisionArriveAsync();
        await SlowHotel.ReleaseAsync(slow.Gates.Saves, saving);

        Assert.Equal([null], AnswersTo(kurt, Unsaved));
    }

    [Fact]
    public async Task AClosingBetweenTwoMessagesOfOneAnswerStopsTheSecondOne()
    {
        // The translations of these texts are too large for one message together.
        var texts = Enumerable.Range(1, 12).Select(number => $"Long text {number}: {string.Join(' ', Enumerable.Repeat("chairs", 150))}").ToArray();
        var pages = new CatalogPageInfo(3, -1, Caption, texts, "");
        await using var slow = await SlowHotel.StartAsync(pages);
        var hotel = slow.Hotel;

        foreach (var text in texts) {
            await hotel.SaveAsync("de", text, Translated(string.Join(' ', Enumerable.Repeat("Stuehle", 600))) + text[..13]);
        }

        var kurt = await hotel.JoinAsync("Kurt", "de");
        slow.Gates.Sends.Holds = true;
        var asking = hotel.AskAsync(kurt, [.. texts, FileText]);
        Assert.Equal(1, slow.Gates.Sends.Waiting);

        hotel.LoadCatalog(pages with { RequiredPermission = Staff });
        await slow.LetTheRevisionArriveAsync();
        await SlowHotel.ReleaseAsync(slow.Gates.Sends, asking);

        var messages = kurt.Messages.OfType<TextsMessage>().ToList();
        var first = messages[0].Texts.Count(answer => answer.Hash != HashOf(FileText));
        Assert.InRange(first, 1, texts.Length - 1);
        Assert.Equal(first, kurt.TextAnswers().Count(answer => answer.Hash != HashOf(FileText)));
        Assert.Equal([Translated(FileText)], AnswersTo(kurt, FileText));
    }

    [Fact]
    public async Task AClosingWhileTheMessageToOnePlayerGoesOutStopsTheMessageToTheNext()
    {
        await using var slow = await SlowHotel.StartAsync(Summer());
        var hotel = slow.Hotel;
        var kurt = await hotel.JoinAsync("Kurt", "de");
        var gina = await hotel.JoinAsync("Gina", "de");
        await hotel.AskAsync(kurt, Unsaved);
        await hotel.AskAsync(gina, Unsaved);
        slow.Gates.Sends.Holds = true;
        var sending = await slow.RunUntilHeldAsync(hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250)), slow.Gates.Sends);

        hotel.LoadCatalog(Summer(Staff));
        await slow.LetTheRevisionArriveAsync();
        await SlowHotel.ReleaseAsync(slow.Gates.Sends, sending);

        Assert.Equal([Translated(Unsaved)], kurt.TextAnswers().Concat(gina.TextAnswers()).Select(answer => answer.Text));
    }

    [Fact]
    public async Task APageThatClosesAfterTheJobCheckedItsTextCausesNoCallAndNoCount()
    {
        const string open = "Beach chairs";
        const string openToo = "Sit by the sea.";
        var beach = new CatalogPageInfo(4, -1, open, [openToo]);
        // All three texts together are the day of the player, so a text that stays counted leaves no room for the open ones.
        var day = (Unsaved.Length + open.Length + openToo.Length).ToString();
        await using var slow = await SlowHotel.StartAsync([("player_text_characters_per_day", day)], Summer(), beach);
        var hotel = slow.Hotel;
        var clock = (JumpingClock)hotel.Services.GetRequiredService<TimeProvider>();
        var budget = hotel.Services.GetRequiredService<Budget>();
        var kurt = await hotel.JoinAsync("Kurt", "de");
        await hotel.AskAsync(kurt, Unsaved, open, openToo);
        var isClosed = false;

        // The page closes while the job counts the call, which is after it checked the texts.
        clock.Reading = () =>
        {
            if (new StackTrace().GetFrames().Any(frame => frame.GetMethod() is { Name: nameof(Budget.ReserveTexts) } method && method.DeclaringType == typeof(Budget))) {
                clock.Reading = () => { };
                hotel.LoadCatalog(Summer(Staff), beach);
                slow.LetTheRevisionArrive();
                isClosed = true;
            }
        };
        await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        await hotel.SettleTextsAsync();

        Assert.True(isClosed);
        Assert.Empty(slow.Azure.TextCalls());
        Assert.Empty(kurt.TextAnswers());
        Assert.Equal((0, 0, 0), (budget.Month.Characters, budget.Month.TextCharacters, budget.Month.Calls));
        Assert.Equal((0, 0), (budget.Day.Characters, budget.Day.TextCharacters));

        Assert.Equal([Translated(open), Translated(openToo)], await hotel.TranslateTextsAsync(kurt, open, openToo));
        Assert.Equal([open, openToo], slow.Azure.SentTexts());
        Assert.Equal(1, budget.Month.Calls);
    }

    [Fact]
    public async Task ARetryOfAFileAndTheDailyReadDoNotAskForPagesThatAreTooLarge()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/late.json", HotelJson.Flat("Late words")).Status = 500;
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, files.Address("/late.json"));
        var catalogue = (SteeredCatalog)hotel.Services.GetRequiredService<ICatalog>();
        var clock = (JumpingClock)hotel.Services.GetRequiredService<TimeProvider>();
        var staff = await hotel.StaffAsync();
        catalogue.PagesError = new PluginCallException(CallError.Invalid, "A page is too large.");
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(1);
        var (asked, tries) = (catalogue.PagesAsked, files.RequestsFor("/late.json"));

        foreach (var wait in new[] { TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10), TimeSpan.FromDays(1) }) {
            clock.Jump += wait;
            await hotel.PassMinutesAsync(1);
        }

        Assert.Equal(tries + 3, files.RequestsFor("/late.json"));
        Assert.Equal(asked, catalogue.PagesAsked);
        Assert.EndsWith(", the catalogue", await hotel.StatusAsync(staff));
        Assert.Single(hotel.Warnings(), warning => warning.Contains("catalogue", StringComparison.OrdinalIgnoreCase));

        // Another catalogue is asked for, also when the next try of a file is not due.
        catalogue.PagesError = null;
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(1);

        Assert.Equal(asked + 1, catalogue.PagesAsked);
        Assert.DoesNotContain(", the catalogue", await hotel.StatusAsync(staff));
    }

    [Fact]
    public async Task TheStateNamesTheCatalogueOnlyWhileItsTextsAreInUse()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, "");
        var catalogue = (SteeredCatalog)hotel.Services.GetRequiredService<ICatalog>();
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);
        await hotel.SaveAsync("de", Caption, Translated(Caption));
        var staff = await hotel.StaffAsync();
        var kurt = await hotel.JoinAsync("Kurt", "de");

        // The check sees the new catalogue before the pages of it arrive, which were asked for earlier.
        catalogue.ReadsAtRelease = true;
        catalogue.Hold();
        hotel.LoadCatalog(Summer());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        var clock = Stopwatch.StartNew();

        while (catalogue.HeldReads == 0) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "The pages were not asked for.");
            await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            await Task.Delay(1);
        }

        hotel.LoadCatalog(Summer());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        catalogue.Release();
        await hotel.WaitWithQueueAsync(hotel.Services.GetRequiredService<KnownTexts>().IdleAsync);

        await hotel.AskAsync(kurt, Caption);
        var isInUse = AnswersTo(kurt, Caption)[0] == Translated(Caption);
        var status = await hotel.StatusAsync(staff);
        Assert.Equal(isInUse, status.Contains("and the catalogue"));
        Assert.DoesNotContain("Not read: the catalogue", status);
        Assert.DoesNotContain(", the catalogue", status);

        await hotel.PassMinutesAsync(1);
        Assert.Contains("and the catalogue", await hotel.StatusAsync(staff));
    }
}
