using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

public sealed class TextCallTests
{
    private const string Door = "Open the door";
    private const string Window = "Close the window";
    private const string Lamp = "Light the lamp";

    private static string Span(string parameter) => $"<span class=\"notranslate\">{parameter}</span>";

    private static async Task<(FakeAzure Azure, TextServer Files, FakeHotel Hotel)> StartAsync(string[] known, params (string Name, string Value)[] settings)
    {
        var (azure, files) = (new FakeAzure(), new TextServer());

        return (azure, files, await TextHotels.StartAsync(azure, files.Texts("/texts.json", known), settings));
    }

    [Fact]
    public async Task TheCallNamesBothLanguagesAsksForHtmlAndHasOneElementForEachText()
    {
        var (azure, files, hotel) = await StartAsync([Door, Window], ("languages", "en,de,nl"), ("hotel_language", "nl"));
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.TranslateTextsAsync(hans, Door, Window);

        var call = Assert.Single(azure.TranslateCalls);
        Assert.Equal(("POST", "/translate", "3.0", "nl", "html"), (call.Method, call.Path, call.Query["api-version"], call.Query["from"], call.Query["textType"]));
        Assert.Equal(["de"], call.To);
        Assert.Equal([Window, Door], call.Texts.Order());
        Assert.Equal(FakeAzure.Key, call.Headers["Ocp-Apim-Subscription-Key"]);
    }

    [Fact]
    public async Task TextsOfSeveralPlayersGoOutInOneCallForEachLanguage()
    {
        var (azure, files, hotel) = await StartAsync([Door, Window, Lamp]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var hans = await hotel.JoinAsync("Hans", "de");
        var gina = await hotel.JoinAsync("Gina", "de");
        var luca = await hotel.JoinAsync("Luca", "it");

        await hotel.AskAsync(hans, Door);
        await hotel.AskAsync(gina, Window);
        await hotel.AskAsync(luca, Lamp);
        await hotel.SettleTextsAsync();

        Assert.Equal(2, azure.TextCalls().Count);
        Assert.Equal([Window, Door], Assert.Single(azure.TextCalls(), call => call.To[0] == "de").Texts.Order());
        Assert.Equal([Lamp], Assert.Single(azure.TextCalls(), call => call.To[0] == "it").Texts);
        Assert.Equal("[it] Light the lamp", Assert.Single(luca.TextAnswers()).Text);
    }

    private static async Task<List<AzureCall>> CallsForAsync(params string[] texts)
    {
        // The limits of a minute and of a player must not decide how the texts are split into calls.
        var (azure, files, hotel) = await StartAsync(texts, ("characters_per_minute", "0"), ("player_text_characters_per_day", "0"));
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, texts);

        Assert.Equal(texts.Select(text => $"[de] {text}"), answers);

        return azure.TextCalls();
    }

