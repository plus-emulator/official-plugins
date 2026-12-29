using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>A plugin that starts with a day on which hotel texts used 29990 characters already.</summary>
public sealed class PluginWithUsedTextDay : TranslatorPlugin
{
    public const long Used = 29_990;

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var storage = context.Services.GetRequiredService<IStorage>();
        await storage.Table<DayUsageRow>().UpsertAsync(new DayUsageRow { Day = "2026-12-07", Characters = Used, TextCharacters = Used });
        await base.StartAsync(context, cancellation);
    }
}

/// <summary>A plugin that starts with a day of 100000 characters, of which 99990 were for hotel texts.</summary>
public sealed class PluginWithUsedMixedDay : TranslatorPlugin
{
    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var storage = context.Services.GetRequiredService<IStorage>();
        await storage.Table<DayUsageRow>().UpsertAsync(new DayUsageRow { Day = "2026-12-07", Characters = 100_000, TextCharacters = 99_990 });
        await base.StartAsync(context, cancellation);
    }
}

/// <summary>A plugin that starts with the row of a month that another hotel saved, as after a restart.</summary>
public sealed class PluginWithSavedMonth : TranslatorPlugin
{
    public static UsageRow? Saved { get; set; }

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var storage = context.Services.GetRequiredService<IStorage>();
        await storage.Table<UsageRow>().UpsertAsync(Saved!);
        await base.StartAsync(context, cancellation);
    }
}

