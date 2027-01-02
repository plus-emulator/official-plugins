using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>A text that is asked while the hotel texts are still read gets its answer as soon as they are read.</summary>
public sealed class KeptAskTests
{
    private const string InFile = "Text of a slow file";
    private const string Unknown = "Not a text of the hotel";
    private const string Staff = "catalog.staff";

    private static string Translated(string text) => $"[de] {text}";

    private static CatalogPageInfo Summer(string permission = "") => new(3, -1, "Summer chairs", ["For warm days."], permission);

    private static CatalogPageInfo Beach => new(4, -1, "Beach chairs", []);

    private static HotelFile Held(TextServer files, string path, params string[] texts)
    {
        var file = files.Add(path, HotelJson.Flat(texts));
        file.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);

        return file;
    }

    /// <summary>A hotel whose load of these files has not ended.</summary>
    private static Task<FakeHotel> ReadingAsync(FakeAzure azure, string textFiles, params (string Name, string Value)[] settings) =>
        Hotels.StartAsync<PluginWithSteeredReload>(azure, [("mode", "Both"), ("text_files", textFiles), .. settings]);

    private static SteeredCatalog CatalogueOf(FakeHotel hotel) => (SteeredCatalog)hotel.Services.GetRequiredService<ICatalog>();

    /// <summary>Waits until the load waits for the pages of the catalogue, and runs the queue meanwhile.</summary>
    private static async Task HeldReadAsync(FakeHotel hotel, SteeredCatalog catalogue)
    {
        var clock = Stopwatch.StartNew();

        while (catalogue.HeldReads == 0) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "The load did not read the pages.");
            await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            await Task.Delay(1);
        }
    }

    /// <summary>The load ends, and the plugin gets a minute for what it does then.</summary>
    private static async Task ReadAsync(FakeHotel hotel, params HotelFile[] held)
    {
        foreach (var file in held) {
            file.Held!.TrySetResult();
        }

        await hotel.SettleTextsAsync();
        await hotel.PassMinutesAsync(1);
    }

    /// <summary>Every answer that the player got for these texts, in the order of the texts.</summary>
    private static List<string> AnswersTo(FakePlayer player, params string[] texts) =>
        texts.SelectMany(text => player.TextAnswers().Where(answer => answer.Hash == HashOf(text))).Select(answer => answer.Text).ToList();

    [Fact]
    public async Task ATextAskedWhileTheFilesAreReadIsAnsweredWhenTheyAreReadWithoutASecondAsk()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"));
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.AskAsync(hans, InFile, Unknown);
        Assert.Empty(hans.TextAnswers());
        await ReadAsync(hotel, file);

        Assert.Equal([""], AnswersTo(hans, Unknown));
        Assert.Equal([Translated(InFile)], AnswersTo(hans, InFile));
        Assert.Equal([InFile], azure.SentTexts());
    }

    [Fact]
    public async Task ATextAskedRightAfterTheModeGoesFromChatToBothIsAnsweredWhenTheFilesAreRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"), ("mode", "Chat"));
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChangeAsync("mode", "Both");
        await hotel.AskAsync(hans, InFile, Unknown);
        await ReadAsync(hotel, file);

        Assert.Equal([Translated(InFile), ""], AnswersTo(hans, InFile, Unknown));
    }

    [Fact]
    public async Task ACatalogueTextAskedWhileTheCatalogueIsReadIsAnsweredWhenItIsRead()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, "");
        var catalogue = CatalogueOf(hotel);
        var hans = await hotel.JoinAsync("Hans", "de");
        catalogue.Hold();
        hotel.LoadCatalog(Summer());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await HeldReadAsync(hotel, catalogue);

        await hotel.AskAsync(hans, "Summer chairs", Unknown);
        Assert.Empty(hans.TextAnswers());
        catalogue.Release();
        await ReadAsync(hotel);

        Assert.Equal([Translated("Summer chairs"), ""], AnswersTo(hans, "Summer chairs", Unknown));
    }

    [Fact]
    public async Task TheWaitingAskIsAnsweredByTheLoadThatReplacesAStoppedOne()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var first = Held(files, "/first.json", InFile);
        var second = Held(files, "/second.json", "Text of the second file");
        await using var hotel = await ReadingAsync(azure, files.Address("/first.json"));
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, InFile, "Text of the second file");

        await hotel.ChangeAsync("text_files", $"{files.Address("/first.json")} {files.Address("/second.json")}");
        await ReadAsync(hotel, first, second);

        Assert.Equal([Translated(InFile), Translated("Text of the second file")], AnswersTo(hans, InFile, "Text of the second file"));
    }

    [Fact]
    public async Task AWaitingAskCountsOnceInTheLimitOfThePlayer()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"), ("player_texts_per_minute", "3"));
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, InFile, Unknown);

        file.Held!.SetResult();
        await hotel.SettleTextsAsync();
        Assert.Equal([Translated(InFile), ""], AnswersTo(hans, InFile, Unknown));

        // One hash of the three of this minute is left.
        await hotel.AskAsync(hans, "Third", "Fourth");
        await hotel.SettleTextsAsync();
        Assert.Equal([""], AnswersTo(hans, "Third", "Fourth"));
    }

    [Fact]
    public async Task ATextAskedTwiceWhileTheFilesAreReadIsAnsweredOnce()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"));
        await hotel.SaveAsync("de", InFile, "Gespeichert");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.AskAsync(hans, InFile, Unknown, InFile);
        await hotel.AskAsync(hans, Unknown, InFile);
        await ReadAsync(hotel, file);

        Assert.Equal(["Gespeichert"], AnswersTo(hans, InFile));
        Assert.Equal([""], AnswersTo(hans, Unknown));
    }

    private static readonly string[] Hashes = Enumerable.Range(0, 300).Select(number => number.ToString("x16")).ToArray();

    /// <summary>Players who each ask for the same hashes: 33 of them for 300, and the last one for 100. That is 10,000.</summary>
    private static async Task<List<FakePlayer>> FillAsync(FakeHotel hotel)
    {
        var players = new List<FakePlayer>();

        for (var number = 1; number <= 34; number++) {
            players.Add(await hotel.JoinAsync($"Reader{number}", "de"));
            await hotel.AskHashesAsync(players[^1], number < 34 ? Hashes : Hashes[..100]);
        }

        return players;
    }

    [Fact]
    public async Task NoMoreThan10000HashesWaitForAllPlayersTogether()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"), ("player_texts_per_minute", "0"));
        var players = await FillAsync(hotel);

        // A hash that waits for the player already takes no more room.
        await hotel.AskHashesAsync(players[0], Hashes);
        var late = await hotel.JoinAsync("Late", "de");
        await hotel.AskHashesAsync(late, Hashes);
        await ReadAsync(hotel, file);

        Assert.Equal(10_000, players.Sum(player => player.TextAnswers().Count));
        Assert.Empty(late.TextAnswers());
        Assert.Empty(hotel.Failures);

        // The room is free again for the next load.
        var next = Held(files, "/next.json", InFile);
        await hotel.ChangeAsync("text_files", files.Address("/next.json"));
        await hotel.AskHashesAsync(late, Hashes);
        await ReadAsync(hotel, next);

        Assert.Equal(300, late.TextAnswers().Count);
    }

    [Fact]
    public async Task APlayerWhoLogsOutLeavesTheirRoomForOthers()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"), ("player_texts_per_minute", "0"));
        var players = await FillAsync(hotel);

        await hotel.LogoutAsync(players[0]);
        var late = await hotel.JoinAsync("Late", "de");
        await hotel.AskHashesAsync(late, Hashes);
        await ReadAsync(hotel, file);

        Assert.Equal(300, late.TextAnswers().Count);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("logs out")]
    [InlineData("logs out and comes back")]
    [InlineData("picks Italian")]
    [InlineData("picks the hotel language")]
    public async Task TheWaitingAskOfAPlayerWhoChangedIsDropped(string change)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"));
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        await hotel.AskAsync(hans, InFile, Unknown);
        await hotel.AskAsync(greta, InFile, Unknown);

        if (change.StartsWith("logs out")) {
            await hotel.LogoutAsync(hans);

            if (change == "logs out and comes back") {
                await hotel.LoginAsync(hans);
                await hotel.ClientReadyAsync(hans);
            }
        }
        else {
            await hotel.SendFromClientAsync(hans, new PickMessage(change == "picks Italian" ? "it" : "en", true));
        }

        await ReadAsync(hotel, file);

        Assert.Equal([Translated(InFile), ""], AnswersTo(greta, InFile, Unknown));
        Assert.Empty(hans.TextAnswers());
        Assert.All(azure.TextCalls(), call => Assert.Equal(["de"], call.To));
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("mode", "Chat", "Both")]
    [InlineData("mode", "Off", "Both")]
    [InlineData("azure_key", "", FakeAzure.Key)]
    public async Task HotelTextsThatAreTurnedOffDropTheWaitingAsksAtOnce(string setting, string off, string on)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"));
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        await hotel.AskAsync(hans, InFile, Unknown);

        // Turned on again before the load ended, so only the drop at the turn-off keeps the old ask from its answer.
        await hotel.ChangeAsync(setting, off);
        await hotel.ChangeAsync(setting, on);
        await hotel.AskAsync(greta, InFile, Unknown);
        await ReadAsync(hotel, file);

        Assert.Equal([Translated(InFile), ""], AnswersTo(greta, InFile, Unknown));
        Assert.Empty(hans.TextAnswers());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhenTheReadingEndsWithoutAPartAWaitingHashThatIsNotFoundGetsNoAnswerAndWaitsNoLonger(bool isCatalogue)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        var other = files.Texts("/good.json", "Text of a good file");
        await using var hotel = await ReadingAsync(azure, $"{files.Address("/slow.json")} {other}");
        var catalogue = CatalogueOf(hotel);
        hotel.LoadCatalog(Summer());
        var missing = isCatalogue ? "Summer chairs" : InFile;

        if (isCatalogue) {
            catalogue.PagesError = new PluginCallException(CallError.Unavailable, "The catalogue is not available.");
        }
        else {
            file.Status = 500;
        }

        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, "Text of a good file", missing, Unknown);
        await ReadAsync(hotel, file);

        Assert.Equal([Translated("Text of a good file")], AnswersTo(hans, "Text of a good file", missing, Unknown));

        // The part is read later. The ask does not wait for that.
        catalogue.PagesError = null;
        file.Status = 200;
        await hotel.PassMinutesAsync(12);

        Assert.Single(hans.TextAnswers());
        Assert.Equal([Translated(missing)], await hotel.TranslateTextsAsync(hans, missing));
    }

    [Fact]
    public async Task AWaitingCatalogueTextThatIsClosedWhenTheReadingEndsDoesNotGoOut()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, "");
        var catalogue = CatalogueOf(hotel);
        await hotel.SaveAsync("de", "Summer chairs", "Sommerstühle");
        var hans = await hotel.JoinAsync("Hans", "de");
        catalogue.Hold();
        hotel.LoadCatalog(Summer(), Beach);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await HeldReadAsync(hotel, catalogue);
        await hotel.AskAsync(hans, "Summer chairs", "For warm days.", "Beach chairs");

        // The page is closed before the read of the pages that still show it ends.
        hotel.LoadCatalog(Summer(Staff), Beach);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        catalogue.Release();
        await ReadAsync(hotel);

        Assert.Equal([Translated("Beach chairs")], AnswersTo(hans, "Beach chairs"));
        Assert.All(AnswersTo(hans, "Summer chairs", "For warm days."), answer => Assert.Equal("", answer));
        Assert.Equal(["Beach chairs"], azure.SentTexts());
    }

    /// <summary>Runs the queue and the job that sends the waiting texts until something is true, without waiting for the load.</summary>
    private static async Task UntilAsync(FakeHotel hotel, Func<bool> done, string what)
    {
        var clock = Stopwatch.StartNew();

        while (!done()) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), $"Waited too long for {what}.");
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
            await Task.Delay(1);
        }
    }

    /// <summary>
    /// Each player can cause 10 characters a day, and each text has 5. So who paid for "Table" shows in what each of them can still
    /// get translated.
    /// </summary>
    [Theory]
    [InlineData("Alice:Chair Bob:Table Alice:Table", false)]
    [InlineData("Alice:Chair Bob:Table Alice:Table", true)]
    [InlineData("Bob:Table Alice:Chair Alice:Table Bob:Table", false)]
    [InlineData("Bob:Table Alice:Chair Alice:Table Bob:Table", true)]
    public async Task TheFirstPlayerWhoAskedForATextPaysForItAlsoWhenTheAsksWaited(string asks, bool isRead)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", "Chair", "Table", "Shelf", "Bench", "Spoon");

        if (isRead) {
            file.Held!.SetResult();
        }

        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"), ("player_text_characters_per_day", "10"));

        if (isRead) {
            await hotel.SettleTextsAsync();
        }

        var players = new Dictionary<string, FakePlayer> { ["Alice"] = await hotel.JoinAsync("Alice", "de"), ["Bob"] = await hotel.JoinAsync("Bob", "de") };

        foreach (var ask in asks.Split(' ').Select(ask => ask.Split(':'))) {
            await hotel.AskAsync(players[ask[0]], ask[1]);
        }

        await ReadAsync(hotel, file);
        var (alice, bob) = (players["Alice"], players["Bob"]);

        Assert.Equal([Translated("Chair"), Translated("Table")], AnswersTo(alice, "Chair", "Table"));
        Assert.Equal([Translated("Table")], AnswersTo(bob, "Table"));
        Assert.Equal([Translated("Shelf")], await hotel.TranslateTextsAsync(alice, "Shelf"));
        Assert.Equal([Translated("Bench")], await hotel.TranslateTextsAsync(bob, "Bench"));
        Assert.Equal([null], await hotel.TranslateTextsAsync(bob, "Spoon"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AHashThatIsAskedAgainAndHandledBeforeTheReadingEndsGetsOneAnswer(bool isSaved)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var first = Held(files, "/first.json", "Blue chair");
        var second = Held(files, "/second.json", "Text of the second file");
        await using var hotel = await ReadingAsync(azure, $"{files.Address("/first.json")} {files.Address("/second.json")}");

        if (isSaved) {
            await hotel.SaveAsync("de", "Blue chair", Translated("Blue chair"));
        }

        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, "Blue chair");
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        first.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf("Blue chair")) != null, "the first file");

        // The client asks again while the second file is still read.
        await hotel.AskAsync(hans, "Blue chair");
        await UntilAsync(hotel, () => hans.TextAnswers().Count > 0, "the answer");
        await ReadAsync(hotel, second);

        Assert.Equal([Translated("Blue chair")], AnswersTo(hans, "Blue chair"));
        Assert.Single(hans.TextAnswers());
        Assert.Equal(isSaved ? 0 : 1, azure.TextCalls().Count);
    }

    [Fact]
    public async Task AHashThatIsAskedAgainOverTheLimitStillWaits()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var first = Held(files, "/first.json", "Blue chair");
        var second = Held(files, "/second.json", "Text of the second file");
        await using var hotel = await ReadingAsync(azure, $"{files.Address("/first.json")} {files.Address("/second.json")}", ("player_texts_per_minute", "1"));
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, "Blue chair");
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        first.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf("Blue chair")) != null, "the first file");

        // The one hash of this minute is used, so the plugin does not handle this ask.
        await hotel.AskAsync(hans, "Blue chair");
        await ReadAsync(hotel, second);

        Assert.Equal([Translated("Blue chair")], AnswersTo(hans, "Blue chair"));
    }

    [Theory]
    [InlineData("it")]
    [InlineData("en")]
    public async Task APlayerWhoPicksAnotherLanguageCausesNoCallForTheHashesThatWaited(string language)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = Held(files, "/slow.json", InFile);
        await using var hotel = await ReadingAsync(azure, files.Address("/slow.json"));
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.AskAsync(hans, InFile);

        await hotel.SendFromClientAsync(hans, new PickMessage(language, true));
        await ReadAsync(hotel, file);

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.TextAnswers());
        var month = hotel.Services.GetRequiredService<Budget>().Month;
        Assert.Equal((0, 0), (month.TextCharacters, month.Calls));
    }

    [Fact]
    public async Task ATextThatIsAskedWhileAClosedCatalogueWaitsForItsNextReadIsAnsweredThen()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSteeredReload>(azure, "");
        var catalogue = CatalogueOf(hotel);
        hotel.LoadCatalog(Summer());
        await hotel.PassMinutesAsync(2);
        await hotel.SaveAsync("de", "Summer chairs", "Sommerstühle");
        var hans = await hotel.JoinAsync("Hans", "de");

        // The check sees the new catalogue before the pages of it arrive, which were asked for earlier. So the catalogue stays
        // closed after this read, until the next one.
        catalogue.ReadsAtRelease = true;
        catalogue.Hold();
        hotel.LoadCatalog(Summer());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await HeldReadAsync(hotel, catalogue);
        hotel.LoadCatalog(Summer());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        catalogue.Release();
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        await hotel.WaitWithQueueAsync(known.IdleAsync);
        Assert.False(known.IsLoading);
        Assert.False(known.IsCatalogueInUse);

        await hotel.AskAsync(hans, "Summer chairs", Unknown);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        Assert.Empty(hans.TextAnswers());
        await hotel.PassMinutesAsync(1);

        Assert.Equal(["Sommerstühle", ""], AnswersTo(hans, "Summer chairs", Unknown));
    }

    /// <summary>
    /// The first file has the texts that are asked for. The second one stays held, so the reading goes on while these texts are known.
    /// Each player can cause 5 characters a day, and each text has 5. So who paid for a text shows in what each of them can still get.
    /// </summary>
    private sealed record HalfRead(FakeAzure Azure, TextServer Files, HotelFile First, HotelFile Second, FakeHotel Hotel) : IAsyncDisposable
    {
        private readonly Dictionary<string, FakePlayer> _players = [];
        private readonly Queue<string> _others = new(["Bench", "Spoon", "Stool", "Couch"]);

        public static Task<HalfRead> StartAsync(params string[] inFirst) => StartAsync<PluginWithSteeredReload>(inFirst);

        public static async Task<HalfRead> StartAsync<TPlugin>(params string[] inFirst) where TPlugin : TranslatorPlugin, new()
        {
            var azure = new FakeAzure();
            var files = new TextServer();
            var first = Held(files, "/first.json", inFirst);
            var second = Held(files, "/second.json", "Shelf", "Bench", "Spoon", "Stool", "Couch");
            var hotel = await Hotels.StartAsync<TPlugin>(
                azure, ("mode", "Both"), ("text_files", $"{files.Address("/first.json")} {files.Address("/second.json")}"), ("player_text_characters_per_day", "5"));

            return new HalfRead(azure, files, first, second, hotel);
        }

        public async Task<FakePlayer> PlayerAsync(string name) =>
            _players.TryGetValue(name, out var player) ? player : _players[name] = await Hotel.JoinAsync(name, "de");

        public async Task AskAsync(string name, params string[] texts) => await Hotel.AskAsync(await PlayerAsync(name), texts);

        public async Task ReadFirstAsync(params string[] texts)
        {
            var known = Hotel.Services.GetRequiredService<KnownTexts>();
            First.Held!.SetResult();
            await UntilAsync(Hotel, () => texts.All(text => known.Find(HashOf(text)) != null), "the first file");
        }

        /// <summary>Waits for the first answer of the player, and lets the job run a few times more for answers that come with it.</summary>
        public async Task AnswerAsync(FakePlayer player)
        {
            await UntilAsync(Hotel, () => player.TextAnswers().Count > 0, "the answer");

            for (var step = 0; step < 4; step++) {
                await Task.Delay(20);
                await Hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
            }
        }

        /// <summary>The player still has characters for a text of the second file, which is read by now.</summary>
        public async Task AssertCanPayAsync(FakePlayer player)
        {
            var other = _others.Dequeue();
            Assert.Equal([Translated(other)], await Hotel.TranslateTextsAsync(player, other));
        }

        public async Task AssertHasPaidAsync(FakePlayer player) => Assert.Equal([null], await Hotel.TranslateTextsAsync(player, "Shelf"));

        public async ValueTask DisposeAsync()
        {
            await Hotel.DisposeAsync();
            await Files.DisposeAsync();
            await Azure.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("Bob Greta", "Greta")]
    [InlineData("Bob Greta", "Bob")]
    [InlineData("Bob Greta", "Dora")]
    [InlineData("Anna Bob Carl", "Carl")]
    [InlineData("Anna Bob Carl", "Bob")]
    [InlineData("Anna Bob Carl", "Carl Bob Anna")]
    public async Task ARetryOfAKnownTextLetsThePlayerWhoAskedFirstPayForIt(string waiting, string again)
    {
        await using var half = await HalfRead.StartAsync("Table");
        var waited = waiting.Split(' ');

        foreach (var name in waited) {
            await half.AskAsync(name, "Table");
        }

        await half.ReadFirstAsync("Table");
        await half.Hotel.AdvanceAsync(TimeSpan.FromSeconds(5));

        foreach (var name in again.Split(' ')) {
            await half.AskAsync(name, "Table");
        }

        var players = new List<FakePlayer>();

        foreach (var name in waited.Union(again.Split(' '))) {
            players.Add(await half.PlayerAsync(name));
        }

        // The others do not wait for the end of the reading.
        await half.AnswerAsync(await half.PlayerAsync(again.Split(' ')[0]));
        Assert.All(players, player => Assert.Single(player.TextAnswers()));
        await ReadAsync(half.Hotel, half.Second);

        Assert.All(players, player => Assert.Equal([Translated("Table")], player.TextAnswers().Select(answer => answer.Text)));
        Assert.Equal(["Table"], half.Azure.SentTexts());
        await half.AssertHasPaidAsync(players[0]);

        foreach (var player in players.Skip(1)) {
            await half.AssertCanPayAsync(player);
        }
    }

    [Fact]
    public async Task AnAskForSeveralTextsHandlesTheAsksThatWaitedForEachOfThemFirst()
    {
        await using var half = await HalfRead.StartAsync("Table", "Chair");
        await half.AskAsync("Bob", "Table");
        await half.AskAsync("Greta", "Chair");
        await half.ReadFirstAsync("Table", "Chair");

        await half.AskAsync("Carl", "Chair", "Table");
        var (bob, greta, carl) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"), await half.PlayerAsync("Carl"));
        await half.AnswerAsync(carl);
        Assert.Equal((1, 1, 2), (bob.TextAnswers().Count, greta.TextAnswers().Count, carl.TextAnswers().Count));
        await ReadAsync(half.Hotel, half.Second);

        Assert.Equal([Translated("Table")], bob.TextAnswers().Select(answer => answer.Text));
        Assert.Equal([Translated("Chair")], greta.TextAnswers().Select(answer => answer.Text));
        Assert.Equal([Translated("Chair"), Translated("Table")], AnswersTo(carl, "Chair", "Table"));
        Assert.Equal(2, carl.TextAnswers().Count);
        await half.AssertHasPaidAsync(bob);
        await half.AssertHasPaidAsync(greta);
        await half.AssertCanPayAsync(carl);
    }

    [Theory]
    [InlineData("logs out")]
    [InlineData("logs out and comes back")]
    [InlineData("picks Italian")]
    [InlineData("picks the hotel language")]
    public async Task ARetryLetsTheNextPlayerPayWhenTheFirstOneWhoAskedNoLongerWaits(string change)
    {
        await using var half = await HalfRead.StartAsync("Table");
        await half.AskAsync("Anna", "Table");
        await half.AskAsync("Bob", "Table");
        await half.AskAsync("Carl", "Table");
        var (anna, bob, carl) = (await half.PlayerAsync("Anna"), await half.PlayerAsync("Bob"), await half.PlayerAsync("Carl"));
        await half.ReadFirstAsync("Table");

        if (change.StartsWith("logs out")) {
            await half.Hotel.LogoutAsync(anna);

            if (change == "logs out and comes back") {
                await half.Hotel.LoginAsync(anna);
                await half.Hotel.ClientReadyAsync(anna);
            }
        }
        else {
            await half.Hotel.SendFromClientAsync(anna, new PickMessage(change == "picks Italian" ? "it" : "en", true));
        }

        await half.AskAsync("Carl", "Table");
        await half.AnswerAsync(carl);
        Assert.Single(bob.TextAnswers());
        await ReadAsync(half.Hotel, half.Second);

        Assert.Empty(anna.TextAnswers());
        Assert.All([bob, carl], player => Assert.Equal([Translated("Table")], player.TextAnswers().Select(answer => answer.Text)));
        Assert.All(half.Azure.TextCalls(), call => Assert.Equal(["de"], call.To));
        Assert.Equal(["Table"], half.Azure.SentTexts());
        await half.AssertHasPaidAsync(bob);
        await half.AssertCanPayAsync(carl);
    }

    [Theory]
    [InlineData("Bob")]
    [InlineData("Greta")]
    [InlineData("Dora")]
    public async Task ARetryOfASavedTextAnswersEveryoneWhoWaitedForItAndNobodyPays(string again)
    {
        await using var half = await HalfRead.StartAsync("Table");
        await half.Hotel.SaveAsync("de", "Table", "Tisch");
        await half.AskAsync("Bob", "Table");
        await half.AskAsync("Greta", "Table");
        await half.ReadFirstAsync("Table");

        await half.AskAsync(again, "Table");
        var (bob, greta, asker) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"), await half.PlayerAsync(again));
        var players = new[] { bob, greta, asker }.Distinct().ToList();

        Assert.All(players, player => Assert.Equal(["Tisch"], player.TextAnswers().Select(answer => answer.Text)));
        await ReadAsync(half.Hotel, half.Second);
        Assert.All(players, player => Assert.Single(player.TextAnswers()));
        Assert.Empty(half.Azure.TranslateCalls);

        foreach (var player in players) {
            await half.AssertCanPayAsync(player);
        }
    }

    /// <summary>Runs the job until both players have an answer, or for 5 seconds.</summary>
    private static async Task WaitForAnswersAsync(FakeHotel hotel, FakePlayer first, FakePlayer second)
    {
        var clock = Stopwatch.StartNew();

        while ((first.TextAnswers().Count == 0 || second.TextAnswers().Count == 0) && clock.Elapsed < TimeSpan.FromSeconds(5)) {
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
            await Task.Delay(5);
        }
    }

    // Bob asks for "Chair" and then "Table", so he pays for "Chair". Greta asks for "Table" after him, so she pays for it.
    // Carl asks for a text of the second file, which stays held.
    [Theory]
    [InlineData("")]
    [InlineData("Greta:Table")]
    [InlineData("Bob:Table")]
    [InlineData("Bob:Lamps")]
    [InlineData("Greta:Lamps")]
    [InlineData("Dora:Lamps")]
    public async Task TheKeptAsksOfKnownTextsAreHandledInTheirOrderBeforeAnyNewAsk(string again)
    {
        await using var half = await HalfRead.StartAsync("Chair", "Table", "Lamps");
        await half.AskAsync("Bob", "Chair");
        await half.AskAsync("Bob", "Table");
        await half.AskAsync("Greta", "Table");
        await half.AskAsync("Carl", "Stool");
        var (bob, greta, carl) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"), await half.PlayerAsync("Carl"));
        await half.ReadFirstAsync("Chair", "Table", "Lamps");

        if (again != "") {
            await half.AskAsync(again.Split(':')[0], again.Split(':')[1]);
            await WaitForAnswersAsync(half.Hotel, bob, greta);

            // They do not wait for the end of the reading. The text that is not known yet still waits.
            Assert.Equal([Translated("Chair")], AnswersTo(bob, "Chair"));
            Assert.Equal([Translated("Table")], AnswersTo(greta, "Table"));
            Assert.Empty(carl.TextAnswers());
        }

        await ReadAsync(half.Hotel, half.Second);

        Assert.Equal([Translated("Chair")], AnswersTo(bob, "Chair"));
        Assert.Equal([Translated("Table")], AnswersTo(greta, "Table"));
        Assert.Equal([Translated("Stool")], AnswersTo(carl, "Stool"));
        Assert.InRange(AnswersTo(bob, "Table").Count, 0, 1);
        await half.AssertHasPaidAsync(bob);
        await half.AssertHasPaidAsync(greta);
    }

    [Theory]
    [InlineData("logs out")]
    [InlineData("logs out and comes back")]
    [InlineData("picks Italian")]
    [InlineData("picks the hotel language")]
    public async Task ANewAskHandlesTheKeptAsksOfTheOthersButNotOfAPlayerWhoChanged(string change)
    {
        await using var half = await HalfRead.StartAsync("Chair", "Table", "Lamps");
        await half.AskAsync("Bob", "Chair");
        await half.AskAsync("Greta", "Table");
        var (bob, greta, carl) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"), await half.PlayerAsync("Carl"));
        await half.ReadFirstAsync("Chair", "Table", "Lamps");

        if (change.StartsWith("logs out")) {
            await half.Hotel.LogoutAsync(bob);

            if (change == "logs out and comes back") {
                await half.Hotel.LoginAsync(bob);
                await half.Hotel.ClientReadyAsync(bob);
            }
        }
        else {
            await half.Hotel.SendFromClientAsync(bob, new PickMessage(change == "picks Italian" ? "it" : "en", true));
        }

        await half.AskAsync("Carl", "Lamps");
        await WaitForAnswersAsync(half.Hotel, greta, carl);

        Assert.Equal([Translated("Table")], AnswersTo(greta, "Table"));
        await ReadAsync(half.Hotel, half.Second);
        Assert.Empty(bob.TextAnswers());
        Assert.Equal([Translated("Table")], greta.TextAnswers().Select(answer => answer.Text));
        Assert.Equal([Translated("Lamps")], carl.TextAnswers().Select(answer => answer.Text));
        Assert.Equal(["Lamps", "Table"], half.Azure.SentTexts().Order());
        Assert.All(half.Azure.TextCalls(), call => Assert.Equal(["de"], call.To));
        await half.AssertHasPaidAsync(greta);
    }

    private static StorageFaults FaultsOf(FakeHotel hotel) => ((RefusingStorage)hotel.Services.GetRequiredService<IStorage>()).Faults;

    /// <summary>Runs the job a few times, and gives work beside the queue the time to hand its result over.</summary>
    private static async Task PassAsync(FakeHotel hotel)
    {
        for (var step = 0; step < 4; step++) {
            await Task.Delay(20);
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        }
    }

    /// <summary>Runs the job until this is true, or for 5 seconds. The assertions after it say what is missing.</summary>
    private static async Task PassUntilAsync(FakeHotel hotel, Func<bool> done)
    {
        var clock = Stopwatch.StartNew();

        while (!done() && clock.Elapsed < TimeSpan.FromSeconds(5)) {
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
            await Task.Delay(5);
        }
    }

    // Bob asked first. Greta asks while the read for Bob's ask fails, so her ask is not handled and her client asks again.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task ARefusedReadOfAKeptAskDoesNotLetALaterPlayerPayForIt(int refused)
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair");
        await half.AskAsync("Bob", "Chair");
        var (bob, greta) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"));
        await half.ReadFirstAsync("Chair");
        var faults = FaultsOf(half.Hotel);
        faults.TextReadsToRefuse = refused;

        for (var ask = 0; ask < 10 && faults.TextReadsToRefuse > 0; ask++) {
            await half.AskAsync("Greta", "Chair");
        }

        await PassAsync(half.Hotel);
        Assert.Empty(bob.TextAnswers());
        Assert.Empty(greta.TextAnswers());
        Assert.Empty(half.Azure.TranslateCalls);

        await half.AskAsync("Greta", "Chair");
        await PassUntilAsync(half.Hotel, () => bob.TextAnswers().Count > 0 && greta.TextAnswers().Count > 0);

        // Both answers come while the second file is still read.
        Assert.Single(bob.TextAnswers());
        Assert.Single(greta.TextAnswers());
        await ReadAsync(half.Hotel, half.Second);

        Assert.All([bob, greta], player => Assert.Equal([Translated("Chair")], player.TextAnswers().Select(answer => answer.Text)));
        Assert.Equal(["Chair"], half.Azure.SentTexts());
        await half.AssertHasPaidAsync(bob);
        await half.AssertCanPayAsync(greta);
    }

    [Fact]
    public async Task AReadThatFailsAfterTheReadingEndedKeepsTheAsksUntilAReadWorks()
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair");
        await half.AskAsync("Bob", "Chair");
        await half.AskAsync("Greta", "Chair");
        await half.AskAsync("Carl", "Stool");
        var (bob, greta, carl) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"), await half.PlayerAsync("Carl"));
        var dora = await half.PlayerAsync("Dora");
        var faults = FaultsOf(half.Hotel);
        faults.RefusedReads.Add(typeof(TextRow));
        var known = half.Hotel.Services.GetRequiredService<KnownTexts>();
        half.First.Held!.SetResult();
        half.Second.Held!.SetResult();
        await UntilAsync(half.Hotel, () => !known.IsReading, "the files");
        await PassAsync(half.Hotel);

        // An ask that comes while the read fails is not handled.
        await half.AskAsync("Dora", "Couch");
        await PassAsync(half.Hotel);
        Assert.All([bob, greta, carl, dora], player => Assert.Empty(player.TextAnswers()));
        Assert.Empty(half.Azure.TranslateCalls);

        faults.RefusedReads.Clear();
        await PassUntilAsync(half.Hotel, () => new[] { bob, greta, carl }.All(player => player.TextAnswers().Count > 0));
        await PassAsync(half.Hotel);

        Assert.All([bob, greta], player => Assert.Equal([Translated("Chair")], player.TextAnswers().Select(answer => answer.Text)));
        Assert.Equal([Translated("Stool")], carl.TextAnswers().Select(answer => answer.Text));
        Assert.Empty(dora.TextAnswers());
        Assert.Equal([Translated("Couch")], await half.Hotel.TranslateTextsAsync(dora, "Couch"));
        await half.AssertHasPaidAsync(bob);
        await half.AssertCanPayAsync(greta);
    }

    // Two players ask for 400 known texts. 300 asks are at most 8 reads of 40 rows.
    [Fact]
    public async Task WhileStorageRefusesEachStepTriesOnlyOneGroupOfKeptAsks()
    {
        const int ReadsOfOneGroup = 8;
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var texts = Numbered(400, 12);
        var first = Held(files, "/first.json", texts);
        var second = Held(files, "/second.json", "Text of the second file");
        await using var hotel = await Hotels.StartAsync<PluginWithRefusingStorage>(
            azure, ("mode", "Both"), ("text_files", $"{files.Address("/first.json")} {files.Address("/second.json")}"), ("player_texts_per_minute", "0"));
        var ann = await hotel.JoinAsync("Ann", "de");
        var ben = await hotel.JoinAsync("Ben", "de");
        var carl = await hotel.JoinAsync("Carl", "de");
        await hotel.AskAsync(ann, texts[..200]);
        await hotel.AskAsync(ben, texts[200..]);
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        first.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf(texts[^1])) != null, "the first file");
        var faults = FaultsOf(hotel);
        faults.RefusedReads.Add(typeof(TextRow));

        var before = faults.ReadsOf<TextRow>();
        await hotel.AskAsync(carl, Unknown);
        Assert.InRange(faults.ReadsOf<TextRow>() - before, 1, ReadsOfOneGroup);

        second.Held!.SetResult();
        await UntilAsync(hotel, () => !known.IsReading, "the second file");

        for (var step = 0; step < 3; step++) {
            before = faults.ReadsOf<TextRow>();
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
            Assert.InRange(faults.ReadsOf<TextRow>() - before, 1, ReadsOfOneGroup);
        }

        Assert.Empty(ann.TextAnswers());
        Assert.Empty(ben.TextAnswers());

        faults.RefusedReads.Clear();
        await PassUntilAsync(hotel, () => ann.TextAnswers().Count + ben.TextAnswers().Count >= 400);
        await PassAsync(hotel);

        Assert.Equal((200, 200), (ann.TextAnswers().Count, ben.TextAnswers().Count));
    }

    [Fact]
    public async Task AnAskWithoutHashesReadsNothingAndHandlesNoKeptAsk()
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair");
        await half.AskAsync("Bob", "Chair");
        var (bob, carl) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Carl"));
        await half.ReadFirstAsync("Chair");
        var reads = FaultsOf(half.Hotel).ReadsOf<TextRow>();

        await half.Hotel.AskHashesAsync(carl);
        await PassAsync(half.Hotel);

        Assert.Equal(reads, FaultsOf(half.Hotel).ReadsOf<TextRow>());
        Assert.Empty(bob.TextAnswers());
        Assert.Empty(half.Azure.TranslateCalls);
        await ReadAsync(half.Hotel, half.Second);
        Assert.Equal([Translated("Chair")], AnswersTo(bob, "Chair"));
    }

    [Fact]
    public async Task AnAskOverTheLimitOfThePlayerReadsNothingAndHandlesNoKeptAsk()
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair", "Lamps");
        await half.Hotel.ChangeAsync("player_texts_per_minute", "1");
        await half.AskAsync("Bob", "Chair");
        var (bob, carl) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Carl"));

        // The one hash of Carl's minute.
        await half.Hotel.AskAsync(carl, Unknown);
        await half.ReadFirstAsync("Chair", "Lamps");
        var reads = FaultsOf(half.Hotel).ReadsOf<TextRow>();

        await half.Hotel.AskAsync(carl, "Lamps");
        await PassAsync(half.Hotel);

        Assert.Equal(reads, FaultsOf(half.Hotel).ReadsOf<TextRow>());
        Assert.Empty(bob.TextAnswers());
        Assert.Empty(carl.TextAnswers());
        Assert.Empty(half.Azure.TranslateCalls);
    }

    [Fact]
    public async Task TheKeptAsksAreLookedAtAgainAfterEachFileThatIsRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var chair = Held(files, "/chair.json", "Chair");
        var stool = Held(files, "/stool.json", "Stool");
        var last = Held(files, "/last.json", "Text of the last file");
        await using var hotel = await ReadingAsync(azure, $"{files.Address("/chair.json")} {files.Address("/stool.json")} {files.Address("/last.json")}");
        var bob = await hotel.JoinAsync("Bob", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var carl = await hotel.JoinAsync("Carl", "de");
        await hotel.AskAsync(bob, "Chair");
        await hotel.AskAsync(greta, "Stool");
        var known = hotel.Services.GetRequiredService<KnownTexts>();

        chair.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf("Chair")) != null, "the first file");
        await hotel.AskAsync(carl, Unknown);
        await PassUntilAsync(hotel, () => bob.TextAnswers().Count > 0);
        Assert.Equal([Translated("Chair")], AnswersTo(bob, "Chair"));
        Assert.Empty(greta.TextAnswers());

        stool.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf("Stool")) != null, "the second file");
        await hotel.AskAsync(carl, Unknown);
        await PassUntilAsync(hotel, () => greta.TextAnswers().Count > 0);
        Assert.Equal([Translated("Stool")], AnswersTo(greta, "Stool"));
        last.Held!.SetResult();
    }

    // Bob asks for "Chair" while the files are read. His language changes for a while when "Chair" is known already.
    [Theory]
    [InlineData("it", true, false)]
    [InlineData("en", true, false)]
    [InlineData("it", true, true)]
    [InlineData("it", false, false)]
    public async Task APlayerWhoPicksTheirLanguageAgainStillPaysForTheKeptAsk(string other, bool isAskedBetween, bool isRefused)
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair");
        await half.AskAsync("Bob", "Chair");
        var (bob, greta) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"));
        await half.ReadFirstAsync("Chair");
        await half.Hotel.SendFromClientAsync(bob, new PickMessage(other, true));

        if (isAskedBetween) {
            await half.AskAsync("Greta", Unknown);
        }

        await half.Hotel.SendFromClientAsync(bob, new PickMessage("de", true));

        if (isRefused) {
            var faults = FaultsOf(half.Hotel);
            faults.TextReadsToRefuse = 1;
            await half.AskAsync("Greta", "Chair");
            Assert.Equal(0, faults.TextReadsToRefuse);
        }

        await half.AskAsync("Greta", "Chair");
        await PassUntilAsync(half.Hotel, () => bob.TextAnswers().Count > 0 && greta.TextAnswers().Count > 0);

        // Both answers come while the second file is still read, and Bob did not ask again.
        Assert.Equal([Translated("Chair")], AnswersTo(bob, "Chair"));
        Assert.Equal([Translated("Chair")], AnswersTo(greta, "Chair"));
        await ReadAsync(half.Hotel, half.Second);

        Assert.Single(bob.TextAnswers());
        Assert.Equal([Translated("Chair")], AnswersTo(greta, "Chair"));
        string[] between = isAskedBetween ? [""] : [];
        Assert.Equal(between, AnswersTo(greta, Unknown));
        Assert.Equal(["Chair"], half.Azure.SentTexts());
        await half.AssertHasPaidAsync(bob);
        await half.AssertCanPayAsync(greta);
    }

    [Theory]
    [InlineData("it")]
    [InlineData("en")]
    public async Task AKnownAskOfAPlayerWhoHasAnotherLanguageWhenTheReadingEndsIsDropped(string other)
    {
        await using var half = await HalfRead.StartAsync("Chair");
        await half.AskAsync("Bob", "Chair");
        var (bob, greta) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"));
        await half.ReadFirstAsync("Chair");
        await half.Hotel.SendFromClientAsync(bob, new PickMessage(other, true));
        await half.AskAsync("Greta", Unknown);
        await ReadAsync(half.Hotel, half.Second);

        await half.Hotel.SendFromClientAsync(bob, new PickMessage("de", true));
        await PassAsync(half.Hotel);
        await half.AskAsync("Greta", "Chair");
        await PassUntilAsync(half.Hotel, () => AnswersTo(greta, "Chair").Count > 0);
        await PassAsync(half.Hotel);

        Assert.Empty(bob.TextAnswers());
        Assert.Equal([Translated("Chair")], AnswersTo(greta, "Chair"));
        await half.AssertHasPaidAsync(greta);
        await half.AssertCanPayAsync(bob);
    }

    // The plugin saw already that "Chair" is known, and Bob's ask for it still waits when he logs out.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ALogoutDropsAKeptAskThatIsKnownAlready(bool isRefused)
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair");
        await half.AskAsync("Bob", "Chair");
        var (bob, greta) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"));
        await half.ReadFirstAsync("Chair");
        var faults = FaultsOf(half.Hotel);

        if (isRefused) {
            faults.RefusedReads.Add(typeof(TextRow));
            await half.AskAsync("Greta", "Chair");
        }
        else {
            await half.Hotel.SendFromClientAsync(bob, new PickMessage("it", true));
            await half.AskAsync("Greta", Unknown);
        }

        await half.Hotel.LogoutAsync(bob);
        await half.Hotel.LoginAsync(bob);
        await half.Hotel.ClientReadyAsync(bob);
        await half.Hotel.SendFromClientAsync(bob, new PickMessage("de", true));
        faults.RefusedReads.Clear();
        await half.AskAsync("Greta", "Chair");
        await PassUntilAsync(half.Hotel, () => AnswersTo(greta, "Chair").Count > 0);
        await ReadAsync(half.Hotel, half.Second);

        Assert.Empty(bob.TextAnswers());
        Assert.Equal([Translated("Chair")], AnswersTo(greta, "Chair"));
        await half.AssertHasPaidAsync(greta);
        await half.AssertCanPayAsync(bob);
    }

    // Ann's 300 asks are the first group and Ben's 100 the second one. Only the read for the second group fails.
    [Fact]
    public async Task AfterARefusedSecondGroupTheFirstGroupIsNotAnsweredAgain()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var texts = Numbered(400, 12);
        var first = Held(files, "/first.json", texts);
        var second = Held(files, "/second.json", "Text of the second file");
        await using var hotel = await Hotels.StartAsync<PluginWithRefusingStorage>(
            azure, ("mode", "Both"), ("text_files", $"{files.Address("/first.json")} {files.Address("/second.json")}"), ("player_texts_per_minute", "0"));
        var ann = await hotel.JoinAsync("Ann", "de");
        var ben = await hotel.JoinAsync("Ben", "de");
        var carl = await hotel.JoinAsync("Carl", "de");
        await hotel.AskAsync(ann, texts[..300]);
        await hotel.AskAsync(ben, texts[300..]);
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        first.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf(texts[^1])) != null, "the first file");
        var faults = FaultsOf(hotel);
        faults.RefusedTexts.Add(HashOf(texts[^1]));

        await hotel.AskAsync(carl, Unknown);
        await PassUntilAsync(hotel, () => ann.TextAnswers().Count >= 300);
        Assert.Equal(300, ann.TextAnswers().Count);
        Assert.Empty(ben.TextAnswers());

        faults.RefusedTexts.Clear();
        await hotel.AskAsync(carl, Unknown);
        await PassUntilAsync(hotel, () => ben.TextAnswers().Count >= 100);
        await PassAsync(hotel);
        Assert.Equal((300, 100), (ann.TextAnswers().Count, ben.TextAnswers().Count));
        await ReadAsync(hotel, second);

        Assert.Equal((300, 100), (ann.TextAnswers().Count, ben.TextAnswers().Count));
        Assert.Equal(300, ann.TextAnswers().Select(answer => answer.Hash).Distinct().Count());
        Assert.Equal(100, ben.TextAnswers().Select(answer => answer.Hash).Distinct().Count());
        Assert.Equal(texts.Order(), azure.SentTexts().Order());
    }

    [Fact]
    public async Task AfterARefusedReadTheKeptAsksAreComparedAgainWithTheNextFile()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var chair = Held(files, "/chair.json", "Chair");
        var stool = Held(files, "/stool.json", "Stool");
        var last = Held(files, "/last.json", "Text of the last file");
        await using var hotel = await Hotels.StartAsync<PluginWithRefusingStorage>(
            azure, ("mode", "Both"), ("text_files", $"{files.Address("/chair.json")} {files.Address("/stool.json")} {files.Address("/last.json")}"));
        var bob = await hotel.JoinAsync("Bob", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var carl = await hotel.JoinAsync("Carl", "de");
        await hotel.AskAsync(bob, "Chair");
        await hotel.AskAsync(greta, "Stool");
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        chair.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf("Chair")) != null, "the first file");
        var faults = FaultsOf(hotel);
        faults.RefusedReads.Add(typeof(TextRow));
        await hotel.AskAsync(carl, Unknown);

        stool.Held!.SetResult();
        await UntilAsync(hotel, () => known.Find(HashOf("Stool")) != null, "the second file");
        faults.RefusedReads.Clear();
        await hotel.AskAsync(carl, Unknown);
        await PassUntilAsync(hotel, () => bob.TextAnswers().Count > 0 && greta.TextAnswers().Count > 0);

        // Both answers come while the last file is still read.
        Assert.Equal([Translated("Chair")], AnswersTo(bob, "Chair"));
        Assert.Equal([Translated("Stool")], AnswersTo(greta, "Stool"));
        await ReadAsync(hotel, last);

        Assert.Single(bob.TextAnswers());
        Assert.Single(greta.TextAnswers());
    }

    /// <summary>One search of 10,000 kept hashes allocates several megabytes. An ask without a search allocates some kilobytes.</summary>
    private const long LessThanASearch = 1_000_000;

    /// <summary>
    /// 10,000 hashes wait, and only Bob's text is known: he asked for it first, and the other players for hashes that no file has.
    /// </summary>
    private static async Task<FakePlayer> FillBehindBobAsync(HalfRead half)
    {
        await half.Hotel.ChangeAsync("player_texts_per_minute", "0");
        await half.AskAsync("Bob", "Chair");
        await FillAsync(half.Hotel);
        await half.ReadFirstAsync("Chair");

        return await half.PlayerAsync("Bob");
    }

    /// <summary>What one ask allocates. The fake hotel handles it on the thread of the test, so other tests do not count.</summary>
    private static async Task<long> AllocatedByAskAsync(FakeHotel hotel, FakePlayer player, string text)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        await hotel.AskAsync(player, text);

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Fact]
    public async Task ARetryWhileStorageRefusesDoesNotSearchTheKeptHashesAgain()
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair");
        var bob = await FillBehindBobAsync(half);
        var greta = await half.PlayerAsync("Greta");
        var faults = FaultsOf(half.Hotel);
        faults.RefusedReads.Add(typeof(TextRow));

        // The first ask after the load can search all of them.
        await half.AskAsync("Greta", "Chair");

        for (var retry = 0; retry < 5; retry++) {
            Assert.InRange(await AllocatedByAskAsync(half.Hotel, greta, "Chair"), 0, LessThanASearch);
        }

        faults.RefusedReads.Clear();
        await half.AskAsync("Greta", "Chair");
        await PassUntilAsync(half.Hotel, () => bob.TextAnswers().Count > 0 && greta.TextAnswers().Count > 0);

        Assert.Equal([Translated("Chair")], AnswersTo(bob, "Chair"));
        Assert.Equal([Translated("Chair")], AnswersTo(greta, "Chair"));
        await half.AssertHasPaidAsync(bob);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnAskAfterTheKeptHashesWereComparedDoesNotSearchThemAgain(bool hasBobAnotherLanguage)
    {
        await using var half = await HalfRead.StartAsync("Chair");
        var bob = await FillBehindBobAsync(half);
        var greta = await half.PlayerAsync("Greta");

        if (hasBobAnotherLanguage) {
            await half.Hotel.SendFromClientAsync(bob, new PickMessage("it", true));
        }

        // The first ask after the load can search all of them.
        await half.AskAsync("Greta", Unknown);

        for (var ask = 0; ask < 5; ask++) {
            Assert.InRange(await AllocatedByAskAsync(half.Hotel, greta, Unknown), 0, LessThanASearch);
        }

        await PassUntilAsync(half.Hotel, () => hasBobAnotherLanguage || bob.TextAnswers().Count > 0);
        Assert.Equal(hasBobAnotherLanguage ? 0 : 1, bob.TextAnswers().Count);
    }

    /// <summary>
    /// Ends the reading of both files in one of the ways that it can end. The job that handles the kept asks does not run after the end.
    /// </summary>
    private static async Task EndReadingAsync(HalfRead half, string way)
    {
        var (hotel, known) = (half.Hotel, half.Hotel.Services.GetRequiredService<KnownTexts>());
        var error = new PluginCallException(CallError.Unavailable, "The catalogue is not available.");

        if (way == "a file fails") {
            half.Second.Status = 500;
        }
        else if (way == "the catalogue fails") {
            CatalogueOf(hotel).PagesError = error;
        }
        else if (way == "the revision cannot be read") {
            CatalogueOf(hotel).RevisionError = error;
        }

        if (way == "an unexpected error") {
            var queue = (FailingQueue)hotel.Services.GetRequiredService<IPluginQueue>();
            half.First.Held!.SetResult();
            await UntilAsync(hotel, () => known.Find(HashOf("Chair")) != null, "the first file");

            // The queue fails when the second file is handed over.
            queue.FailNextPost();
            half.Second.Held!.SetResult();
            await hotel.WaitWithQueueAsync(known.IdleAsync);
            Assert.Equal(1, queue.Failed);
        }
        else if (way == "the revision cannot be read later") {
            // The catalogue changes while the plugin reads its pages, so it stays closed until the next read.
            var catalogue = CatalogueOf(hotel);
            catalogue.ReadsAtRelease = true;
            catalogue.Hold();
            half.First.Held!.SetResult();
            half.Second.Held!.SetResult();
            await HeldReadAsync(hotel, catalogue);
            hotel.LoadCatalog(Summer());
            await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
            catalogue.Release();
            await hotel.WaitWithQueueAsync(known.IdleAsync);
            Assert.True(known.IsReading);

            // The job that looks at the catalogue each minute cannot read its revision, so nothing is read any more.
            catalogue.RevisionError = error;
            await known.RunAsync(CancellationToken.None);
        }
        else {
            half.First.Held!.SetResult();
            half.Second.Held!.SetResult();
            await hotel.WaitWithQueueAsync(known.IdleAsync);
        }

        Assert.False(known.IsReading);
        Assert.NotNull(known.Find(HashOf("Chair")));
    }

    public static TheoryData<string, bool> WaysToEnd()
    {
        var ways = new TheoryData<string, bool>();

        foreach (var way in new[] {
            "the files are read", "a file fails", "the catalogue fails", "the revision cannot be read",
            "the revision cannot be read later", "an unexpected error",
        }) {
            ways.Add(way, false);
            ways.Add(way, true);
        }

        return ways;
    }

    // Bob reads Italian when the reading ends, so his ask is over then, also when he picks German again right after.
    [Theory]
    [MemberData(nameof(WaysToEnd))]
    public async Task AnAskOfAPlayerWithAnotherLanguageWhenTheReadingEndsCostsNothing(string way, bool isRefused)
    {
        await using var half = await HalfRead.StartAsync<PluginWithSteeredEnd>("Chair", "Table", "Lamps");
        await half.AskAsync("Bob", "Chair");
        await half.AskAsync("Greta", "Table");
        var (bob, greta) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"));
        var faults = FaultsOf(half.Hotel);
        await half.Hotel.SendFromClientAsync(bob, new PickMessage("it", true));

        if (isRefused) {
            faults.RefusedReads.Add(typeof(TextRow));
        }

        await EndReadingAsync(half, way);

        if (isRefused) {
            await PassAsync(half.Hotel);
        }

        await half.Hotel.SendFromClientAsync(bob, new PickMessage("de", true));

        if (isRefused) {
            await PassAsync(half.Hotel);
            faults.RefusedReads.Clear();
        }

        await PassUntilAsync(half.Hotel, () => greta.TextAnswers().Count > 0);
        await PassAsync(half.Hotel);

        Assert.Empty(bob.TextAnswers());
        Assert.Equal([Translated("Table")], greta.TextAnswers().Select(answer => answer.Text));
        Assert.Equal(["Table"], half.Azure.SentTexts());
        Assert.Equal([Translated("Lamps")], await half.Hotel.TranslateTextsAsync(bob, "Lamps"));
    }

    // The hotel has French when the reading ends, and Bob asked when it had English.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnAskFromAnotherHotelLanguageWhenTheReadingEndsCostsNothing(bool isRefused)
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair", "Table", "Lamps");
        await half.AskAsync("Bob", "Chair");
        var (bob, greta) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"));
        var faults = FaultsOf(half.Hotel);
        await half.Hotel.ChangeAsync("hotel_language", "fr");

        if (isRefused) {
            // An ask that fits, so that the plugin has a read to try again.
            await half.AskAsync("Greta", "Table");
            faults.RefusedReads.Add(typeof(TextRow));
        }

        await EndReadingAsync(half, "the files are read");

        if (isRefused) {
            await PassAsync(half.Hotel);
        }

        await half.Hotel.ChangeAsync("hotel_language", "en");

        if (isRefused) {
            await PassAsync(half.Hotel);
            faults.RefusedReads.Clear();
        }

        await PassAsync(half.Hotel);

        Assert.Empty(bob.TextAnswers());
        Assert.Empty(greta.TextAnswers());
        Assert.Empty(half.Azure.SentTexts());
        Assert.Equal([Translated("Lamps")], await half.Hotel.TranslateTextsAsync(bob, "Lamps"));
    }

    // Bob reads German when the reading ends, so his ask fits. It waits until a read works, and what counts is his language then.
    [Theory]
    [InlineData("", true)]
    [InlineData("it de", true)]
    [InlineData("it", false)]
    public async Task AnAskThatFitsWhenTheReadingEndsWaitsForAReadThatWorks(string picks, bool isAnswered)
    {
        await using var half = await HalfRead.StartAsync<PluginWithRefusingStorage>("Chair", "Table", "Lamps");
        await half.AskAsync("Bob", "Chair");
        await half.AskAsync("Greta", "Table");
        var (bob, greta) = (await half.PlayerAsync("Bob"), await half.PlayerAsync("Greta"));
        var faults = FaultsOf(half.Hotel);
        faults.RefusedReads.Add(typeof(TextRow));
        await EndReadingAsync(half, "the files are read");
        await PassAsync(half.Hotel);

        foreach (var language in picks.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
            await half.Hotel.SendFromClientAsync(bob, new PickMessage(language, true));
            await PassAsync(half.Hotel);
        }

        Assert.Empty(bob.TextAnswers());
        Assert.Empty(greta.TextAnswers());
        faults.RefusedReads.Clear();
        await PassUntilAsync(half.Hotel, () => greta.TextAnswers().Count > 0 && (!isAnswered || bob.TextAnswers().Count > 0));
        await PassAsync(half.Hotel);

        string[] sent = isAnswered ? ["Chair", "Table"] : ["Table"];
        string[] ofBob = isAnswered ? [Translated("Chair")] : [];
        Assert.Equal(ofBob, bob.TextAnswers().Select(answer => answer.Text));
        Assert.Equal([Translated("Table")], greta.TextAnswers().Select(answer => answer.Text));
        Assert.Equal(sent, half.Azure.SentTexts().Order());

        if (!isAnswered) {
            // The ask is over, also when Bob picks German again.
            await half.Hotel.SendFromClientAsync(bob, new PickMessage("de", true));
            await PassAsync(half.Hotel);
            Assert.Empty(bob.TextAnswers());
        }

        string?[] next = [isAnswered ? null : Translated("Lamps")];
        Assert.Equal(next, await half.Hotel.TranslateTextsAsync(bob, "Lamps"));
    }

    // 350 asks wait, and the read for the 301st fails. So something goes out only when the first group does not reach that ask.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AGroupOfKeptAsksNeverHasMoreThan300(bool hasEnded)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var texts = Numbered(350, 12);
        var first = Held(files, "/first.json", texts);
        var second = Held(files, "/second.json", "Text of the second file");
        await using var hotel = await Hotels.StartAsync<PluginWithRefusingStorage>(
            azure, ("mode", "Both"), ("text_files", $"{files.Address("/first.json")} {files.Address("/second.json")}"), ("player_texts_per_minute", "0"));
        var ann = await hotel.JoinAsync("Ann", "de");
        var ben = await hotel.JoinAsync("Ben", "de");
        var carl = await hotel.JoinAsync("Carl", "de");
        await hotel.AskAsync(ann, texts[..200]);
        await hotel.AskAsync(ben, texts[200..]);
        FaultsOf(hotel).RefusedTexts.Add(HashOf(texts[300]));
        var known = hotel.Services.GetRequiredService<KnownTexts>();
        first.Held!.SetResult();

        if (hasEnded) {
            second.Held!.SetResult();
            await UntilAsync(hotel, () => !known.IsReading, "the files");
        }
        else {
            await UntilAsync(hotel, () => known.Find(HashOf(texts[^1])) != null, "the first file");
            await hotel.AskAsync(carl, Unknown);
        }

        await PassUntilAsync(hotel, () => ann.TextAnswers().Count + ben.TextAnswers().Count > 0);
        await PassAsync(hotel);
        var answered = ann.TextAnswers().Concat(ben.TextAnswers()).Select(answer => answer.Hash).ToList();

        Assert.InRange(answered.Count, 1, 300);
        Assert.Subset(texts[..300].Select(HashOf).ToHashSet(), answered.ToHashSet());
    }
}

/// <summary>A plugin whose catalogue, storage and queue a test can let fail.</summary>
public sealed class PluginWithSteeredEnd : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var catalogue = (ICatalog)builder.Services.Last(service => service.ServiceType == typeof(ICatalog)).ImplementationInstance!;
        var storage = (IStorage)builder.Services.Last(service => service.ServiceType == typeof(IStorage)).ImplementationInstance!;
        var queue = (IPluginQueue)builder.Services.Last(service => service.ServiceType == typeof(IPluginQueue)).ImplementationInstance!;
        builder.Services.AddSingleton<ICatalog>(new SteeredCatalog(catalogue));
        builder.Services.AddSingleton<IStorage>(new RefusingStorage(storage, new StorageFaults()));
        builder.Services.AddSingleton<IPluginQueue>(new FailingQueue(queue));
        base.Configure(builder);
    }
}