    [Theory]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(250, 3)]
    public async Task ACallHasAtMost100Texts(int count, int calls)
    {
        var made = await CallsForAsync(Numbered(count, 20));

        Assert.Equal(calls, made.Count);
        Assert.All(made, call => Assert.InRange(call.Texts.Count, 1, 100));
    }

    [Theory]
    [InlineData(1, 3000, 3000, 4000)]
    [InlineData(2, 3000, 3001, 4000)]
    [InlineData(2, 4000, 4000, 3999)]
    [InlineData(3, 4000, 4000, 4000, 4000, 4000)]
    public async Task ACallHasAtMost10000Characters(int calls, params int[] lengths)
    {
        var made = await CallsForAsync(lengths.Select((length, index) => Letters((char)('a' + index), length)).ToArray());

        Assert.Equal(calls, made.Count);
        Assert.All(made, call => Assert.InRange(Characters(call.Texts), 1, 10_000));
    }

    [Fact]
    public async Task AnEmojiCountsTwiceInTheSizeOfACall()
    {
        var texts = "abcd".Select(letter => letter + string.Concat(Enumerable.Repeat("\U0001F600", 1500))).ToArray();

        var made = await CallsForAsync(texts);

        Assert.Equal(2, made.Count);
        Assert.All(made, call => Assert.InRange(Characters(call.Texts), 1, 10_000));
    }

    [Fact]
    public async Task TextsFillACallInTheirOrderUntilTheNextOneDoesNotFit()
    {
        var (a, b, c, d) = (Letters('a', 4000), Letters('b', 4000), Letters('c', 4000), Letters('d', 2000));

        var made = await CallsForAsync(a, b, c, d);

        Assert.Equal([$"{a} {b}", $"{c} {d}"], made.Select(call => string.Join(' ', call.Texts.Order())).Order());
    }

    [Fact]
    public async Task ATextThatIsLargerThan10000CharactersAsSentGoesAlone()
    {
        var large = "a" + Letters('&', 2499);
        var sent = "a" + string.Concat(Enumerable.Repeat("&amp;", 2499));

        var made = await CallsForAsync(Door, large, Window);

        Assert.Equal([sent], Assert.Single(made, call => call.Texts.Contains(sent)).Texts);
        Assert.Equal([Window, Door], made.SelectMany(call => call.Texts).Where(text => text != sent).Order());
    }

    public static TheoryData<string, string> Prepared => new()
    {
        { "Hello there", "Hello there" },
        { "Tom & Jerry <3 > you", "Tom &amp; Jerry &lt;3 &gt; you" },
        { "a < b &amp; c", "a &lt; b &amp;amp; c" },
        { "\"Quoted\" and 'single'", "\"Quoted\" and 'single'" },
        { "Line one\nLine two", "Line one\nLine two" },
        { "<b>Tom & Jerry</b> run", "<b>Tom & Jerry</b> run" },
        { "%name% has %count% coins", $"{Span("%name%")} has {Span("%count%")} coins" },
        { "Hi %a.b_c-d%, 50% sure & %x%", $"Hi {Span("%a.b_c-d%")}, 50% sure &amp; {Span("%x%")}" },
        { "<a href=\"event:shop/%id%\">Buy %item% & go</a>", $"<a href=\"event:shop/%id%\">Buy {Span("%item%")} & go</a>" },
        { "You were banned: {reason}. Ends {expiryDate}.", $"You were banned: {Span("{reason}")}. Ends {Span("{expiryDate}")}." },
        { "%minutes%m ago", $"{Span("%minutes%m")} ago" },
        { "Showing %from%-%to% of %total%", $"Showing {Span("%from%-%to%")} of {Span("%total%")}" },
        { "欢迎%name%回来！", $"欢迎{Span("%name%")}回来！" },
    };

    [Theory]
    [MemberData(nameof(Prepared))]
    public async Task TheTextIsPreparedForHtmlBeforeItGoesToAzure(string source, string sent)
    {
        var (azure, files, hotel) = await StartAsync([source]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.TranslateTextsAsync(hans, source);

        Assert.Equal([sent], azure.SentTexts());
    }

    /// <summary>Asks twice for a text that Azure answers with <paramref name="answer"/>.</summary>
    private static async Task<(string? Sent, string? Saved, int Calls)> RoundTripAsync(string source, string answer)
    {
        var (azure, files, hotel) = await StartAsync([source]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        azure.Answer = (_, _) => answer;
        var hans = await hotel.JoinAsync("Hans", "de");

        var first = await hotel.TranslateTextsAsync(hans, source);
        var again = await hotel.TranslateTextsAsync(hans, source);

        Assert.Equal(first, again);
        Assert.Empty(hotel.Failures);

        return (first[0], await hotel.SavedAsync("de", source), azure.TextCalls().Count);
    }

    private const string Name = "Hello %name%";
    private const string Both = "%a% and %b%";
    private const string Twice = "%a% or %a%";
    private const string Tags = "<b>bold</b> and <i>it</i>";
    private const string Link = "Read <a href=\"event:help\">the help</a> now";
    private const string Bold = "<b>Hi</b>";

    public static TheoryData<string, string, string> Usable => new()
    {
        { "Hello", "Hallo", "Hallo" },
        { Name, $"Hallo {Span("%name%")}", "Hallo %name%" },
        { Both, $"{Span("%b%")} und {Span("%a%")}", "%b% und %a%" },
        { Twice, $"{Span("%a%")} oder {Span("%a%")}", "%a% oder %a%" },
        { "Tom & Jerry", "Tom &amp; &quot;Jerry&quot; &#39;x&#39; &gt;", "Tom & \"Jerry\" 'x' >" },
        { "A & B", "A &amp;lt; B", "A &lt; B" },
        { "<b>Tom &amp; Jerry</b> run", "<b>Tom &amp; Jerri</b> rennt", "<b>Tom &amp; Jerri</b> rennt" },
        { Tags, "<b>fett</b> und <i>es</i>", "<b>fett</b> und <i>es</i>" },
        { Link, "Lies <a href=\"event:help\">die Hilfe</a> jetzt", "Lies <a href=\"event:help\">die Hilfe</a> jetzt" },
        {
            "<a href=\"event:shop/%id%\">Buy %item% & go</a>",
            $"<a href=\"event:shop/%id%\">Kaufe {Span("%item%")} & los</a>",
            "<a href=\"event:shop/%id%\">Kaufe %item% & los</a>"
        },
        { $"Play {Span("Plus")} today", $"Spiele {Span("Plus")} heute", $"Spiele {Span("Plus")} heute" },
        { $"{Span("%name%")} is here", $"{Span(Span("%name%"))} ist da", $"{Span("%name%")} ist da" },
        { "Warning", "Warnung: Feuer", "Warnung: Feuer" },
        { Bold, "<b>Hallo</b>", "<b>Hallo</b>" },
        { "One\nTwo", "Eins\nZwei", "Eins\nZwei" },
        { "One\nTwo", "Eins Zwei", "Eins Zwei" },
        { "One\nTwo", "Ei\u202Ens\u200B\nZw\u2066ei", "Eins\nZwei" },
        // Tab, line feed and carriage return are the control characters that a translation can have.
        { "Hello", "Hal\tlo", "Hal\tlo" },
        { "Hello", "Hal&#9;lo", "Hal\tlo" },
        { "One\nTwo", "Eins\r\nZwei", "Eins\r\nZwei" },
        { "One\nTwo", "Eins\rZwei", "Eins\rZwei" },
        // A text keeps the character references that it has itself.
        { "Hello&#33; world", "Hallo&amp;#33; Welt", "Hallo&#33; Welt" },
        { "<b>Hello&#33;</b>", "<b>Hallo&#33;</b>", "<b>Hallo&#33;</b>" },
        { "Customize your horse with %productName%.", $"Passen Sie Ihr Pferd mit {Span("%productName%")}an.", "Passen Sie Ihr Pferd mit %productName% an." },
        { "Ban: {reason}", $"Bann: {Span("{reason}")}", "Bann: {reason}" },
        { "Next sanction: %hours%h mute.", $"Nächste Sanktion: {Span("%hours%h")}stumm.", "Nächste Sanktion: %hours%h stumm." },
        { "Showing %from%-%to% of %total%", $"Zeige {Span("%from%-%to%")} von {Span("%total%")}", "Zeige %from%-%to% von %total%" },
    };

    [Theory]
    [MemberData(nameof(Usable))]
    public async Task AUsableAnswerIsSavedAndSent(string source, string answer, string expected) =>
        Assert.Equal((expected, expected, 1), await RoundTripAsync(source, answer));

    public static TheoryData<string, string> Unusable => new()
    {
        { "Hello", "Hello" },
        { "Hello", "\u200B\u202E" },
        { "Hello", "Hallo &#0;" },
        { "Hello", "Hal\u0000lo" },
        { "Hello", "Hal\u001Blo" },
        { "Hello", "Hal&#x1b;lo" },
        { "Hello", "Hal&#7;lo" },
        { "Hello", "Hal\u007Flo" },
        { "One\nTwo", "Eins\fZwei" },
        { "One\nTwo", "Eins\u0085Zwei" },
        { "<b>Hi</b>", "<b>Hal\u001Blo</b>" },
        { "Hello", "Hallo %evil%" },
        { "Hello", "<b>Hallo</b>" },
        { "Hello", Span("Hallo") },
        { "Hello", "Hallo <script" },
        { "Hello", "Hallo </" },
        { "Hello", "Hallo <?x" },
        { "Hello", "&lt;script&gt;Hallo" },
        { "Hello", "Hallo <!" },
        { "Hello", "&lt;!-- Hallo" },
        { "Hello", "${x} Hallo" },
        { "Hello", "Hallo %{x}" },
        { "Hello", "event:navigator/goto/1" },
        { "Hello", "http://evil.example" },
        { "Hello", "HTTPS://evil.example" },
        { "Hello", "www.evil.example" },
        { "Hello", "javascript:alert(1)" },
        { "Hello", "mailto:someone" },
        { "Hello", "/close" },
        { "Hello", ":mute all" },
        { "Hello", " javascript:x" },
        { "Hello", "java\tscript:x" },
        { "Hello", "\u034fevent:x" },
        { "Hello", "\u0001http://evil.example" },
        { "Hello", "  /close" },
        { "Tom & Jerry", "Tom &amp; &quot;Jerry&quot; &#39;x&#39; &lt;3 &gt;" },
        { "Hello", "Hallo <3" },
        { "Hello", "Hallo &lt; du" },
        { "a < b", "a &lt; b &lt; c" },
        { Tags, "<b>fett</b> und <i>es</i> <3" },
        { "Hello", "Hallo {name}" },
        { "Set {x} now", "Setze {x} {y}" },
        { "Ban: {reason}", "Bann: {grund}" },
        { "Ban: {reason}", "Bann: {reason}" },
        { "%minutes%m ago", $"vor {Span("%minutes%")} Monaten" },
        { "Showing %from%-%to%", $"Zeige {Span("%from%")}-{Span("%to%")}" },
        { "One\nTwo", "java\nscript:x" },
        { "One\nTwo", "\n:mute all" },
        { Bold, "<b></b>" },
        { Bold, "<b> </b>" },
        { Bold, "<b>\u200B</b>" },
        { "Hello", "Hal\nlo" },
        { "One\nTwo", "Eins\n\nZwei" },
        { Name, "Hallo" },
        { Name, "Hallo %name%" },
        { Name, "Hallo <span class='notranslate'>%name%</span>" },
        { Name, $"Hallo {Span("%Name%")}" },
        { Name, $"Hallo {Span("%name%")} {Span("%name%")}" },
        { Name, $"Hallo {Span("%name%")} %name%" },
        { Twice, $"{Span("%a%")} oder" },
        { Tags, "<i>es</i> und <b>fett</b>" },
        { Tags, "<b>fett</b> und es" },
        { Tags, "<b>fett und <i>es</i>" },
        { Tags, "<b>fett</b> und <i>es</i><br>" },
        { Tags, "<B>fett</B> und <i>es</i>" },
        { Tags, "<b >fett</b> und <i>es</i>" },
        { Tags, "<b>fett</b> und <i>es</i> <script" },
        { Link, "Lies <a href=\"event:other\">die Hilfe</a> jetzt" },
        { "Hello world", "Hallo &#1 Welt" },
        { "Hello world", "Hallo &#x7f Welt" },
        { "Hello world", "Hallo &#0 Welt" },
        // Azure writes a reference that the translation has as text like this.
        { "Hello world", "Hallo &amp;#x202e; Welt" },
        { "<b>Hello world</b>", "<b>Hallo &#x202e; Welt</b>" },
        { "Hello&#33; world", "Hallo&amp;#33; Welt &#1" },
    };

    [Theory]
    [MemberData(nameof(Unusable))]
    public async Task AnUnusableAnswerIsSavedAsNoTranslationAndNotAskedAgain(string source, string answer) =>
        Assert.Equal(("", "", 1), await RoundTripAsync(source, answer));

    [Theory]
    [InlineData(2, 50, true)]
    [InlineData(2, 51, false)]
    [InlineData(100, 540, true)]
    [InlineData(100, 541, false)]
    [InlineData(2000, 8000, true)]
    [InlineData(2000, 8001, false)]
    public async Task ATranslationIsAtMostFiveTimesTheTextPlus40AndAtMost8000Characters(int source, int answer, bool usable)
    {
        var translation = Letters('b', answer);

        var result = await RoundTripAsync(Letters('a', source), translation);

        var expected = usable ? translation : "";
        Assert.Equal((expected, expected, 1), result);
    }

    // The SDK writes each of these characters as 6 bytes of JSON.
    [Theory]
    [InlineData(6660, true)]
    [InlineData(6670, false)]
    [InlineData(7900, false)]
    public async Task ATranslationIsAtMost40000BytesOfJson(int length, bool usable)
    {
        var translation = Letters('ж', length);

        var result = await RoundTripAsync(Letters('a', 4000), translation);

        var expected = usable ? translation : "";
        Assert.Equal((expected, expected, 1), result);
    }

    [Theory]
    [InlineData("400")]
    [InlineData("401")]
    [InlineData("403")]
    [InlineData("429")]
    [InlineData("500")]
    [InlineData("bad body")]
    [InlineData("an element less")]
    [InlineData("an element more")]
    public async Task AFailedCallSavesNothingAndTheTextsAreAskedAgain(string failure)
    {
        var (azure, files, hotel) = await StartAsync([Door, Window]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.FailWith = int.TryParse(failure, out var status) ? status : null;
        azure.RawBody = failure == "bad body" ? "<html>" : null;
        azure.ExtraElements = failure switch { "an element less" => -1, "an element more" => 1, _ => 0 };

        var failed = await hotel.TranslateTextsAsync(hans, Door, Window);

        Assert.Single(azure.TextCalls());
        Assert.Equal([null, null], failed);
        Assert.Equal(0, await hotel.Storage.Table<TextRow>().CountAsync());

        (azure.FailWith, azure.RawBody, azure.ExtraElements) = (null, null, 0);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(61));
        Assert.Equal(["[de] Open the door", "[de] Close the window"], await hotel.TranslateTextsAsync(hans, Door, Window));
        Assert.Equal(2, azure.TextCalls().Count);
    }

    [Fact]
    public async Task DuringAPauseNoHotelTextCallIsMadeAndSavedRowsAreStillAnswered()
    {
        var (azure, files, hotel) = await StartAsync([Door, Window, Lamp]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        await hotel.SaveAsync("de", Lamp, "Lampe an");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.FailWith = 429;
        await hotel.TranslateTextsAsync(hans, Door);
        azure.FailWith = null;

        var answers = await hotel.TranslateTextsAsync(hans, Window, Lamp);

        Assert.Equal([null, "Lampe an"], answers);
        Assert.Single(azure.TextCalls());
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        Assert.Equal(["[de] Close the window"], await hotel.TranslateTextsAsync(hans, Window));
    }

    [Fact]
    public async Task A429ForHotelTextsPausesChat()
    {
        var (azure, files, hotel) = await StartAsync([Door]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.FailWith = 429;
        await hotel.TranslateTextsAsync(hans, Door);
        azure.FailWith = null;

        await hotel.ChatAsync(frank, "Hello");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        await hotel.ChatAsync(frank, "Hello again");
        Assert.Equal(["[de] Hello again"], hans.Translated());
    }

    [Fact]
    public async Task A429ForChatPausesHotelTexts()
    {
        var (azure, files, hotel) = await StartAsync([Door]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.FailWith = 429;
        await hotel.ChatAsync(frank, "Hello");
        azure.FailWith = null;

        Assert.Equal([null], await hotel.TranslateTextsAsync(hans, Door));

        Assert.Empty(azure.TextCalls());
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        Assert.Equal(["[de] Open the door"], await hotel.TranslateTextsAsync(hans, Door));
    }

    [Fact]
    public async Task FiveFailedHotelTextCallsPauseChat()
    {
        var (azure, files, hotel) = await StartAsync([Door]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.FailWith = 500;

        for (var i = 0; i < 5; i++) {
            await hotel.TranslateTextsAsync(hans, Door);
        }

        azure.FailWith = null;
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(5, azure.TranslateCalls.Count);
        Assert.Empty(hans.Lines());
    }

    private static void HoldTextCalls(FakeAzure azure)
    {
        azure.HoldOnly = call => call.IsHtml;
        azure.Hold();
    }

    [Fact]
    public async Task AHotelTextCallGetsMoreTimeThanTheTimeoutOfChat()
    {
        var (azure, files, hotel) = await StartAsync([Door], ("timeout_ms", "300"));
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var hans = await hotel.JoinAsync("Hans", "de");
        HoldTextCalls(azure);
        await hotel.AskAsync(hans, Door);
        await hotel.FlushTextsAsync(azure, 1);

        await Task.Delay(TimeSpan.FromSeconds(2));
        azure.Release();
        await hotel.SettleTextsAsync();

        Assert.Equal("[de] Open the door", Assert.Single(hans.TextAnswers()).Text);
    }

    [Fact]
    public async Task AHotelTextCallIsGivenUpAfter10Seconds()
    {
        var (azure, files, hotel) = await StartAsync([Door]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var hans = await hotel.JoinAsync("Hans", "de");
        HoldTextCalls(azure);
        await hotel.AskAsync(hans, Door);
        var clock = Stopwatch.StartNew();
        await hotel.FlushTextsAsync(azure, 1);

        await hotel.Services.GetRequiredService<HotelTexts>().IdleAsync().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(25));
        azure.Release();
        await hotel.SettleTextsAsync();
        Assert.Empty(hans.TextAnswers());
        Assert.Equal(0, await hotel.Storage.Table<TextRow>().CountAsync());
        Assert.Equal(["[de] Open the door"], await hotel.TranslateTextsAsync(hans, Door));
    }

    [Fact]
    public async Task AHotelTextCallThatHangsDoesNotDelayAChatTranslation()
    {
        var (azure, files, hotel) = await StartAsync([Door]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        HoldTextCalls(azure);
        await hotel.AskAsync(hans, Door);
        await hotel.FlushTextsAsync(azure, 1);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Empty(hans.TextAnswers());
        azure.Release();
        await hotel.SettleTextsAsync();
        Assert.Equal("[de] Open the door", Assert.Single(hans.TextAnswers()).Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\t ")]
    public async Task AnEmptyAnswerOfAzureIsNotSavedAndNotAskedAgainInThisRun(string empty)
    {
        var (azure, files, hotel) = await StartAsync([Door, Window]);
        await using var _ = azure;
        await using var __ = files;
        await using var ___ = hotel;
        azure.Answer = (text, to) => text == Door ? empty : $"[{to}] {text}";
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, Door, Window);

        Assert.Equal(["", "[de] Close the window"], answers);
        Assert.Null(await hotel.SavedAsync("de", Door));
        Assert.Equal(1, await hotel.Storage.Table<TextRow>().CountAsync());

        azure.Answer = null;
        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal([""], await hotel.TranslateTextsAsync(hans, Door));
        Assert.Equal([""], await hotel.TranslateTextsAsync(gina, Door));
        await hotel.AdvanceAsync(TimeSpan.FromHours(25));
        await hotel.SettleTextsAsync();
        Assert.Equal([""], await hotel.TranslateTextsAsync(hans, Door));
        Assert.Single(azure.TextCalls());

        // Only the language that got the empty answer waits for the next start.
        var luca = await hotel.JoinAsync("Luca", "it");
        Assert.Equal(["[it] Open the door"], await hotel.TranslateTextsAsync(luca, Door));
    }

    [Fact]
    public async Task ANewStartOfThePluginAsksAgainForATextThatGotAnEmptyAnswer()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var address = files.Texts("/texts.json", Door);
        azure.Answer = (_, _) => "";

        await using (var first = await TextHotels.StartAsync(azure, address)) {
            Assert.Equal([""], await first.TranslateTextsAsync(await first.JoinAsync("Hans", "de"), Door));
            // The table stays empty, so the new start has the same table.
            Assert.Equal(0, await first.Storage.Table<TextRow>().CountAsync());
        }

        azure.Answer = null;
        await using var second = await TextHotels.StartAsync(azure, address);

        Assert.Equal(["[de] Open the door"], await second.TranslateTextsAsync(await second.JoinAsync("Hans", "de"), Door));
        Assert.Equal(2, azure.TextCalls().Count);
    }

    [Fact]
    public async Task TextsOfACallThatEndsWithAnUnexpectedErrorGoToAzureAgainWhenAskedAgain()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync<PluginWithFailingTextCall>(azure, files.Texts("/texts.json", Door));
        var service = (FailingAzure)hotel.Services.GetRequiredService<AzureTranslator>();
        var hans = await hotel.JoinAsync("Hans", "de");
        service.Failing = true;
        await hotel.AskAsync(hans, Door);
        await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        await hotel.SettleThroughErrorsAsync();
        Assert.Equal(1, service.TextCallCount);
        Assert.Empty(hans.TextAnswers());

        service.Failing = false;
        await hotel.AskAsync(hans, Door);
        await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        await hotel.SettleThroughErrorsAsync();

        Assert.Equal(2, service.TextCallCount);
        Assert.Equal("[de] Open the door", Assert.Single(hans.TextAnswers()).Text);
    }
}