public sealed class TextLimitTests
{
    private sealed record World(FakeAzure Azure, TextServer Files, FakeHotel Hotel, FakePlayer Frank, FakePlayer Hans) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Hotel.DisposeAsync();
            await Files.DisposeAsync();
            await Azure.DisposeAsync();
        }
    }

    private static Task<World> StartAsync(string[] known, params (string Name, string Value)[] settings) => StartAsync<TranslatorPlugin>(known, settings);

    private static async Task<World> StartAsync<TPlugin>(string[] known, params (string Name, string Value)[] settings) where TPlugin : TranslatorPlugin, new()
    {
        var (azure, files) = (new FakeAzure(), new TextServer());

        return await JoinAsync(azure, files, await TextHotels.StartAsync<TPlugin>(azure, files.Texts("/texts.json", known), settings));
    }

    private static async Task<World> JoinAsync(FakeAzure azure, TextServer files, FakeHotel hotel)
    {
        return new World(azure, files, hotel, await hotel.JoinAsync("Frank", "en"), await hotel.JoinAsync("Hans", "de"));
    }

    private static string Text(int length, char letter = 'a') => Letters(letter, length);

    private static async Task<(long Month, long Day, long Texts)> CountedAsync(FakeHotel hotel)
    {
        // The count is saved once a minute.
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        var month = await hotel.Storage.Table<UsageRow>().GetAsync("2026-12");
        var day = await hotel.Storage.Table<DayUsageRow>().GetAsync("2026-12-07");

        return (month?.Characters ?? -1, day?.Characters ?? -1, day?.TextCharacters ?? -1);
    }

    [Fact]
    public async Task TheCharactersAsSentCountForEachLanguageInTheMonthTheDayAndTheTexts()
    {
        const string one = "Rock & roll %name% \U0001F600\U0001F600";
        const string two = "<b>Tom & Jerry</b> run";
        await using var world = await StartAsync([one, two]);
        var luca = await world.Hotel.JoinAsync("Luca", "it");

        await world.Hotel.AskAsync(world.Hans, one, two);
        await world.Hotel.AskAsync(luca, one, two);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(4, world.Azure.SentTexts().Count);
        var sent = Characters(world.Azure.SentTexts());
        Assert.Equal((sent, sent, sent), await CountedAsync(world.Hotel));
        Assert.Equal((sent, 2), await world.Hotel.UsageAsync());

        await world.Hotel.ChatAsync(world.Frank, "Hello");
        Assert.Equal((sent + 10, sent + 10, sent), await CountedAsync(world.Hotel));
        Assert.Equal((sent + 10, 3), await world.Hotel.UsageAsync());
    }

    [Fact]
    public async Task AnEmojiCountsTwiceInAHotelTextAsItIsSentToAzure()
    {
        const string text = "Go & see %name% \U0001F600\U0001F600";
        const string prepared = "Go &amp; see <span class=\"notranslate\">%name%</span> \U0001F600\U0001F600";
        await using var world = await StartAsync([text]);

        await world.Hotel.TranslateTextsAsync(world.Hans, text);

        Assert.Equal([prepared], world.Azure.SentTexts());
        long units = prepared.Length;
        Assert.Equal((units, units, units), await CountedAsync(world.Hotel));
        Assert.Equal((units, 1), await world.Hotel.UsageAsync());
    }

    [Fact]
    public async Task ATextWithoutAWordOfItsOwnIsNotSentAndCostsNothing()
    {
        const string logic = "Cost ${price} now";
        await using var world = await StartAsync(["%url%", logic]);

        var answers = await world.Hotel.TranslateTextsAsync(world.Hans, "%url%", logic);

        Assert.Equal(["", ""], answers);
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.Equal((-1, -1, -1), await CountedAsync(world.Hotel));
    }

    [Fact]
    public async Task AJoinedPairCostsTheLengthOfItsOneMark()
    {
        const string text = "%from%-%to% of %total% seen";
        const string prepared = "<span class=\"notranslate\">%from%-%to%</span> of <span class=\"notranslate\">%total%</span> seen";
        await using var world = await StartAsync([text], ("player_text_characters_per_day", $"{prepared.Length}"));

        var answers = await world.Hotel.TranslateTextsAsync(world.Hans, text);

        Assert.Equal([$"[de] {text}"], answers);
        Assert.Equal([prepared], world.Azure.SentTexts());
        long units = prepared.Length;
        Assert.Equal((units, units, units), await CountedAsync(world.Hotel));
    }

    // The half of a limit of 34 is 17, which is one less than two of these texts.
    [Theory]
    [InlineData("player_text_characters_per_day", "17")]
    [InlineData("ui_daily_characters", "17")]
    [InlineData("monthly_characters", "34")]
    [InlineData("characters_per_minute", "34")]
    public async Task AHotelTextWhoseEmojiPassTheEndOfALimitIsNotSent(string limit, string value)
    {
        const string first = "hi \U0001F600\U0001F600\U0001F600";
        const string second = "yo \U0001F600\U0001F600\U0001F600";
        await using var world = await StartAsync([first, second], (limit, value));

        var sent = await world.Hotel.TranslateTextsAsync(world.Hans, first);
        var refused = await world.Hotel.TranslateTextsAsync(world.Hans, second);

        Assert.Equal([$"[de] {first}"], sent);
        Assert.Equal([null], refused);
        Assert.Equal([first], world.Azure.SentTexts());
    }

    [Fact]
    public async Task TheNumberThatAzureCountedIsTakenOver()
    {
        await using var world = await StartAsync([Text(10)]);
        world.Azure.MeteredUsage = "15";

        await world.Hotel.TranslateTextsAsync(world.Hans, Text(10));

        var counted = await CountedAsync(world.Hotel);
        Assert.Equal((15, 15), (counted.Month, counted.Day));
    }

    [Theory]
    [InlineData("monthly_characters")]
    [InlineData("characters_per_minute")]
    public async Task ACallThatWouldPassALimitIsNotMadeAndSavedRowsAreStillAnswered(string setting)
    {
        await using var world = await StartAsync([Text(40), Text(20, 'b')], (setting, "30"));
        await world.Hotel.SaveAsync("de", Text(20, 'b'), "Gespeichert");

        var answers = await world.Hotel.TranslateTextsAsync(world.Hans, Text(40), Text(20, 'b'));

        Assert.Equal([null, "Gespeichert"], answers);
        Assert.Empty(world.Azure.TranslateCalls);

        await world.Hotel.ChangeAsync(setting, "1000");
        Assert.Equal([$"[de] {Text(40)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(40)));
    }

    [Fact]
    public async Task AHotelTextCallThatDoesNotFitDoesNotMakeTheMonthLimitReached()
    {
        await using var world = await StartAsync([Text(150), Text(20, 'b')], ("monthly_characters", "100"));
        var staff = await world.Hotel.StaffAsync();
        await world.Hotel.ChatAsync(world.Frank, "Hello");

        Assert.Equal([null], await world.Hotel.TranslateTextsAsync(world.Hans, Text(150)));
        await world.Hotel.ChatAsync(world.Frank, "World");

        Assert.Equal(["[de] Hello", "[de] World"], world.Hans.Translated());
        Assert.Empty(world.Azure.TextCalls());
        Assert.Contains("Chat translation: on.", await world.Hotel.StatusAsync(staff));
        Assert.Equal([$"[de] {Text(20, 'b')}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20, 'b')));
    }

    [Fact]
    public async Task HotelTextsStopAtTheirOwnDailyLimitAndChatGoesOn()
    {
        await using var world = await StartAsync([Text(90), Text(20, 'b'), Text(30, 'c')], ("ui_daily_characters", "100"));
        await world.Hotel.SaveAsync("de", Text(30, 'c'), "Gespeichert");
        var staff = await world.Hotel.StaffAsync();
        Assert.Equal([$"[de] {Text(90)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(90)));

        var answers = await world.Hotel.TranslateTextsAsync(world.Hans, Text(20, 'b'), Text(30, 'c'));
        await world.Hotel.ChatAsync(world.Frank, "Hello");

        Assert.Equal([null, "Gespeichert"], answers);
        Assert.Single(world.Azure.TextCalls());
        Assert.Equal(["[de] Hello"], world.Hans.Translated());
        Assert.Contains("Chat translation: on.", await world.Hotel.StatusAsync(staff));
    }

    [Fact]
    public async Task ChatLinesDoNotCountAgainstTheDailyLimitOfHotelTexts()
    {
        await using var world = await StartAsync([Text(40)], ("ui_daily_characters", "50"));
        await world.Hotel.ChatAsync(world.Frank, Text(200, 'z'));
        Assert.Single(world.Hans.Lines());

        Assert.Equal([$"[de] {Text(40)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(40)));
    }

    [Fact]
    public async Task HotelTextsWithAnOwnDailyLimitGetItAgainOnTheNextDay()
    {
        var large = Numbered(7, 4000);
        var (rest, more) = (Text(2000), Text(10, 'b'));
        var (azure, files) = (new FakeAzure(), new TextServer());
        var beforeMidnight = new DateTimeOffset(2026, 12, 7, 23, 50, 0, TimeSpan.Zero);
        var hotel = await Hotels.StartAsync(azure, beforeMidnight, ("mode", "Both"), ("characters_per_minute", "0"), ("player_text_characters_per_day", "0"),
            ("ui_daily_characters", "30000"), ("text_files", files.Texts("/texts.json", [.. large, rest, more])));
        await hotel.SettleTextsAsync();
        await using var world = await JoinAsync(azure, files, hotel);
        Assert.All(await world.Hotel.TranslateTextsAsync(world.Hans, large), Assert.NotNull);
        Assert.Equal([$"[de] {rest}"], await world.Hotel.TranslateTextsAsync(world.Hans, rest));

        Assert.Equal([null], await world.Hotel.TranslateTextsAsync(world.Hans, more));

        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));
        Assert.Equal([$"[de] {more}"], await world.Hotel.TranslateTextsAsync(world.Hans, more));
    }

    [Fact]
    public async Task ADailyLimitOf0MeansThatHotelTextsHaveNoOwnLimit()
    {
        var texts = Numbered(9, 4000);
        await using var world = await StartAsync(texts, ("characters_per_minute", "0"), ("ui_daily_characters", "0"), ("player_text_characters_per_day", "0"));

        var answers = await world.Hotel.TranslateTextsAsync(world.Hans, texts);

        Assert.Equal(texts.Select(text => $"[de] {text}"), answers);
    }

    [Fact]
    public async Task TheCountOfHotelTextsOfTheDayIsStillThereAfterARestart()
    {
        await using var world = await StartAsync<PluginWithUsedTextDay>([Text(5), Text(20, 'b')], ("ui_daily_characters", "30000"));

        Assert.Equal([$"[de] {Text(5)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(5)));
        Assert.Equal([null], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20, 'b')));

        Assert.Equal((PluginWithUsedTextDay.Used + 5, PluginWithUsedTextDay.Used + 5), await DayAsync(world.Hotel));
    }

    private static async Task<(long, long)> DayAsync(FakeHotel hotel)
    {
        var counted = await CountedAsync(hotel);

        return (counted.Day, counted.Texts);
    }

    [Theory]
    [InlineData(400, 0)]
    [InlineData(401, 0)]
    [InlineData(403, 0)]
    [InlineData(429, 0)]
    [InlineData(500, 10)]
    public async Task TheCharactersOfACallThatAzureDidNotBillAreGivenBack(int status, long counted)
    {
        await using var world = await StartAsync([Text(10)]);
        world.Azure.FailWith = status;

        await world.Hotel.TranslateTextsAsync(world.Hans, Text(10));

        Assert.Single(world.Azure.TextCalls());
        Assert.Equal((counted, counted, counted), await CountedAsync(world.Hotel));
    }

    [Theory]
    [InlineData(400, true)]
    [InlineData(500, false)]
    public async Task TheDailyLimitOfHotelTextsGetsBackOnlyWhatAzureDidNotBill(int status, bool room)
    {
        await using var world = await StartAsync([Text(10)], ("ui_daily_characters", "10"));
        world.Azure.FailWith = status;
        await world.Hotel.TranslateTextsAsync(world.Hans, Text(10));
        world.Azure.FailWith = null;
        Assert.Single(world.Azure.TextCalls());

        var answers = await world.Hotel.TranslateTextsAsync(world.Hans, Text(10));

        Assert.Equal([room ? $"[de] {Text(10)}" : null], answers);
    }

    [Fact]
    public async Task HotelTextsDoNotUseTheLimitForTheLinesOfAPlayer()
    {
        await using var world = await StartAsync([Text(100)], ("player_characters_per_minute", "20"));
        Assert.Equal([$"[de] {Text(100)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(100)));

        world.Azure.DetectedLanguage = "de";
        await world.Hotel.ChatAsync(world.Hans, "Abcdefghij");

        Assert.Single(world.Frank.Lines());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChatAndHotelTextsShareTheLimitOfAMinute(bool chatFirst)
    {
        // Hotel texts get half of the minute, so their 20 characters fit, and a line of 30 more does not.
        await using var world = await StartAsync([Text(20)], ("characters_per_minute", "40"));

        if (chatFirst) {
            await world.Hotel.ChatAsync(world.Frank, Text(30, 'z'));
            Assert.Equal([null], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20)));
            Assert.Empty(world.Azure.TextCalls());
        }
        else {
            Assert.Equal([$"[de] {Text(20)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20)));
            await world.Hotel.ChatAsync(world.Frank, Text(30, 'z'));
            Assert.Empty(world.Hans.Lines());
        }

        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        Assert.Equal([$"[de] {Text(20)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20)));
    }

    private const string PlayerDayLimit = "player_text_characters_per_day";

    private static string Translated(string text) => $"[de] {text}";

    private static Task<List<string?>> AsksAsync(World world, FakePlayer player, params string[] texts) => world.Hotel.TranslateTextsAsync(player, texts);

    [Fact]
    public async Task APlayerGets50000CharactersOfHotelTextsADayByDefault()
    {
        var large = Numbered(12, 4000);
        var (over, rest, more) = (Text(4000, 'b'), Text(2000, 'd'), Text(10, 'e'));
        string[] asked = [.. large, over, rest];
        await using var world = await StartAsync([.. asked, more], ("characters_per_minute", "0"));

        var answers = await AsksAsync(world, world.Hans, asked);

        // The text of 4000 after 48000 does not fit in the day of the player, and the smaller one after it does.
        Assert.Equal([.. large.Select(Translated), null, Translated(rest)], answers);
        Assert.Equal([null], await AsksAsync(world, world.Hans, more));
        Assert.Equal(50_000, Characters(world.Azure.SentTexts()));
    }

    [Fact]
    public async Task OneMessageWithTheLongestTextsUsesNoMoreThanTheLimitOfAPlayer()
    {
        var texts = Numbered(30, 4000);
        await using var world = await StartAsync(texts);

        await world.Hotel.AskAsync(world.Hans, texts);
        await world.Hotel.SettleTextsAsync();
        await world.Hotel.PassMinutesAsync(4);

        // Three texts fit in the half of each minute, and twelve in the day of the player.
        Assert.Equal(12, world.Hans.TextAnswers().Count);
        Assert.Equal(48_000, Characters(world.Azure.SentTexts()));
    }

    [Theory]
    [InlineData("150", false)]
    [InlineData("151", true)]
    public async Task TheLimitOfAPlayerCountsTheCharactersAsTheyGoToAzure(string limit, bool sent)
    {
        // 31 characters that go to Azure as 151.
        var text = "a" + Text(30, '&');
        await using var world = await StartAsync([text], (PlayerDayLimit, limit));

        var answers = await AsksAsync(world, world.Hans, text);

        Assert.Equal([sent ? Translated(text) : null], answers);
    }

    [Fact]
    public async Task SavedTranslationsCostNothingOfTheLimitOfAPlayer()
    {
        var (saved, fits, over) = (Text(100, 's'), Text(20), Text(5, 'c'));
        await using var world = await StartAsync([saved, fits, over], (PlayerDayLimit, "20"));
        await world.Hotel.SaveAsync("de", saved, "Gespeichert");

        var answers = await AsksAsync(world, world.Hans, saved, fits, over);

        Assert.Equal(["Gespeichert", Translated(fits), null], answers);
        Assert.Equal([fits], world.Azure.SentTexts());
    }

    [Fact]
    public async Task ATextThatDoesNotFitForAPlayerCanStillBeTranslatedForAnotherPlayer()
    {
        var (all, next) = (Text(20), Text(10, 'b'));
        await using var world = await StartAsync([all, next], (PlayerDayLimit, "20"));
        var gina = await world.Hotel.JoinAsync("Gina", "de");
        Assert.Equal([Translated(all)], await AsksAsync(world, world.Hans, all));

        Assert.Equal([null], await AsksAsync(world, world.Hans, next));
        Assert.Single(world.Azure.TextCalls());

        Assert.Equal([Translated(next)], await AsksAsync(world, gina, next));
        // The translation is saved now, so it costs Hans nothing.
        Assert.Equal([Translated(next)], await AsksAsync(world, world.Hans, next));
    }

    [Fact]
    public async Task ATextThatSeveralPlayersWaitForCountsForTheFirstWhoAsked()
    {
        var (shared, more, ten, other) = (Text(15), Text(10, 'b'), Text(10, 'c'), Text(10, 'd'));
        await using var world = await StartAsync([shared, more, ten, other], (PlayerDayLimit, "20"));
        var gina = await world.Hotel.JoinAsync("Gina", "de");

        await world.Hotel.AskAsync(world.Hans, shared);
        await world.Hotel.AskAsync(gina, shared);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(Translated(shared), Assert.Single(world.Hans.TextAnswers()).Text);
        Assert.Equal(Translated(shared), Assert.Single(gina.TextAnswers()).Text);
        Assert.Equal([null], await AsksAsync(world, world.Hans, more));
        Assert.Equal([Translated(ten), Translated(other)], await AsksAsync(world, gina, ten, other));
    }

    [Fact]
    public async Task APlayerAtTheLimitDoesNotStopATextThatAnotherPlayerWaitsFor()
    {
        var (all, waited, asked, over) = (Text(20), Text(10, 'b'), Text(10, 'c'), Text(11, 'd'));
        await using var world = await StartAsync([all, waited, asked, over], (PlayerDayLimit, "20"));
        var gina = await world.Hotel.JoinAsync("Gina", "de");
        await AsksAsync(world, world.Hans, all);

        // Gina asks first, and Hans, who has no room left, joins her.
        await world.Hotel.AskAsync(gina, waited);
        await world.Hotel.AskAsync(world.Hans, waited);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(Translated(waited), Assert.Single(gina.TextAnswers()).Text);
        Assert.Equal([Translated(all), Translated(waited)], world.Hans.TextAnswers().Select(answer => answer.Text));

        // Hans asks first, so the text goes to Azure only because Gina asks too.
        await world.Hotel.AskAsync(world.Hans, asked);
        await world.Hotel.AskAsync(gina, asked);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(Translated(asked), gina.TextAnswers().Last().Text);
        Assert.Equal([all, waited, asked], world.Azure.SentTexts());
        // Both texts counted for Gina, so her 20 characters are used up.
        Assert.Equal([null], await AsksAsync(world, gina, over));
    }

    [Fact]
    public async Task ARelogDoesNotResetTheLimitOfAPlayer()
    {
        var (all, next) = (Text(20), Text(10, 'b'));
        await using var world = await StartAsync([all, next], (PlayerDayLimit, "20"));
        await AsksAsync(world, world.Hans, all);

        await world.Hotel.LogoutAsync(world.Hans);
        await world.Hotel.LoginAsync(world.Hans);
        await world.Hotel.EnterRoomAsync(world.Hans, Hotels.Lobby);
        await world.Hotel.ClientReadyAsync(world.Hans);

        Assert.Equal("de", world.Hans.State().Language);
        Assert.Equal([null], await AsksAsync(world, world.Hans, next));
        Assert.Single(world.Azure.TextCalls());
    }

    [Fact]
    public async Task ANewUtcDayGivesAPlayerTheWholeLimitAgain()
    {
        var (all, next, rest, over) = (Text(20), Text(10, 'b'), Text(10, 'c'), Text(5, 'd'));
        var (azure, files) = (new FakeAzure(), new TextServer());
        var beforeMidnight = new DateTimeOffset(2026, 12, 7, 23, 50, 0, TimeSpan.Zero);
        var hotel = await Hotels.StartAsync(azure, beforeMidnight, ("mode", "Both"), (PlayerDayLimit, "20"),
            ("text_files", files.Texts("/texts.json", all, next, rest, over)));
        await hotel.SettleTextsAsync();
        await using var world = await JoinAsync(azure, files, hotel);
        await AsksAsync(world, world.Hans, all);
        Assert.Equal([null], await AsksAsync(world, world.Hans, next));

        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));

        Assert.Equal([Translated(next), Translated(rest)], await AsksAsync(world, world.Hans, next, rest));
        Assert.Equal([null], await AsksAsync(world, world.Hans, over));
    }

    [Fact]
    public async Task ALimitOf0MeansThatAPlayerHasNoOwnLimit()
    {
        var texts = Numbered(3, 4000);
        await using var world = await StartAsync(texts, ("characters_per_minute", "0"), (PlayerDayLimit, "0"));

        Assert.Equal(texts.Select(Translated), await AsksAsync(world, world.Hans, texts));
    }

    [Theory]
    [InlineData(400, true)]
    [InlineData(500, false)]
    public async Task TheLimitOfAPlayerGetsBackOnlyWhatAzureDidNotBill(int status, bool room)
    {
        var (text, next) = (Text(10), Text(5, 'b'));
        await using var world = await StartAsync([text, next], (PlayerDayLimit, "10"));
        world.Azure.FailWith = status;
        await AsksAsync(world, world.Hans, text);
        world.Azure.FailWith = null;

        var answers = await AsksAsync(world, world.Hans, text);

        Assert.Equal([room ? Translated(text) : null], answers);
        Assert.Equal([null], await AsksAsync(world, world.Hans, next));
    }

    [Fact]
    public async Task ATextThatDoesNotGoToAzureDoesNotCountForThePlayer()
    {
        var (kept, large, small) = (Text(20), Text(90, 'b'), Text(10, 'c'));
        await using var world = await StartAsync([kept, large, small], (PlayerDayLimit, "100"), ("ui_daily_characters", "10"));
        Assert.Equal([null], await AsksAsync(world, world.Hans, kept));
        await world.Hotel.ChangeAsync("ui_daily_characters", "1000");

        Assert.Equal([Translated(large)], await AsksAsync(world, world.Hans, large));
        Assert.Equal([null], await AsksAsync(world, world.Hans, kept));
        Assert.Equal([Translated(small)], await AsksAsync(world, world.Hans, small));
    }

    [Theory]
    [InlineData("100", 50, true)]
    [InlineData("100", 51, false)]
    [InlineData("101", 50, true)]
    [InlineData("101", 51, false)]
    public async Task HotelTextsUseAtMostHalfOfTheLimitOfAMinute(string limit, int length, bool sent)
    {
        await using var world = await StartAsync([Text(length)], ("characters_per_minute", limit));

        var answers = await AsksAsync(world, world.Hans, Text(length));

        Assert.Equal([sent ? Translated(Text(length)) : null], answers);
        Assert.Equal(sent ? length : 0, Characters(world.Azure.SentTexts()));
    }

    [Fact]
    public async Task ATextOverHalfOfTheLastMinuteWaitsAndIsSentLaterWithoutANewAsk()
    {
        var (first, second) = (Text(30), Text(30, 'b'));
        await using var world = await StartAsync([first, second], ("characters_per_minute", "100"));
        Assert.Equal([Translated(first)], await AsksAsync(world, world.Hans, first));
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(30));
        await world.Hotel.AskAsync(world.Hans, second);
        await world.Hotel.SettleTextsAsync();
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(20));
        await world.Hotel.SettleTextsAsync();

        // The first call is less than a minute old.
        Assert.Equal([first], world.Azure.SentTexts());
        Assert.Single(world.Hans.TextAnswers());

        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(10));
        await world.Hotel.SettleTextsAsync();

        Assert.Equal([first, second], world.Azure.SentTexts());
        Assert.Equal([Translated(first), Translated(second)], world.Hans.TextAnswers().Select(answer => answer.Text));
    }

    [Fact]
    public async Task TextsThatTogetherPassHalfOfTheMinuteGoOutInPartsAsTheMinutesPass()
    {
        string[] texts = [Text(30), Text(30, 'b'), Text(30, 'c')];
        await using var world = await StartAsync(texts, ("characters_per_minute", "100"));
        await world.Hotel.AskAsync(world.Hans, texts);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(30, Characters(world.Azure.SentTexts()));
        Assert.Single(world.Hans.TextAnswers());

        await world.Hotel.PassMinutesAsync(3);

        Assert.Equal(3, world.Azure.TextCalls().Count);
        Assert.All(world.Azure.TextCalls(), call => Assert.InRange(Characters(call.Texts), 1, 50));
        Assert.Equal(texts.Select(Translated).Order(), world.Hans.TextAnswers().Select(answer => answer.Text).Order());
    }

    [Fact]
    public async Task HotelTextsOfAllLanguagesShareTheHalfOfTheMinute()
    {
        var (first, second) = (Text(30), Text(30, 'b'));
        await using var world = await StartAsync([first, second], ("characters_per_minute", "100"));
        var luca = await world.Hotel.JoinAsync("Luca", "it");
        await world.Hotel.AskAsync(world.Hans, first);
        await world.Hotel.AskAsync(luca, second);
        await world.Hotel.SettleTextsAsync();

        Assert.Single(world.Azure.TextCalls());

        await world.Hotel.PassMinutesAsync(2);

        Assert.Equal($"[de] {first}", Assert.Single(world.Hans.TextAnswers()).Text);
        Assert.Equal($"[it] {second}", Assert.Single(luca.TextAnswers()).Text);
    }

    [Fact]
    public async Task ChatCanUseTheWholeLimitOfAMinuteWhileHotelTextsWait()
    {
        var (first, second) = (Text(40), Text(40, 'b'));
        await using var world = await StartAsync([first, second], ("characters_per_minute", "100"));
        await world.Hotel.AskAsync(world.Hans, first, second);
        await world.Hotel.SettleTextsAsync();

        await world.Hotel.ChatAsync(world.Frank, Text(60, 'z'));

        Assert.Single(world.Hans.Lines());
        Assert.Equal([first], world.Azure.SentTexts());

        await world.Hotel.PassMinutesAsync(2);

        Assert.Equal([first, second], world.Azure.SentTexts());
        Assert.Equal(2, world.Hans.TextAnswers().Count);
    }

    [Fact]
    public async Task ChatLinesDoNotCountInTheHalfOfTheMinuteOfHotelTexts()
    {
        await using var world = await StartAsync([Text(50)], ("characters_per_minute", "100"));
        await world.Hotel.ChatAsync(world.Frank, Text(50, 'z'));
        Assert.Single(world.Hans.Lines());

        Assert.Equal([Translated(Text(50))], await AsksAsync(world, world.Hans, Text(50)));
    }

    [Fact]
    public async Task TextsThatWaitForTheMinuteStillCountForTheLimitOfTheirPlayer()
    {
        string[] texts = [Text(40), Text(40, 'b'), Text(40, 'c')];
        await using var world = await StartAsync(texts, ("characters_per_minute", "100"), (PlayerDayLimit, "100"));
        await world.Hotel.AskAsync(world.Hans, texts);
        await world.Hotel.SettleTextsAsync();

        await world.Hotel.PassMinutesAsync(4);

        Assert.Equal([texts[0], texts[1]], world.Azure.SentTexts());
        Assert.Equal(2, world.Hans.TextAnswers().Count);
    }

    private const string UiLimit =
        "Hotel texts: at the limit in ui_daily_characters. Until the next day (UTC), only saved texts are translated.";

    /// <summary>The last line of <c>:translator</c>.</summary>
    private static async Task<string> TextsLineAsync(World world, FakePlayer staff) => (await world.Hotel.StatusAsync(staff)).Split('\n').Last();

    /// <summary>A day with 100 characters for hotel texts, of which 90 are used and a text of 20 was not sent.</summary>
    private static async Task<(World World, FakePlayer Staff)> RefusedAsync()
    {
        var world = await StartAsync([Text(90), Text(20, 'b'), Text(5, 'c')], ("ui_daily_characters", "100"));
        var staff = await world.Hotel.StaffAsync();
        Assert.Equal([Translated(Text(90))], await AsksAsync(world, world.Hans, Text(90)));
        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
        Assert.Equal([null], await AsksAsync(world, world.Hans, Text(20, 'b')));

        return (world, staff);
    }

    [Fact]
    public async Task TheStatusSaysThatHotelTextsAreAtTheirDailyLimitAndKeepsTheRestOfTheLine()
    {
        var (azure, files) = (new FakeAzure(), new TextServer());
        var missing = files.Address("/missing.json");
        var hotel = await TextHotels.StartAsync(azure, $"{files.Texts("/texts.json", Text(90), Text(20, 'b'))} {missing}", ("ui_daily_characters", "100"));
        await using var world = await JoinAsync(azure, files, hotel);
        var staff = await world.Hotel.StaffAsync();
        await AsksAsync(world, world.Hans, Text(90));

        await AsksAsync(world, world.Hans, Text(20, 'b'));

        Assert.Equal($"{UiLimit} 2 texts are known, from 1 files and the catalogue. Characters on 2026-12-07: 90 (limit 100). In 2026-12: 90 (limit 950000). Not read: {missing}",
            await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task TheStatusStaysAtTheDailyLimitOfHotelTextsWhenASmallerTextStillFits()
    {
        var (world, staff) = await RefusedAsync();
        await using var _ = world;

        Assert.Equal([Translated(Text(5, 'c'))], await AsksAsync(world, world.Hans, Text(5, 'c')));
        await world.Hotel.ChatAsync(world.Frank, "Hello");
        await world.Hotel.AdvanceAsync(TimeSpan.FromHours(1));
        await world.Hotel.SettleTextsAsync();

        Assert.StartsWith(UiLimit, await TextsLineAsync(world, staff));
        Assert.Contains("Chat translation: on.", await world.Hotel.StatusAsync(staff));
    }

    [Fact]
    public async Task TheStatusSaysOnAgainOnTheNextUtcDayAfterTheDailyLimitOfHotelTexts()
    {
        var (azure, files) = (new FakeAzure(), new TextServer());
        var beforeMidnight = new DateTimeOffset(2026, 12, 7, 23, 50, 0, TimeSpan.Zero);
        var hotel = await Hotels.StartAsync(azure, beforeMidnight, ("mode", "Both"), ("ui_daily_characters", "100"),
            ("text_files", files.Texts("/texts.json", Text(120))));
        await hotel.SettleTextsAsync();
        await using var world = await JoinAsync(azure, files, hotel);
        var staff = await world.Hotel.StaffAsync();
        await AsksAsync(world, world.Hans, Text(120));
        Assert.StartsWith(UiLimit, await TextsLineAsync(world, staff));

        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));

        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
    }

    [Theory]
    [InlineData("mode", "Chat", "Hotel texts: off, because of the mode.")]
    [InlineData("monthly_characters", "50", "Hotel texts: at the limit in monthly_characters.")]
    public async Task AnotherStateComesBeforeTheDailyLimitOfHotelTexts(string setting, string value, string state)
    {
        var (world, staff) = await RefusedAsync();
        await using var _ = world;
        Assert.StartsWith(UiLimit, await TextsLineAsync(world, staff));

        await world.Hotel.ChangeAsync(setting, value);

        Assert.StartsWith(state, await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task APauseComesBeforeTheDailyLimitOfHotelTextsWhichShowsAgainAfterIt()
    {
        var (world, staff) = await RefusedAsync();
        await using var _ = world;
        Assert.StartsWith(UiLimit, await TextsLineAsync(world, staff));
        world.Azure.FailWith = 401;

        await world.Hotel.ChatAsync(world.Frank, "Hello");

        Assert.StartsWith("Hotel texts: paused until ", await TextsLineAsync(world, staff));
        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));
        Assert.StartsWith(UiLimit, await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task WithoutAnOwnDailyLimitTheStatusNeverSaysThatHotelTextsAreAtIt()
    {
        var (world, staff) = await RefusedAsync();
        await using var _ = world;

        await world.Hotel.ChangeAsync("ui_daily_characters", "0");

        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
    }

    [Theory]
    [InlineData("characters_per_minute")]
    [InlineData(PlayerDayLimit)]
    public async Task AHotelTextThatAnotherLimitStopsDoesNotPutTheStatusAtTheDailyLimitOfHotelTexts(string setting)
    {
        await using var world = await StartAsync([Text(150)], (setting, "100"), ("ui_daily_characters", "1000"));
        var staff = await world.Hotel.StaffAsync();

        Assert.Equal([null], await AsksAsync(world, world.Hans, Text(150)));

        Assert.Empty(world.Azure.TextCalls());
        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
    }

    [Theory]
    [InlineData(400)]
    [InlineData(429)]
    public async Task ARefusalOfAzureDoesNotPutTheStatusAtTheDailyLimitOfHotelTexts(int status)
    {
        await using var world = await StartAsync([Text(20)], ("ui_daily_characters", "100"));
        var staff = await world.Hotel.StaffAsync();
        world.Azure.FailWith = status;

        await AsksAsync(world, world.Hans, Text(20));
        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(2));

        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
    }

    private static Task<string> ChatStateAsync(World world, FakePlayer staff) => StatusLineAsync(world, staff, 0);

    private static Task<string> UsageLineAsync(World world, FakePlayer staff) => StatusLineAsync(world, staff, 2);

    private static async Task<string> StatusLineAsync(World world, FakePlayer staff, int line) => (await world.Hotel.StatusAsync(staff)).Split('\n')[line];

    private static async Task<World> StartAtAsync(DateTimeOffset startsAt, string[] known, params (string Name, string Value)[] settings)
    {
        var (azure, files) = (new FakeAzure(), new TextServer());
        var hotel = await Hotels.StartAsync(azure, startsAt, [("mode", "Both"), ("text_files", files.Texts("/texts.json", known)), .. settings]);
        await hotel.SettleTextsAsync();

        return await JoinAsync(azure, files, hotel);
    }

    private static DateTimeOffset BeforeMidnight(int day) => new(2026, 12, day, 23, 50, 0, TimeSpan.Zero);

    [Fact]
    public async Task HotelTextsHaveNoDailyLimitOfTheirOwnByDefault()
    {
        var texts = Numbered(9, 4000);
        await using var world = await StartAsync(texts, ("characters_per_minute", "0"), (PlayerDayLimit, "0"));
        var staff = await world.Hotel.StaffAsync();

        Assert.Equal(texts.Select(Translated), await AsksAsync(world, world.Hans, texts));

        var line = await TextsLineAsync(world, staff);
        Assert.StartsWith("Hotel texts: on.", line);
        Assert.Contains("Characters on 2026-12-07: 36000 (no limit).", line);
    }

    [Fact]
    public async Task TheDailyLimitOfChatDoesNotStopHotelTexts()
    {
        await using var world = await StartAsync([Text(40)], ("daily_characters", "30"));

        Assert.Equal([Translated(Text(40))], await AsksAsync(world, world.Hans, Text(40)));
    }

    [Fact]
    public async Task HotelTextsStillGoOutWhenChatHasUsedUpTheDay()
    {
        await using var world = await StartAsync([Text(40)], ("daily_characters", "10"));
        var staff = await world.Hotel.StaffAsync();
        await world.Hotel.ChatAsync(world.Frank, "Hello");
        await world.Hotel.ChatAsync(world.Frank, "World");
        await world.Hotel.ChatAsync(world.Frank, "Again");
        Assert.Equal(["[de] Hello", "[de] World"], world.Hans.Translated());

        Assert.Equal([Translated(Text(40))], await AsksAsync(world, world.Hans, Text(40)));

        Assert.StartsWith("Chat translation: at the limit in daily_characters.", await ChatStateAsync(world, staff));
        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task HotelTextsDoNotUseUpTheDayOfChat()
    {
        var texts = Numbered(5, 1000);
        await using var world = await StartAsync(texts, ("daily_characters", "1000"), ("characters_per_minute", "0"),
            ("player_characters_per_minute", "0"), (PlayerDayLimit, "0"));
        var staff = await world.Hotel.StaffAsync();
        Assert.Equal(texts.Select(Translated), await AsksAsync(world, world.Hans, texts));
        Assert.StartsWith("Chat translation: on.", await ChatStateAsync(world, staff));
        var lines = "bcdef".Select(letter => Text(200, letter)).ToList();

        foreach (var line in lines) {
            await world.Hotel.ChatAsync(world.Frank, line);
        }

        await world.Hotel.ChatAsync(world.Frank, "Hello");

        Assert.Equal(lines.Select(Translated), world.Hans.Translated());
        Assert.StartsWith("Chat translation: at the limit in daily_characters.", await ChatStateAsync(world, staff));
        Assert.EndsWith("On 2026-12-07: 1000 (limit 1000).", await UsageLineAsync(world, staff));
        Assert.Contains("Characters on 2026-12-07: 5000 (no limit).", await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task TheNumberThatAzureCountedForHotelTextsStaysOutOfTheDayOfChat()
    {
        await using var world = await StartAsync([Text(40)], ("daily_characters", "10"));
        world.Azure.MeteredUsage = "80";
        Assert.Equal([Translated(Text(40))], await AsksAsync(world, world.Hans, Text(40)));
        world.Azure.MeteredUsage = null;

        await world.Hotel.ChatAsync(world.Frank, "Hello");
        await world.Hotel.ChatAsync(world.Frank, "World");

        Assert.Equal(["[de] Hello", "[de] World"], world.Hans.Translated());
    }

    [Fact]
    public async Task TheCharactersOfHotelTextsStayOutOfTheDayOfChatAfterARestart()
    {
        await using var world = await StartAsync<PluginWithUsedMixedDay>([Text(5)], ("daily_characters", "20"));
        var staff = await world.Hotel.StaffAsync();

        await world.Hotel.ChatAsync(world.Frank, "Hello");
        await world.Hotel.ChatAsync(world.Frank, "World");
        await world.Hotel.ChatAsync(world.Frank, "Again");

        Assert.Equal(["[de] Hello", "[de] World"], world.Hans.Translated());
        Assert.EndsWith("On 2026-12-07: 20 (limit 20).", await UsageLineAsync(world, staff));
    }

    [Fact]
    public async Task TheStatusShowsTheCharactersOfChatForTheDayAndAllCharactersForTheMonth()
    {
        await using var world = await StartAsync([Text(40)]);
        var staff = await world.Hotel.StaffAsync();
        await AsksAsync(world, world.Hans, Text(40));
        await world.Hotel.ChatAsync(world.Frank, "Hello");

        Assert.Equal("Characters in 2026-12: 45 (limit 1900000), in 2 calls. On 2026-12-07: 5 (limit 100000).", await UsageLineAsync(world, staff));
    }

    [Theory]
    [InlineData("100", 50, true)]
    [InlineData("100", 51, false)]
    [InlineData("101", 50, true)]
    [InlineData("101", 51, false)]
    public async Task HotelTextsUseAtMostHalfOfTheMonth(string month, int length, bool sent)
    {
        await using var world = await StartAsync([Text(length)], ("monthly_characters", month));

        var answers = await AsksAsync(world, world.Hans, Text(length));

        Assert.Equal([sent ? Translated(Text(length)) : null], answers);
        Assert.Equal(sent ? length : 0, Characters(world.Azure.SentTexts()));
    }

    [Fact]
    public async Task TheHalfOfTheMonthCountsTheHotelTextsOfAllCallsAndLanguages()
    {
        var (first, second, rest, over) = (Text(30), Text(30, 'b'), Text(20, 'c'), Text(10, 'd'));
        await using var world = await StartAsync([first, second, rest, over], ("monthly_characters", "100"));
        var luca = await world.Hotel.JoinAsync("Luca", "it");
        await world.Hotel.AskAsync(world.Hans, first);
        await world.Hotel.AskAsync(luca, second);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(30, Characters(world.Azure.SentTexts()));
        Assert.Single([.. world.Hans.TextAnswers(), .. luca.TextAnswers()]);

        Assert.Equal([Translated(rest)], await AsksAsync(world, world.Hans, rest));
        Assert.Equal([null], await AsksAsync(world, world.Hans, over));
    }

    [Fact]
    public async Task ChatDoesNotCountInTheHalfOfTheMonthOfHotelTexts()
    {
        await using var world = await StartAsync([Text(40)], ("monthly_characters", "100"));
        await world.Hotel.ChatAsync(world.Frank, Text(60, 'z'));
        Assert.Single(world.Hans.Lines());

        Assert.Equal([Translated(Text(40))], await AsksAsync(world, world.Hans, Text(40)));
    }

    [Fact]
    public async Task HotelTextsStopAtTheWholeMonthAlsoWithinTheirHalfAndTheStatusDoesNotNameTheHalf()
    {
        var (over, fits) = (Text(40), Text(30, 'b'));
        await using var world = await StartAsync([over, fits], ("monthly_characters", "100"));
        var staff = await world.Hotel.StaffAsync();
        await world.Hotel.ChatAsync(world.Frank, Text(70, 'z'));

        Assert.Equal([null], await AsksAsync(world, world.Hans, over));
        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));

        Assert.Equal([Translated(fits)], await AsksAsync(world, world.Hans, fits));
    }

    [Fact]
    public async Task ChatCanUseAllOfTheMonthThatHotelTextsLeave()
    {
        var (half, over) = (Text(50), Text(10, 'b'));
        await using var world = await StartAsync([half, over], ("monthly_characters", "100"));
        Assert.Equal([Translated(half)], await AsksAsync(world, world.Hans, half));
        Assert.Equal([null], await AsksAsync(world, world.Hans, over));

        await world.Hotel.ChatAsync(world.Frank, Text(50, 'z'));
        await world.Hotel.ChatAsync(world.Frank, "Hi");

        Assert.Equal([Translated(Text(50, 'z'))], world.Hans.Translated());
    }

    [Fact]
    public async Task ACallThatTheHalfOfTheMonthStopsLeavesTheLineAndGivesThePlayerTheCharactersBack()
    {
        var (large, saved) = (Text(55), Text(20, 's'));
        await using var world = await StartAsync([large, saved], ("monthly_characters", "100"), (PlayerDayLimit, "60"));
        await world.Hotel.SaveAsync("de", saved, "Gespeichert");

        Assert.Equal([null, "Gespeichert"], await AsksAsync(world, world.Hans, large, saved));

        await world.Hotel.ChangeAsync("monthly_characters", "1000");
        await world.Hotel.PassMinutesAsync(2);
        Assert.Empty(world.Azure.TextCalls());
        Assert.Equal([Translated(large)], await AsksAsync(world, world.Hans, large));
    }

    [Theory]
    [InlineData(400, true)]
    [InlineData(500, false)]
    public async Task TheHalfOfTheMonthGetsBackOnlyWhatAzureDidNotBill(int status, bool room)
    {
        await using var world = await StartAsync([Text(50)], ("monthly_characters", "100"));
        world.Azure.FailWith = status;
        await AsksAsync(world, world.Hans, Text(50));
        world.Azure.FailWith = null;
        Assert.Single(world.Azure.TextCalls());

        var answers = await AsksAsync(world, world.Hans, Text(50));

        Assert.Equal([room ? Translated(Text(50)) : null], answers);
    }

    [Fact]
    public async Task TheNumberThatAzureCountedCountsInTheHalfOfTheMonth()
    {
        var (first, over, fits) = (Text(40), Text(30, 'b'), Text(20, 'c'));
        await using var world = await StartAsync([first, over, fits], ("monthly_characters", "200"));
        world.Azure.MeteredUsage = "80";
        Assert.Equal([Translated(first)], await AsksAsync(world, world.Hans, first));
        world.Azure.MeteredUsage = null;

        Assert.Equal([null], await AsksAsync(world, world.Hans, over));
        Assert.Equal([Translated(fits)], await AsksAsync(world, world.Hans, fits));
    }

    [Fact]
    public async Task TheHalfOfTheMonthIsNotNewOnTheNextDay()
    {
        var (half, next) = (Text(50), Text(10, 'b'));
        await using var world = await StartAtAsync(BeforeMidnight(7), [half, next], ("monthly_characters", "100"));
        var staff = await world.Hotel.StaffAsync();
        Assert.Equal([Translated(half)], await AsksAsync(world, world.Hans, half));
        Assert.Equal([null], await AsksAsync(world, world.Hans, next));

        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));

        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));
        Assert.Equal([null], await AsksAsync(world, world.Hans, next));
    }

    [Fact]
    public async Task ANewUtcMonthGivesHotelTextsTheirHalfAgain()
    {
        var (half, next) = (Text(50), Text(10, 'b'));
        await using var world = await StartAtAsync(BeforeMidnight(31), [half, next], ("monthly_characters", "100"));
        var staff = await world.Hotel.StaffAsync();
        Assert.Equal([Translated(half)], await AsksAsync(world, world.Hans, half));
        Assert.Equal([null], await AsksAsync(world, world.Hans, next));
        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));

        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));

        var line = await TextsLineAsync(world, staff);
        Assert.StartsWith("Hotel texts: on.", line);
        Assert.Contains("In 2027-01: 0 (limit 50).", line);
        Assert.Equal([Translated(next)], await AsksAsync(world, world.Hans, next));
    }

    [Fact]
    public async Task TheHotelTextsOfTheMonthStillCountAfterARestart()
    {
        var (before, over, fits) = (Text(40), Text(11, 'b'), Text(10, 'c'));

        await using (var first = await StartAsync([before], ("monthly_characters", "100"))) {
            Assert.Equal([Translated(before)], await AsksAsync(first, first.Hans, before));
            await first.Hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
            PluginWithSavedMonth.Saved = await first.Hotel.Storage.Table<UsageRow>().GetAsync("2026-12");
        }

        await using var world = await StartAsync<PluginWithSavedMonth>([over, fits], ("monthly_characters", "100"));

        Assert.Equal([null], await AsksAsync(world, world.Hans, over));
        Assert.Equal([Translated(fits)], await AsksAsync(world, world.Hans, fits));
    }

    private const string MonthShare =
        "Hotel texts: at the limit for hotel texts in monthly_characters. Until the next month (UTC), only saved texts are translated.";

    /// <summary>A month of which hotel texts get 100 characters, 90 of them used, and a text of 20 that was not sent.</summary>
    private static async Task<(World World, FakePlayer Staff)> ShareRefusedAsync()
    {
        var world = await StartAsync([Text(90), Text(20, 'b'), Text(5, 'c')], ("monthly_characters", "200"));
        var staff = await world.Hotel.StaffAsync();
        Assert.Equal([Translated(Text(90))], await AsksAsync(world, world.Hans, Text(90)));
        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
        Assert.Equal([null], await AsksAsync(world, world.Hans, Text(20, 'b')));

        return (world, staff);
    }

    [Fact]
    public async Task TheStatusSaysThatHotelTextsAreAtTheirHalfOfTheMonthAndKeepsTheRestOfTheLine()
    {
        var (azure, files) = (new FakeAzure(), new TextServer());
        var missing = files.Address("/missing.json");
        var hotel = await TextHotels.StartAsync(azure, $"{files.Texts("/texts.json", Text(90), Text(20, 'b'))} {missing}", ("monthly_characters", "200"));
        await using var world = await JoinAsync(azure, files, hotel);
        var staff = await world.Hotel.StaffAsync();
        await AsksAsync(world, world.Hans, Text(90));

        await AsksAsync(world, world.Hans, Text(20, 'b'));

        Assert.Equal($"{MonthShare} 2 texts are known, from 1 files and the catalogue. Characters on 2026-12-07: 90 (no limit). In 2026-12: 90 (limit 100). Not read: {missing}",
            await TextsLineAsync(world, staff));
        Assert.StartsWith("Chat translation: on.", await ChatStateAsync(world, staff));
    }

    [Fact]
    public async Task AFullHalfOfTheMonthWithoutARefusedCallStillSaysOn()
    {
        await using var world = await StartAsync([Text(50)], ("monthly_characters", "100"));
        var staff = await world.Hotel.StaffAsync();

        Assert.Equal([Translated(Text(50))], await AsksAsync(world, world.Hans, Text(50)));

        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task TheStatusStaysAtTheHalfOfTheMonthWhenASmallerTextStillFits()
    {
        var (world, staff) = await ShareRefusedAsync();
        await using var _ = world;

        Assert.Equal([Translated(Text(5, 'c'))], await AsksAsync(world, world.Hans, Text(5, 'c')));
        await world.Hotel.ChatAsync(world.Frank, "Hello");
        await world.Hotel.AdvanceAsync(TimeSpan.FromHours(1));
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(["[de] Hello"], world.Hans.Translated());
        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));
        Assert.StartsWith("Chat translation: on.", await ChatStateAsync(world, staff));
    }

    [Theory]
    [InlineData("1000")]
    [InlineData("150")]
    [InlineData("0")]
    public async Task AChangeOfMonthlyCharactersEndsTheHalfOfTheMonthState(string month)
    {
        var (world, staff) = await ShareRefusedAsync();
        await using var _ = world;
        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));

        await world.Hotel.ChangeAsync("monthly_characters", month);

        Assert.StartsWith("Hotel texts: on.", await TextsLineAsync(world, staff));
    }

    [Theory]
    [InlineData("daily_characters", "5000")]
    [InlineData("ui_daily_characters", "1000")]
    [InlineData("timeout_ms", "4000")]
    public async Task AChangeOfAnotherSettingKeepsTheHalfOfTheMonthState(string setting, string value)
    {
        var (world, staff) = await ShareRefusedAsync();
        await using var _ = world;

        await world.Hotel.ChangeAsync(setting, value);

        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task TheModeAndTheWholeMonthComeBeforeTheHalfOfTheMonth()
    {
        var (world, staff) = await ShareRefusedAsync();
        await using var _ = world;
        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));

        await world.Hotel.ChatAsync(world.Frank, Text(110, 'z'));

        Assert.StartsWith("Hotel texts: at the limit in monthly_characters.", await TextsLineAsync(world, staff));
        await world.Hotel.ChangeAsync("mode", "Chat");
        Assert.Equal("Hotel texts: off, because of the mode.", await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task APauseComesBeforeTheHalfOfTheMonthWhichShowsAgainAfterIt()
    {
        var (world, staff) = await ShareRefusedAsync();
        await using var _ = world;
        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));
        world.Azure.FailWith = 401;

        await world.Hotel.ChatAsync(world.Frank, "Hello");

        Assert.StartsWith("Hotel texts: paused until ", await TextsLineAsync(world, staff));
        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));
        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task TheHalfOfTheMonthComesBeforeTheDailyLimitOfHotelTexts()
    {
        await using var world = await StartAsync([Text(90), Text(20, 'b'), Text(70, 'c')], ("monthly_characters", "200"), ("ui_daily_characters", "150"));
        var staff = await world.Hotel.StaffAsync();
        Assert.Equal([Translated(Text(90))], await AsksAsync(world, world.Hans, Text(90)));
        Assert.Equal([null], await AsksAsync(world, world.Hans, Text(20, 'b')));
        Assert.Equal([null], await AsksAsync(world, world.Hans, Text(70, 'c')));

        Assert.StartsWith(MonthShare, await TextsLineAsync(world, staff));

        await world.Hotel.ChangeAsync("monthly_characters", "1000");
        Assert.StartsWith(UiLimit, await TextsLineAsync(world, staff));
    }

    [Theory]
    [InlineData(null, "limit 950000")]
    [InlineData("200", "limit 100")]
    [InlineData("201", "limit 100")]
    [InlineData("0", "no limit")]
    public async Task TheStatusShowsTheHotelTextsOfTheMonthWithHalfOfTheMonthAsTheirLimit(string? month, string limit)
    {
        await using var world = await StartAsync([Text(40)], month == null ? [] : [("monthly_characters", month)]);
        var staff = await world.Hotel.StaffAsync();
        await world.Hotel.ChatAsync(world.Frank, "Hello");

        Assert.Equal([Translated(Text(40))], await AsksAsync(world, world.Hans, Text(40)));

        Assert.EndsWith($" Characters on 2026-12-07: 40 (no limit). In 2026-12: 40 ({limit}).", await TextsLineAsync(world, staff));
    }

    [Fact]
    public async Task TheStatusAddsUpTheHotelTextsOfTheDaysOfTheMonth()
    {
        var (first, second) = (Text(40), Text(30, 'b'));
        await using var world = await StartAtAsync(BeforeMidnight(7), [first, second]);
        var staff = await world.Hotel.StaffAsync();
        await AsksAsync(world, world.Hans, first);

        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(11));
        await AsksAsync(world, world.Hans, second);

        Assert.EndsWith(" Characters on 2026-12-08: 30 (no limit). In 2026-12: 70 (limit 950000).", await TextsLineAsync(world, staff));
    }
}
