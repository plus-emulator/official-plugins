using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>The line in which hotel texts wait for room in the minute.</summary>
public sealed class TextQueueTests
{
    private const string PlayerDayLimit = "player_text_characters_per_day";
    private const string TextDayLimit = "ui_daily_characters";

    /// <summary>A limit of a minute of which hotel texts get 50 characters.</summary>
    private static readonly (string Name, string Value) Minute100 = ("characters_per_minute", "100");

    private sealed record World(FakeAzure Azure, TextServer Files, FakeHotel Hotel, FakePlayer Frank, FakePlayer Hans) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Hotel.DisposeAsync();
            await Files.DisposeAsync();
            await Azure.DisposeAsync();
        }

        /// <summary>A player outside the room of the chat, so that a line still goes to one language only.</summary>
        public Task<FakePlayer> ElsewhereAsync(string name, string language = "de") => Hotel.JoinAsync(name, language, room: Hotels.Garden);

        /// <summary>A line of Frank that Hans hears, so that its characters count in the limit of the minute.</summary>
        public async Task ChatTakesAsync(int characters, char letter = 'z')
        {
            var before = Hans.Lines().Count;
            await Hotel.ChatAsync(Frank, Letters(letter, characters));
            Assert.Equal(before + 1, Hans.Lines().Count);
        }
    }

    private static async Task<World> StartAsync(string[] known, params (string Name, string Value)[] settings)
    {
        var (azure, files) = (new FakeAzure(), new TextServer());
        var hotel = await TextHotels.StartAsync(azure, files.Texts("/texts.json", known), settings);

        return new World(azure, files, hotel, await hotel.JoinAsync("Frank", "en"), await hotel.JoinAsync("Hans", "de"));
    }

    private static string Translated(string text) => $"[de] {text}";

    private static IEnumerable<string> Answers(FakePlayer player) => player.TextAnswers().Select(answer => answer.Text).Order();

    [Fact]
    public async Task AnAskThatPassesTheDayOfThePlayerWithTheWaitingTextsIsNotPutInTheLine()
    {
        var (first, second, over, rest) = (Letters('a', 40), Letters('b', 40), Letters('c', 21), Letters('d', 20));
        await using var world = await StartAsync([first, second, over, rest], Minute100, (PlayerDayLimit, "100"));
        await world.ChatTakesAsync(100);

        await world.Hotel.AskAsync(world.Hans, first, second, over, rest);
        await world.Hotel.ChangeAsync(PlayerDayLimit, "1000");
        await world.Hotel.PassMinutesAsync(5);

        Assert.Equal([first, second, rest], world.Azure.SentTexts().Order());
        Assert.Equal([Translated(first), Translated(second), Translated(rest)], Answers(world.Hans));
        Assert.Equal([Translated(over)], await world.Hotel.TranslateTextsAsync(world.Hans, over));
    }

    [Fact]
    public async Task TheCharactersThatAPlayerUsedTodayCountWithTheTextsThatWait()
    {
        var (used, waits, over, rest) = (Letters('a', 40), Letters('b', 40), Letters('c', 21), Letters('d', 20));
        await using var world = await StartAsync([used, waits, over, rest], Minute100, (PlayerDayLimit, "100"));
        Assert.Equal([Translated(used)], await world.Hotel.TranslateTextsAsync(world.Hans, used));
        await world.ChatTakesAsync(60);

        await world.Hotel.AskAsync(world.Hans, waits, over, rest);
        await world.Hotel.ChangeAsync(PlayerDayLimit, "1000");
        await world.Hotel.PassMinutesAsync(5);

        Assert.Equal([used, waits, rest], world.Azure.SentTexts().Order());
    }

    [Fact]
    public async Task ATextThatAnotherPlayerWaitsForCostsNothingOfTheDayOfTheSecondAsker()
    {
        var (shared, one, two) = (Letters('a', 40), Letters('b', 50), Letters('c', 50));
        await using var world = await StartAsync([shared, one, two], Minute100, (PlayerDayLimit, "100"));
        var gina = await world.ElsewhereAsync("Gina");
        await world.ChatTakesAsync(100);

        await world.Hotel.AskAsync(world.Hans, shared);
        await world.Hotel.AskAsync(gina, shared, one, two);
        await world.Hotel.PassMinutesAsync(5);

        Assert.Equal([shared, one, two], world.Azure.SentTexts().Order());
        Assert.Equal([Translated(shared), Translated(one), Translated(two)], Answers(gina));
    }

    [Fact]
    public async Task APlayerWhoseTextsFillTheirDayCanStillJoinATextThatWaits()
    {
        var (one, two, other) = (Letters('a', 50), Letters('b', 50), Letters('c', 40));
        await using var world = await StartAsync([one, two, other], Minute100, (PlayerDayLimit, "100"));
        var gina = await world.ElsewhereAsync("Gina");
        await world.ChatTakesAsync(100);
        await world.Hotel.AskAsync(world.Hans, one, two);
        await world.Hotel.AskAsync(gina, other);

        await world.Hotel.AskAsync(world.Hans, other);
        await world.Hotel.PassMinutesAsync(5);

        Assert.Equal([Translated(one), Translated(two), Translated(other)], Answers(world.Hans));
        Assert.Equal([Translated(other)], Answers(gina));
    }

    [Fact]
    public async Task ATextThatDoesNotFitInTheDayOfHotelTextsWithTheWaitingTextsIsNotPutInTheLine()
    {
        var (used, waits, over, rest) = (Letters('a', 40), Letters('b', 40), Letters('c', 21), Letters('d', 20));
        await using var world = await StartAsync([used, waits, over, rest], Minute100, (TextDayLimit, "100"));
        var gina = await world.ElsewhereAsync("Gina");
        var luca = await world.ElsewhereAsync("Luca", "it");
        Assert.Equal([Translated(used)], await world.Hotel.TranslateTextsAsync(world.Hans, used));
        await world.ChatTakesAsync(60);

        await world.Hotel.AskAsync(world.Hans, waits);
        await world.Hotel.AskAsync(gina, over);
        await world.Hotel.AskAsync(luca, rest);
        await world.Hotel.ChangeAsync(TextDayLimit, "1000");
        await world.Hotel.PassMinutesAsync(5);

        Assert.Equal([used, waits, rest], world.Azure.SentTexts().Order());
        Assert.Empty(gina.TextAnswers());
        Assert.Equal([$"[it] {rest}"], Answers(luca));
        Assert.Equal([Translated(over)], await world.Hotel.TranslateTextsAsync(gina, over));
    }

    [Fact]
    public async Task ManyPlayersPutNoMoreInTheLineThanTheDayOfHotelTextsHolds()
    {
        var texts = Numbered(20, 10);
        await using var world = await StartAsync(texts, Minute100, (TextDayLimit, "100"));
        var players = new List<FakePlayer>();

        for (var i = 0; i < texts.Length; i++) {
            players.Add(await world.ElsewhereAsync($"Player{i}"));
        }

        await world.ChatTakesAsync(100);

        foreach (var (player, text) in players.Zip(texts)) {
            await world.Hotel.AskAsync(player, text);
        }

        await world.Hotel.ChangeAsync(TextDayLimit, "1000");
        await world.Hotel.PassMinutesAsync(8);

        Assert.Equal(texts[..10], world.Azure.SentTexts().Order());
        Assert.Equal(texts[..10].Select(Translated), players.SelectMany(player => player.TextAnswers()).Select(answer => answer.Text));
    }

    private static async Task AskInPartsAsync(World world, FakePlayer player, string[] texts)
    {
        foreach (var part in texts.Chunk(300)) {
            await world.Hotel.AskAsync(player, part);
        }
    }

    [Fact]
    public async Task TheLineHoldsAtMost5000TextsAlsoWhenEveryLimitIsOff()
    {
        var texts = Numbered(5100, 20);
        var (fit, over) = (texts[..5000], texts[5000..]);
        (string, string)[] off =
        [
            ("monthly_characters", "0"), ("daily_characters", "0"), ("characters_per_minute", "0"), ("player_characters_per_minute", "0"),
            (TextDayLimit, "0"), (PlayerDayLimit, "0"), ("player_texts_per_minute", "0"),
        ];
        await using var world = await StartAsync(texts, off);
        var gina = await world.ElsewhereAsync("Gina");
        var kurt = await world.ElsewhereAsync("Kurt");

        // Nothing goes out before the clock moves, so every text of these asks waits.
        await AskInPartsAsync(world, world.Hans, fit[..4999]);
        await world.Hotel.AskAsync(world.Hans, fit[4999]);
        await AskInPartsAsync(world, gina, over);
        await world.Hotel.AskAsync(kurt, fit[0]);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(fit, world.Azure.SentTexts().Order());
        Assert.Equal(fit.Select(Translated), Answers(world.Hans));
        Assert.Equal([Translated(fit[0])], Answers(kurt));
        Assert.Empty(gina.TextAnswers());

        await AskInPartsAsync(world, gina, over);
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(over.Select(Translated), Answers(gina));
    }

    [Theory]
    [InlineData(PlayerDayLimit)]
    [InlineData(TextDayLimit)]
    public async Task ATextThatWentOutNoLongerCountsAsWaiting(string limit)
    {
        var (one, two, rest) = (Letters('a', 40), Letters('b', 40), Letters('c', 20));
        await using var world = await StartAsync([one, two, rest], Minute100, (limit, "100"));
        await world.ChatTakesAsync(100);
        await world.Hotel.AskAsync(world.Hans, one, two);
        await world.Hotel.PassMinutesAsync(3);
        Assert.Equal([one, two], world.Azure.SentTexts().Order());

        Assert.Equal([Translated(rest)], await world.Hotel.TranslateTextsAsync(world.Hans, rest));
    }

    [Theory]
    [InlineData(PlayerDayLimit)]
    [InlineData(TextDayLimit)]
    public async Task ATextWhoseCallStillRunsIsNotCountedTwice(string limit)
    {
        var (running, next) = (Letters('a', 40), Letters('b', 60));
        await using var world = await StartAsync([running, next], (limit, "100"));
        world.Azure.HoldOnly = call => call.IsHtml;
        world.Azure.Hold();
        await world.Hotel.AskAsync(world.Hans, running);
        await world.Hotel.FlushTextsAsync(world.Azure, 1);

        await world.Hotel.AskAsync(world.Hans, next);
        world.Azure.Release();
        await world.Hotel.SettleTextsAsync();

        Assert.Equal([Translated(running), Translated(next)], Answers(world.Hans));
    }

    [Theory]
    [InlineData(PlayerDayLimit)]
    [InlineData(TextDayLimit)]
    public async Task ATextThatLeavesTheLineWithoutGoingToAzureNoLongerCounts(string limit)
    {
        var (one, two, three, four) = (Letters('a', 40), Letters('b', 40), Letters('c', 50), Letters('d', 50));
        await using var world = await StartAsync([one, two, three, four], Minute100, (limit, "100"));
        await world.ChatTakesAsync(100);
        await world.Hotel.AskAsync(world.Hans, one, two);
        await world.Hotel.ChangeAsync("mode", "Chat");
        await world.Hotel.PassMinutesAsync(2);
        await world.Hotel.ChangeAsync("mode", "Both");
        await world.Hotel.SettleTextsAsync();
        Assert.Empty(world.Azure.TextCalls());

        await world.Hotel.AskAsync(world.Hans, three, four);
        await world.Hotel.PassMinutesAsync(3);

        Assert.Equal([three, four], world.Azure.SentTexts().Order());
    }

    [Theory]
    [InlineData("chat")]
    [InlineData("hotel texts")]
    public async Task ASmallerTextGoesOutWhileALargerOneBeforeItWaitsForRoom(string usedBy)
    {
        var (before, large, small) = (Letters('a', 30), Letters('b', 40), Letters('c', 10));
        await using var world = await StartAsync([before, large, small], Minute100);

        // Either way, 20 characters are left for hotel texts in this minute.
        if (usedBy == "chat") {
            await world.ChatTakesAsync(80);
        }
        else {
            Assert.Equal([Translated(before)], await world.Hotel.TranslateTextsAsync(world.Hans, before));
        }

        Assert.Equal([null, Translated(small)], await world.Hotel.TranslateTextsAsync(world.Hans, large, small));

        await world.Hotel.PassMinutesAsync(1);

        Assert.Equal(Translated(large), world.Hans.TextAnswers().Last().Text);
        Assert.Single(world.Azure.SentTexts(), large);
    }

    [Fact]
    public async Task ATextThatDoesNotFitBesideTheChatDoesNotStopTheTextsBehindIt()
    {
        var large = Letters('a', 95);
        string[] small = [Letters('b', 5), Letters('c', 5), Letters('d', 5)];
        // Hotel texts get 100 of the 200 characters of a minute. Chat leaves at most 80 of them.
        await using var world = await StartAsync([large, .. small], ("characters_per_minute", "200"));
        await world.ChatTakesAsync(60, 'u');
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(20));
        await world.ChatTakesAsync(60, 'v');
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(20));
        await world.ChatTakesAsync(60, 'w');
        await world.Hotel.AskAsync(world.Hans, large);
        var later = "xyz";

        for (var i = 0; i < small.Length; i++) {
            Assert.Equal([Translated(small[i])], await world.Hotel.TranslateTextsAsync(world.Hans, small[i]));

            // The oldest line leaves the minute, and the next one takes its place.
            await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(19));
            await world.ChatTakesAsync(60, later[i]);
        }

        Assert.Equal(small, world.Azure.SentTexts());

        await world.Hotel.PassMinutesAsync(2);

        Assert.Equal([.. small, large], world.Azure.SentTexts());
        Assert.Equal(Translated(large), world.Hans.TextAnswers().Last().Text);
    }

    [Fact]
    public async Task AWaitingTextThatFitsGoesBeforeSmallerOnesThatCameAfterIt()
    {
        var (large, small, tiny) = (Letters('a', 40), Letters('b', 30), Letters('c', 15));
        await using var world = await StartAsync([large, small, tiny], Minute100);
        await world.ChatTakesAsync(100);
        await world.Hotel.AskAsync(world.Hans, large, small, tiny);

        await world.Hotel.PassMinutesAsync(3);

        Assert.Equal([large, $"{small} {tiny}"], world.Azure.TextCalls().Select(call => string.Join(' ', call.Texts.Order())));
    }
}
