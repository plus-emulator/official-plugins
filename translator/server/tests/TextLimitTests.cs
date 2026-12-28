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
    [InlineData("daily_characters")]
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

    [Theory]
    [InlineData("monthly_characters")]
    [InlineData("daily_characters")]
    public async Task AHotelTextCallThatDoesNotFitDoesNotMakeTheDayOrMonthLimitReached(string setting)
    {
        await using var world = await StartAsync([Text(150), Text(20, 'b')], (setting, "100"));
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
    public async Task HotelTextsGet30000CharactersADayByDefaultAndAgainOnTheNextDay()
    {
        var large = Numbered(7, 4000);
        var (rest, more) = (Text(2000), Text(10, 'b'));
        var (azure, files) = (new FakeAzure(), new TextServer());
        var beforeMidnight = new DateTimeOffset(2026, 12, 7, 23, 50, 0, TimeSpan.Zero);
        var hotel = await Hotels.StartAsync(azure, beforeMidnight, ("mode", "Both"), ("characters_per_minute", "0"),
            ("text_files", files.Texts("/texts.json", [.. large, rest, more])));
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
        await using var world = await StartAsync(texts, ("characters_per_minute", "0"), ("ui_daily_characters", "0"));

        var answers = await world.Hotel.TranslateTextsAsync(world.Hans, texts);

        Assert.Equal(texts.Select(text => $"[de] {text}"), answers);
    }

    [Fact]
    public async Task TheCountOfHotelTextsOfTheDayIsStillThereAfterARestart()
    {
        await using var world = await StartAsync<PluginWithUsedTextDay>([Text(5), Text(20, 'b')]);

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
        await using var world = await StartAsync([Text(20)], ("characters_per_minute", "30"));

        if (chatFirst) {
            await world.Hotel.ChatAsync(world.Frank, Text(20, 'z'));
            Assert.Equal([null], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20)));
            Assert.Empty(world.Azure.TextCalls());
        }
        else {
            Assert.Equal([$"[de] {Text(20)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20)));
            await world.Hotel.ChatAsync(world.Frank, Text(20, 'z'));
            Assert.Empty(world.Hans.Lines());
        }

        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        Assert.Equal([$"[de] {Text(20)}"], await world.Hotel.TranslateTextsAsync(world.Hans, Text(20)));
    }
}
