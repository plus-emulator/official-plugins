using System.Diagnostics;
using System.Text.Json;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

public sealed class TextAskTests
{
    private const string Door = "Open the door";
    private const string Window = "Close the window";
    private const string Lamp = "Light the lamp";

    private sealed record World(FakeAzure Azure, TextServer Files, FakeHotel Hotel) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Hotel.DisposeAsync();
            await Files.DisposeAsync();
            await Azure.DisposeAsync();
        }
    }

    private static Task<World> StartAsync(params (string Name, string Value)[] settings) => StartAsync([Door, Window, Lamp], settings);

    private static async Task<World> StartAsync(string[] known, params (string Name, string Value)[] settings)
    {
        var (azure, files) = (new FakeAzure(), new TextServer());

        return new World(azure, files, await TextHotels.StartAsync(azure, files.Texts("/texts.json", known), settings));
    }

    [Fact]
    public async Task AKnownTextWithoutASavedRowGoesToAzureAndTheAnswerIsSavedAndSent()
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, Door);

        Assert.Equal(["[de] Open the door"], answers);
        Assert.Equal("de", Assert.Single(hans.Messages.OfType<TextsMessage>()).Language);
        Assert.Equal([Door], world.Azure.SentTexts());
        Assert.Equal("[de] Open the door", await world.Hotel.SavedAsync("de", Door));
    }

    [Fact]
    public async Task ModeUiTranslatesHotelTexts()
    {
        await using var world = await StartAsync(("mode", "Ui"));
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
    }

    [Fact]
    public async Task ASavedRowIsAnsweredWithoutACallAndAnEmptyOneMeansNoTranslation()
    {
        await using var world = await StartAsync();
        await world.Hotel.SaveAsync("de", Door, "Gespeichert");
        await world.Hotel.SaveAsync("de", Window, "");
        await world.Hotel.SaveAsync("it", Lamp, "Salvato");
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, Door, Window);

        Assert.Equal(["Gespeichert", ""], answers);
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.Equal(["[de] Light the lamp"], await world.Hotel.TranslateTextsAsync(hans, Lamp));
    }

    [Fact]
    public async Task AnUnknownHashIsAnsweredEmptyWithoutACallOrARow()
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, "Not a text of the hotel");

        Assert.Equal([""], answers);
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.Equal(0, await world.Hotel.Storage.Table<TextRow>().CountAsync());
    }

    [Theory]
    [InlineData("Off")]
    [InlineData("Chat")]
    public async Task ModeOffAndChatAnswerNothing(string mode)
    {
        await using var world = await StartAsync(("mode", mode));
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        await world.Hotel.SaveAsync("de", Window, "Gespeichert");

        await world.Hotel.AskAsync(hans, Door, Window, "Not a text of the hotel");
        await world.Hotel.SettleTextsAsync();

        Assert.Empty(hans.TextAnswers());
        Assert.Empty(world.Azure.TranslateCalls);

        await world.Hotel.ChangeAsync("mode", "Ui");
        await world.Hotel.SettleTextsAsync();
        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
    }

    [Fact]
    public async Task APlayerWhoReadsTheHotelLanguageGetsNoAnswer()
    {
        await using var world = await StartAsync();
        var frank = await world.Hotel.JoinAsync("Frank", "en");
        var newcomer = await world.Hotel.JoinAsync("Newcomer");
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        await world.Hotel.AskAsync(frank, Door, "Not a text of the hotel");
        await world.Hotel.AskAsync(newcomer, Window);
        await world.Hotel.SettleTextsAsync();

        Assert.Empty(frank.TextAnswers());
        Assert.Empty(newcomer.TextAnswers());
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
    }

    [Fact]
    public async Task WithoutAKeyNothingIsAnswered()
    {
        await using var world = await StartAsync(("azure_key", ""));
        await world.Hotel.SaveAsync("de", Window, "Gespeichert");
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        await world.Hotel.AskAsync(hans, Door, Window, "Not a text of the hotel");
        await world.Hotel.SettleTextsAsync();

        Assert.Empty(hans.TextAnswers());
        Assert.Empty(world.Azure.TranslateCalls);

        await world.Hotel.ChangeAsync("azure_key", FakeAzure.Key);
        await world.Hotel.SettleTextsAsync();
        Assert.Equal(["[de] Open the door", "Gespeichert", ""], await world.Hotel.TranslateTextsAsync(hans, Door, Window, "Not a text of the hotel"));
    }

    private static string[] UnknownHashes(int count, int from = 0) => Enumerable.Range(from, count).Select(number => HashOf($"unknown {number}")).ToArray();

    [Fact]
    public async Task AnAskWithMoreThan300HashesIsDroppedAsAWhole()
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        await world.Hotel.AskHashesAsync(hans, [HashOf(Door), .. UnknownHashes(300)]);
        await world.Hotel.SettleTextsAsync();

        Assert.Empty(hans.TextAnswers());
        Assert.Empty(world.Azure.TranslateCalls);

        await world.Hotel.AskHashesAsync(hans, [HashOf(Door), .. UnknownHashes(299)]);
        await world.Hotel.SettleTextsAsync();
        Assert.Equal(300, hans.TextAnswers().Count);
    }

    [Theory]
    [InlineData("upper case")]
    [InlineData("too short")]
    [InlineData("too long")]
    [InlineData("not hex")]
    [InlineData("empty")]
    [InlineData("space")]
    [InlineData("line break")]
    [InlineData("missing")]
    public async Task AnAskWithSomethingThatIsNotAHashIsDroppedAsAWhole(string kind)
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        var hash = HashOf(Window);
        var bad = kind switch
        {
            "upper case" => hash.ToUpperInvariant(),
            "too short" => hash[..15],
            "too long" => hash + "0",
            "not hex" => "g" + hash[1..],
            "empty" => "",
            "space" => " " + hash[1..],
            "line break" => hash + "\n",
            _ => null!,
        };

        await world.Hotel.AskHashesAsync(hans, HashOf(Door), bad);
        await world.Hotel.SettleTextsAsync();

        Assert.Empty(hans.TextAnswers());
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.Empty(world.Hotel.Failures);
        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
    }

    [Fact]
    public async Task HashesAreTakenInTheirOrderUntilTheMinuteLimitOfAPlayerAndTheRestGetNothing()
    {
        await using var world = await StartAsync(("player_texts_per_minute", "2"));
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        var gina = await world.Hotel.JoinAsync("Gina", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, Door, Window, Lamp);

        Assert.Equal(["[de] Open the door", "[de] Close the window", null], answers);
        Assert.Equal([Window, Door], world.Azure.SentTexts().Order());
        Assert.Equal([null], await world.Hotel.TranslateTextsAsync(hans, Door));
        Assert.Equal(["[de] Open the door", "[de] Light the lamp"], await world.Hotel.TranslateTextsAsync(gina, Door, Lamp));
    }

    [Fact]
    public async Task TheLimitOfAPlayerCountsTheHashesTakenInTheLast60Seconds()
    {
        await using var world = await StartAsync(("player_texts_per_minute", "5"));
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        await world.Hotel.AskHashesAsync(hans, UnknownHashes(3));
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(30));
        await world.Hotel.AskHashesAsync(hans, UnknownHashes(4, 3));
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(31));

        await world.Hotel.AskHashesAsync(hans, UnknownHashes(5, 7));
        await world.Hotel.SettleTextsAsync();

        string[] taken = [.. UnknownHashes(5), .. UnknownHashes(3, 7)];
        Assert.Equal(taken.Order(), hans.TextAnswers().Select(answer => answer.Hash).Order());
    }

    [Theory]
    [InlineData(null, 600)]
    [InlineData("0", 900)]
    public async Task APlayerGets600HashesAMinuteByDefaultAndAllOfThemWhenTheLimitIsOff(string? limit, int answered)
    {
        await using var world = await StartAsync(limit == null ? [] : [("player_texts_per_minute", limit)]);
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        for (var ask = 0; ask < 3; ask++) {
            await world.Hotel.AskHashesAsync(hans, UnknownHashes(300, ask * 300));
        }

        await world.Hotel.SettleTextsAsync();

        Assert.Equal(answered, hans.TextAnswers().Count);
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        Assert.Equal([""], await world.Hotel.TranslateTextsAsync(hans, "unknown after a minute"));
    }

    [Fact]
    public async Task TwoPlayersWhoAskWhileTheCallRunsShareItAndLaterAsksNeedNone()
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        var gina = await world.Hotel.JoinAsync("Gina", "de");
        world.Azure.HoldOnly = call => call.IsHtml;
        world.Azure.Hold();

        await world.Hotel.AskAsync(hans, Door);
        await world.Hotel.FlushTextsAsync(world.Azure, 1);
        await world.Hotel.AskAsync(gina, Door);
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        world.Azure.Release();
        await world.Hotel.SettleTextsAsync();

        Assert.Equal("[de] Open the door", Assert.Single(hans.TextAnswers()).Text);
        Assert.Equal("[de] Open the door", Assert.Single(gina.TextAnswers()).Text);
        Assert.Single(world.Azure.TextCalls());

        var kurt = await world.Hotel.JoinAsync("Kurt", "de");
        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(kurt, Door));
        Assert.Single(world.Azure.TextCalls());
    }

    [Fact]
    public async Task AHashThatIsTwiceInAnAskGoesToAzureOnce()
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, Door, Door);

        Assert.Equal(["[de] Open the door", "[de] Open the door"], answers);
        Assert.Equal([Door], world.Azure.SentTexts());
    }

    [Theory]
    [InlineData("picks another language")]
    [InlineData("picks the hotel language")]
    [InlineData("logs out")]
    public async Task AnAnswerGoesOnlyToAPlayerWhoStillHasTheLanguageAndIsSavedAnyway(string then)
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        world.Azure.HoldOnly = call => call.IsHtml;
        world.Azure.Hold();
        await world.Hotel.AskAsync(hans, Door);
        await world.Hotel.FlushTextsAsync(world.Azure, 1);

        if (then == "logs out") {
            await world.Hotel.LogoutAsync(hans);
        }
        else {
            await world.Hotel.SendFromClientAsync(hans, new PickMessage(then == "picks another language" ? "it" : "en", true));
        }

        world.Azure.Release();
        await world.Hotel.SettleTextsAsync();

        Assert.Empty(hans.TextAnswers());
        Assert.Equal("[de] Open the door", await world.Hotel.SavedAsync("de", Door));
        Assert.Empty(world.Hotel.Failures);
    }

    private static int Bytes(TextsMessage message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }).Length;

    [Fact]
    public async Task ALargeAnswerFromSavedRowsIsSplitIntoMessagesBelow48000Bytes()
    {
        // Together the rows are more than storage gives in one query.
        var texts = Numbered(300, 20);
        await using var world = await StartAsync(texts);

        foreach (var text in texts) {
            await world.Hotel.SaveAsync("de", text, text + new string('ж', 3000));
        }

        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, texts);

        Assert.Equal(texts.Select(text => text + new string('ж', 3000)), answers);
        Assert.All(hans.Messages.OfType<TextsMessage>(), message => Assert.InRange(Bytes(message), 1, 47_999));
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.Empty(world.Hotel.Failures);
    }

    [Fact]
    public async Task ALargeAnswerFromAzureIsSplitIntoMessagesBelow48000Bytes()
    {
        var texts = Numbered(20, 450);
        await using var world = await StartAsync(texts);
        world.Azure.Answer = (sent, _) => sent[..9] + new string('ж', 2000);
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, texts);

        Assert.Equal(texts.Select(text => text[..9] + new string('ж', 2000)), answers);
        Assert.All(hans.Messages.OfType<TextsMessage>(), message => Assert.InRange(Bytes(message), 1, 47_999));
        Assert.Empty(world.Hotel.Failures);
    }

    [Fact]
    public async Task With100000KnownTextsAnAskFor300SavedOnesNeedsNoCall()
    {
        var texts = Numbered(100_000, 20);
        var clock = Stopwatch.StartNew();
        await using var world = await StartAsync(texts);
        var asked = texts.Where((_, index) => index % 333 == 0).Take(300).ToArray();

        foreach (var text in asked) {
            await world.Hotel.SaveAsync("de", text, $"Saved {text}");
        }

        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, asked);

        Assert.Equal(asked.Select(text => $"Saved {text}"), answers);
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(90), $"It took {clock.Elapsed}.");
    }
}
