using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>The catalogue of the hotel, which a test can break, or whose pages it can hand over late.</summary>
public sealed class SteeredCatalog(ICatalog hotel) : ICatalog
{
    private TaskCompletionSource? _held;
    private TaskCompletionSource? _heldRevision;
    private int _heldReads;
    private int _heldRevisions;
    private int _pagesAsked;

    public Exception? PagesError { get; set; }

    public Exception? RevisionError { get; set; }

    /// <summary>A held read hands over the pages that the hotel has at <see cref="Release"/>, not those of the time of the ask.</summary>
    public bool ReadsAtRelease { get; set; }

    public int HeldReads => Volatile.Read(ref _heldReads);

    public int HeldRevisions => Volatile.Read(ref _heldRevisions);

    public int PagesAsked => Volatile.Read(ref _pagesAsked);

    /// <summary>The reads of the pages from now on take the pages that the hotel has then, and hand them over after <see cref="Release"/>.</summary>
    public void Hold() => _held = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release()
    {
        var held = _held;
        _held = null;
        held?.TrySetResult();
    }

    /// <summary>The revision calls from now on are answered after <see cref="ReleaseRevision"/>, with what is true then.</summary>
    /// <param name="inline">The caller takes the answer on the thread that releases it, before the release returns.</param>
    public void HoldRevisions(bool inline = false) => _heldRevision = new(inline ? TaskCreationOptions.None : TaskCreationOptions.RunContinuationsAsynchronously);

    public void ReleaseRevision()
    {
        var held = _heldRevision;
        _heldRevision = null;
        held?.TrySetResult();
    }

    public async ValueTask<CatalogPages> PagesAsync()
    {
        Interlocked.Increment(ref _pagesAsked);

        if (PagesError is { } error) {
            throw error;
        }

        var held = _held;
        var pages = await hotel.PagesAsync();

        if (held != null) {
            Interlocked.Increment(ref _heldReads);
            await held.Task;
        }

        return held != null && ReadsAtRelease ? await hotel.PagesAsync() : pages;
    }

    public async ValueTask<int> RevisionAsync()
    {
        if (_heldRevision is { } held) {
            Interlocked.Increment(ref _heldRevisions);
            await held.Task;
        }

        return RevisionError is { } error ? throw error : await hotel.RevisionAsync();
    }
}

/// <summary>The clock of the hotel, whose passed time a test can let jump without running the jobs of that time.</summary>
public sealed class JumpingClock(TimeProvider hotel) : TimeProvider
{
    public TimeSpan Jump { get; set; }

    /// <summary>Runs at each read of the time, so that a test can make something happen at that moment.</summary>
    public Action Reading { get; set; } = () => { };

    public override DateTimeOffset GetUtcNow()
    {
        Reading();

        return hotel.GetUtcNow();
    }

    public override TimeZoneInfo LocalTimeZone => hotel.LocalTimeZone;

    public override long TimestampFrequency => hotel.TimestampFrequency;

    public override long GetTimestamp()
    {
        Reading();

        return hotel.GetTimestamp() + (long)(Jump.TotalSeconds * hotel.TimestampFrequency);
    }
}

public sealed class PluginWithSteeredReload : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var clock = (TimeProvider)builder.Services.Last(service => service.ServiceType == typeof(TimeProvider)).ImplementationInstance!;
        var catalogue = (ICatalog)builder.Services.Last(service => service.ServiceType == typeof(ICatalog)).ImplementationInstance!;
        builder.Services.AddSingleton<TimeProvider>(new JumpingClock(clock));
        builder.Services.AddSingleton<ICatalog>(new SteeredCatalog(catalogue));
        base.Configure(builder);
    }
}

/// <summary>What is known while the plugin reads a new catalogue, and what happens to an answer whose text is gone.</summary>
public sealed class CatalogueReloadTests
{
    private const string FileText = "Words of a file";
    private const string Staff = "catalog.staff";

    private static string Translated(string text) => $"[de] {text}";

    private static CatalogPageInfo Summer(string permission = "") => new(3, -1, "Summer chairs", ["For warm days."], permission);

    private static CatalogPageInfo Beach => new(4, -1, "Beach chairs", []);

    private static SteeredCatalog CatalogueOf(FakeHotel hotel) => (SteeredCatalog)hotel.Services.GetRequiredService<ICatalog>();

