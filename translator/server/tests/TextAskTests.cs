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

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public async Task EveryAnswerNamesTheHotelLanguageThatItCameFrom(string hotelLanguage)
    {
        await using var world = await StartAsync(("hotel_language", hotelLanguage));
        await world.Hotel.Storage.Table<TextRow>().UpsertAsync(new TextRow { Id = RowIdOf("de", Door, hotelLanguage), Text = "Öffne die Tür" });
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        // A saved translation and a text that the hotel does not have.
        await world.Hotel.TranslateTextsAsync(hans, Door, "Not a text of the hotel");
        // A translation from Azure.
        await world.Hotel.TranslateTextsAsync(hans, Window);

        var messages = hans.Messages.OfType<TextsMessage>().ToList();
        Assert.Equal(2, messages.Count);
        Assert.All(messages, message => Assert.Equal((hotelLanguage, "de"), (message.HotelLanguage, message.Language)));
    }

    [Fact]
    public async Task AnAnswerFromAHotelLanguageThatIsNotTheCurrentOneIsSavedAndNotSent()
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        world.Azure.HoldOnly = call => call.IsHtml;
        world.Azure.Hold();
        await world.Hotel.AskAsync(hans, Door);
        await world.Hotel.FlushTextsAsync(world.Azure, 1);

        await world.Hotel.ChangeAsync("hotel_language", "fr");
        world.Azure.Release();
        await world.Hotel.SettleTextsAsync();

        Assert.Empty(hans.TextAnswers());
        Assert.Equal("[de] Open the door", await world.Hotel.SavedAsync("de", Door));
        Assert.Null(await world.Hotel.SavedAsync("de", Door, "fr"));

        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
        Assert.Equal("fr", hans.Messages.OfType<TextsMessage>().Last().HotelLanguage);
        Assert.Equal(2, world.Azure.TextCalls().Count);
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
    [InlineData(null, 3000)]
    [InlineData("0", 3300)]
    public async Task APlayerGets3000HashesAMinuteByDefaultAndAllOfThemWhenTheLimitIsOff(string? limit, int answered)
    {
        await using var world = await StartAsync(limit == null ? [] : [("player_texts_per_minute", limit)]);
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        for (var ask = 0; ask < 11; ask++) {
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
        // Together the rows are more than storage gives in one query. Each translation is within the rules for its text.
        var texts = Numbered(300, 600);
        await using var world = await StartAsync(texts);

        foreach (var text in texts) {
            await world.Hotel.SaveAsync("de", text, text + new string('ж', 2400));
        }

        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var answers = await world.Hotel.TranslateTextsAsync(hans, texts);

        Assert.Equal(texts.Select(text => text + new string('ж', 2400)), answers);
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

    [Theory]
    [InlineData("en", "de", "en>de")]
    [InlineData("en", "zh-Hans", "en>zh-hans")]
    [InlineData("zh-Hans", "de", "zh-hans>de")]
    public async Task ASavedTranslationHasTheLanguageItCameFromInItsId(string hotelLanguage, string language, string pair)
    {
        await using var world = await StartAsync(("languages", "en,de,zh-Hans"), ("hotel_language", hotelLanguage));
        var hans = await world.Hotel.JoinAsync("Hans", language);

        await world.Hotel.TranslateTextsAsync(hans, Door);

        var row = await world.Hotel.Storage.Table<TextRow>().GetAsync($"{pair}:{HashOf(Door)}");
        Assert.Equal($"[{language}] {Door}", row?.Text);
        Assert.Equal(1, await world.Hotel.Storage.Table<TextRow>().CountAsync());
    }

    [Fact]
    public async Task AfterAChangeOfTheHotelLanguageATextIsTranslatedAgainFromTheNewLanguage()
    {
        await using var world = await StartAsync();
        var hans = await world.Hotel.JoinAsync("Hans", "de");
        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
        world.Azure.Answer = (_, _) => "Aus dem Niederlaendischen";

        await world.Hotel.ChangeAsync("hotel_language", "nl");
        await world.Hotel.SettleTextsAsync();

        Assert.Equal(["Aus dem Niederlaendischen"], await world.Hotel.TranslateTextsAsync(hans, Door));
        Assert.Equal(["en", "nl"], world.Azure.TextCalls().Select(call => call.Query["from"]));

        // The translation from the old language is still there for it.
        await world.Hotel.ChangeAsync("hotel_language", "en");
        await world.Hotel.SettleTextsAsync();
        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
        Assert.Equal(2, world.Azure.TextCalls().Count);
    }

    [Fact]
    public async Task ARowWithoutTheSourceLanguageInItsIdIsNotUsed()
    {
        await using var world = await StartAsync();
        await world.Hotel.Storage.Table<TextRow>().UpsertAsync(new TextRow { Id = $"de:{HashOf(Door)}", Text = "Alt" });
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        Assert.Equal(["[de] Open the door"], await world.Hotel.TranslateTextsAsync(hans, Door));
    }

    /// <summary>Asks twice for a text with a saved translation and returns both answers.</summary>
    private static async Task<List<string?>> SavedAnswersAsync(string source, string saved)
    {
        await using var world = await StartAsync([source]);
        await world.Hotel.SaveAsync("de", source, saved);
        var hans = await world.Hotel.JoinAsync("Hans", "de");

        var first = await world.Hotel.TranslateTextsAsync(hans, source);
        var again = await world.Hotel.TranslateTextsAsync(hans, source);

        Assert.Empty(world.Azure.TranslateCalls);

        return [.. first, .. again];
    }

    public static TheoryData<string, string> BrokenRows => new()
    {
        { "Hello", "<script>x</script>" },
        { "Hello", "Hallo <script" },
        { "Hello", "http://evil.example" },
        { "Hello", "/close" },
        { "Hello", "${x} Hallo" },
        { "Hello", "Hallo %evil%" },
        { "Hello", "Hallo {name}" },
        { "Hello", "Hal\nlo" },
        { "Hello", "   " },
        { "Hello", "\u200B" },
        { "Hello", "Hal\u001Blo" },
        { "Hello", new string('b', 66) },
        { "Hello %name%", "Hallo" },
        { "Ban: {reason}", "Bann: {grund}" },
        { "Ban: {reason}", "Bann" },
        { "<b>Hi</b>", "<i>Hallo</i>" },
        { "Hello world", "Hallo &#1 Welt" },
        { "Hello world", "Hallo &#x7f Welt" },
        { "Hello world", "Hallo &#x202e; Welt" },
        { "Hello world", "Hallo &#0 Welt" },
        { "<b>Hello world</b>", "<b>Hallo &#x202e; Welt</b>" },
        { "Hello&#33; world", "Hallo&#33; Welt &#1" },
    };

    [Theory]
    [MemberData(nameof(BrokenRows))]
    public async Task ASavedTranslationThatBreaksARuleIsSentAsNoTranslationAndNotAskedAgain(string source, string saved) =>
        Assert.Equal(["", ""], await SavedAnswersAsync(source, saved));

    public static TheoryData<string, string> GoodRows => new()
    {
        { "Hello", "Hallo" },
        { "Hello", new string('b', 65) },
        { "Hello %name%", "Hallo %name%" },
        { "%a% and %b%", "%b% und %a%" },
        { "Tom & Jerry", "Tom & \"Jerry\" 'x' >" },
        { "A & B", "A &lt; B" },
        { "a < b", "b > a" },
        { "<b>Tom &amp; Jerry</b> run", "<b>Tom &amp; Jerri</b> rennt" },
        { "Read <a href=\"event:help\">the help</a> now", "Lies <a href=\"event:help\">die Hilfe</a> jetzt" },
        { "<a href=\"event:shop/%id%\">Buy %item% & go</a>", "<a href=\"event:shop/%id%\">Kaufe %item% & los</a>" },
        { "<span class=\"notranslate\">%name%</span> is here", "<span class=\"notranslate\">%name%</span> ist da" },
        { "One\nTwo", "Eins\nZwei" },
        { "Hello&#33; world", "Hallo&#33; Welt" },
    };

    [Theory]
    [MemberData(nameof(GoodRows))]
    public async Task ASavedTranslationThatKeepsTheRulesIsSentAsItIs(string source, string saved) =>
        Assert.Equal([saved, saved], await SavedAnswersAsync(source, saved));
}