    private static void JumpToTheNextTryOfAFile(FakeHotel hotel) => ((JumpingClock)hotel.Services.GetRequiredService<TimeProvider>()).Jump += TimeSpan.FromMinutes(10);

    /// <summary>Waits for something that a load does, and runs the queue meanwhile, because a load can wait for the queue.</summary>
    private static async Task WaitUntilAsync(FakeHotel hotel, Func<bool> condition, string what)
    {
        var clock = Stopwatch.StartNew();

        while (!condition()) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), $"Waited too long for {what}.");
            await TakeOverAsync(hotel);
            await Task.Delay(10);
        }
    }

    /// <summary>Lets the plugin's queue take what a load handed to it, also while that load or a call is still held.</summary>
    private static Task TakeOverAsync(FakeHotel hotel) => hotel.PublishAsync(new RoomLoaded(Hotels.Garden));

    /// <summary>The answers that the player got for these texts so far, with null for a text that got none.</summary>
    private static List<string?> AnswersTo(FakePlayer player, params string[] texts) =>
        texts.Select(text => player.TextAnswers().LastOrDefault(answer => answer.Hash == HashOf(text))?.Text).ToList();

    /// <summary>Asks for texts whose translation is saved, so their answers need no call, and does not wait for a load.</summary>
    private static async Task<List<string?>> AskNowAsync(FakeHotel hotel, string name, params string[] texts)
    {
        var player = await hotel.JoinAsync(name, "de");
        await hotel.AskAsync(player, texts);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));

        return AnswersTo(player, texts);
    }

    private static void AssertNoCatalogueWarning(FakeHotel hotel) =>
        Assert.DoesNotContain(hotel.Warnings(), warning => warning.Contains("catalogue", StringComparison.OrdinalIgnoreCase));

    private static async Task AssertCatalogueNotMissingAsync(FakeHotel hotel, FakePlayer staff)
    {
        var status = await hotel.StatusAsync(staff);
        Assert.DoesNotContain("Not read: the catalogue", status);
        Assert.DoesNotContain(", the catalogue", status);
    }

    [Fact]
    public async Task ACatalogueTextIsNotKnownFromTheRunThatSeesANewRevisionAlsoWhileFilesAreReadFirst()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var late = files.Add("/late.json", HotelJson.Flat("Late words"));
        late.Status = 500;
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, $"{files.Address("/late.json")} {files.Texts("/good.json", FileText)}");
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);
        var staff = await hotel.StaffAsync();
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs"), Translated("For warm days."), Translated(FileText)],
            await hotel.TranslateTextsAsync(hans, "Summer chairs", "For warm days.", FileText));

        // The same run sees the new catalogue and tries the file again, which takes long.
        late.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        late.Status = 200;
        JumpToTheNextTryOfAFile(hotel);
        hotel.LoadCatalog(Summer(Staff));
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(hotel, () => files.RequestsFor("/late.json") == 2, "the file to be read again");

        Assert.Equal([null, null, Translated(FileText), null],
            await AskNowAsync(hotel, "Kurt", "Summer chairs", "For warm days.", FileText, "Not a text of the hotel"));
        AssertNoCatalogueWarning(hotel);
        await AssertCatalogueNotMissingAsync(hotel, staff);

        late.Held.SetResult();
        await hotel.SettleTextsAsync();

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal(["", "", Translated(FileText), Translated("Late words")],
            await hotel.TranslateTextsAsync(gina, "Summer chairs", "For warm days.", FileText, "Late words"));
        AssertNoCatalogueWarning(hotel);
    }

    [Fact]
    public async Task ARevisionThatChangesWhileFilesAreReadDropsTheCatalogueTextsAndNoLaterHandOverBringsThemBack()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var first = files.Add("/first.json", HotelJson.Flat("Words of the first file"));
        var second = files.Add("/second.json", HotelJson.Flat("Words of the second file"));
        (first.Status, second.Status) = (500, 500);
        var addresses = $"{files.Address("/first.json")} {files.Address("/second.json")} {files.Texts("/good.json", FileText)}";
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, addresses);
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs"), Translated(FileText)], await hotel.TranslateTextsAsync(hans, "Summer chairs", FileText));

        // A load of the two files starts while the catalogue is still the same.
        first.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        second.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        (first.Status, second.Status) = (200, 200);
        JumpToTheNextTryOfAFile(hotel);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(hotel, () => files.RequestsFor("/first.json") == 2, "the first file to be read again");

        hotel.LoadCatalog(Summer(Staff), Beach);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await TakeOverAsync(hotel);

        Assert.Equal([null, Translated(FileText)], await AskNowAsync(hotel, "Kurt", "Summer chairs", FileText));

        // The load hands the first file over, which must not bring the old catalogue back.
        first.Held.SetResult();
        await WaitUntilAsync(hotel, () => files.RequestsFor("/second.json") == 2, "the second file to be read again");
        await TakeOverAsync(hotel);

        Assert.Equal([null, Translated(FileText)], await AskNowAsync(hotel, "Gina", "Summer chairs", FileText));

        second.Held.SetResult();
        await hotel.SettleTextsAsync();
        await hotel.PassMinutesAsync(1);

        var lena = await hotel.JoinAsync("Lena", "de");
        Assert.Equal(["", Translated("Beach chairs"), Translated(FileText)], await hotel.TranslateTextsAsync(lena, "Summer chairs", "Beach chairs", FileText));
        AssertNoCatalogueWarning(hotel);
    }

    [Fact]
    public async Task PagesThatArriveAfterANewerRevisionWasSeenDoNotBringTheirTextsBack()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, files.Texts("/texts.json", FileText));
        var catalogue = CatalogueOf(hotel);
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);
        await hotel.SaveAsync("de", "Winter chairs", "Winterstühle");
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs"), Translated(FileText)], await hotel.TranslateTextsAsync(hans, "Summer chairs", FileText));

        catalogue.Hold();
        hotel.LoadCatalog(new CatalogPageInfo(5, -1, "Winter chairs", []));
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(hotel, () => catalogue.HeldReads == 1, "the read of the pages");

        Assert.Equal([null, Translated(FileText)], await AskNowAsync(hotel, "Kurt", "Summer chairs", FileText));

        // The page of the held read is closed again before that read ends.
        hotel.LoadCatalog(new CatalogPageInfo(5, -1, "Winter chairs", [], Staff), Beach);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        catalogue.Release();
        await hotel.WaitWithQueueAsync(hotel.Services.GetRequiredService<KnownTexts>().IdleAsync);
        await TakeOverAsync(hotel);

        Assert.NotEqual("Winterstühle", (await AskNowAsync(hotel, "Gina", "Winter chairs")).Single());

        await hotel.PassMinutesAsync(1);

        var lena = await hotel.JoinAsync("Lena", "de");
        Assert.Equal(["", Translated("Beach chairs")], await hotel.TranslateTextsAsync(lena, "Winter chairs", "Beach chairs"));
        AssertNoCatalogueWarning(hotel);
    }

    [Fact]
    public async Task PagesThatWereAskedForBeforeACheckFailedDoNotBringTheirTextsBack()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, "");
        var catalogue = CatalogueOf(hotel);
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs")], await hotel.TranslateTextsAsync(hans, "Summer chairs"));

        // The read of a catalogue in which the page is still open takes long.
        catalogue.Hold();
        hotel.LoadCatalog(Summer());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(hotel, () => catalogue.HeldReads == 1, "the read of the pages");

        // The page is closed, and the check that would see that fails.
        hotel.LoadCatalog(Summer(Staff));
        catalogue.RevisionError = new PluginCallException(CallError.RateLimited, "Too many calls.");
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        catalogue.RevisionError = null;
        catalogue.Release();
        await hotel.WaitWithQueueAsync(hotel.Services.GetRequiredService<KnownTexts>().IdleAsync);

        Assert.NotEqual(Translated("Summer chairs"), (await AskNowAsync(hotel, "Kurt", "Summer chairs")).Single());

        await hotel.PassMinutesAsync(1);

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal([""], await hotel.TranslateTextsAsync(gina, "Summer chairs"));
    }

    [Fact]
    public async Task ARevisionThatALoadSeesClosesTheCatalogueTextsBeforeThePagesArrive()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var late = files.Add("/late.json", HotelJson.Flat("Late words"));
        late.Status = 500;
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, $"{files.Address("/late.json")} {files.Texts("/good.json", FileText)}");
        var catalogue = CatalogueOf(hotel);
        var budget = hotel.Services.GetRequiredService<Budget>();
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs"), Translated(FileText)], await hotel.TranslateTextsAsync(hans, "Summer chairs", FileText));

        // The file is tried again while the catalogue is still the same.
        late.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        late.Status = 200;
        JumpToTheNextTryOfAFile(hotel);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(hotel, () => files.RequestsFor("/late.json") == 2, "the file to be read again");

        // Then the page is closed, and the load is the first to see that.
        catalogue.Hold();
        hotel.LoadCatalog(Summer(Staff));
        late.Held.SetResult();
        await WaitUntilAsync(hotel, () => catalogue.HeldReads == 1, "the read of the pages");
        var sent = budget.Month.TextCharacters;

        // Only the caption has a saved translation, so the text of the page would go to Azure.
        Assert.Equal([null, null, Translated(FileText)], await AskNowAsync(hotel, "Kurt", "Summer chairs", "For warm days.", FileText));
        Assert.Equal(sent, budget.Month.TextCharacters);
        AssertNoCatalogueWarning(hotel);

        catalogue.Release();
        await hotel.PassMinutesAsync(1);

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal(["", "", Translated(FileText)], await hotel.TranslateTextsAsync(gina, "Summer chairs", "For warm days.", FileText));
    }

    [Fact]
    public async Task ALoadThatReadsTheCataloguePagesEndsAfterThePluginStopped()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, "");
        var catalogue = CatalogueOf(hotel);
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        catalogue.Hold();
        hotel.LoadCatalog(Summer());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(hotel, () => catalogue.HeldReads == 1, "the read of the pages");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, "Summer chairs");
        var (answers, calls) = (hans.TextAnswers().Count, azure.TranslateCalls.Count);

        await hotel.StopAsync();
        catalogue.Release();

        // A stopped plugin's queue runs nothing any more, so the load must end without it.
        await known.IdleAsync().WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal((answers, calls), (hans.TextAnswers().Count, azure.TranslateCalls.Count));
        Assert.Null(known.Find(HashOf("Summer chairs")));
    }

    [Fact]
    public async Task ANewCatalogueIsReadWithoutAWarningAndDoesNotCountAsMissing()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, "");
        var catalogue = CatalogueOf(hotel);
        var staff = await hotel.StaffAsync();
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);

        catalogue.Hold();
        hotel.LoadCatalog(Beach);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await WaitUntilAsync(hotel, () => catalogue.HeldReads == 1, "the read of the pages");

        Assert.Empty(hotel.Warnings());
        await AssertCatalogueNotMissingAsync(hotel, staff);

        catalogue.Release();
        await hotel.SettleTextsAsync();

        Assert.Empty(hotel.Warnings());
        await AssertCatalogueNotMissingAsync(hotel, staff);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnAnswerForATextThatIsGoneIsSavedAndCountedAndNotSent(bool reloadFails)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, files.Texts("/texts.json", FileText));
        var catalogue = CatalogueOf(hotel);
        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Summer chairs", []), Beach);
        await hotel.PassMinutesAsync(2);
        var hans = await hotel.JoinAsync("Hans", "de");
        var kurt = await hotel.JoinAsync("Kurt", "de");
        azure.HoldOnly = call => call.IsHtml;
        azure.Hold();
        await hotel.AskAsync(hans, "Summer chairs", "Beach chairs", FileText);
        await hotel.AskAsync(kurt, "Summer chairs");
        await hotel.FlushTextsAsync(azure, 1);

        if (reloadFails) {
            catalogue.PagesError = new PluginCallException(CallError.Unavailable, "The catalogue is not available.");
        }

        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Summer chairs", [], Staff), Beach);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await hotel.WaitWithQueueAsync(hotel.Services.GetRequiredService<KnownTexts>().IdleAsync);
        await TakeOverAsync(hotel);
        azure.Release();
        await hotel.SettleTextsAsync();

        Assert.Equal([null, reloadFails ? null : Translated("Beach chairs"), Translated(FileText)], AnswersTo(hans, "Summer chairs", "Beach chairs", FileText));
        Assert.Empty(kurt.TextAnswers());
        Assert.Equal(Translated("Summer chairs"), await hotel.SavedAsync("de", "Summer chairs"));
        Assert.Equal(Translated("Beach chairs"), await hotel.SavedAsync("de", "Beach chairs"));
        await hotel.PassMinutesAsync(1);
        Assert.Equal((Characters(azure.SentTexts()), 1), await hotel.UsageAsync());
        Assert.Single(azure.TextCalls());
    }
}
