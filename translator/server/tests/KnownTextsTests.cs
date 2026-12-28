using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>A hotel whose catalogue is loaded before the plugin starts.</summary>
public sealed class PluginWithCatalogue : TranslatorPlugin
{
    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(
            new CatalogPageInfo(3, -1, "Chairs and sofas", ["Sit down and rest.", "", "Cost ${price} today"]),
            new CatalogPageInfo(4, 3, "", ["Only the finest wood."]));

        return base.StartAsync(context, cancellation);
    }
}

/// <summary>The catalogue of the hotel, which counts how often the plugin reads it.</summary>
public sealed class CountingCatalog(ICatalog hotel) : ICatalog
{
    public int Pages { get; private set; }

    public int Revisions { get; private set; }

    public ValueTask<CatalogPages> PagesAsync()
    {
        Pages++;

        return hotel.PagesAsync();
    }

    public ValueTask<int> RevisionAsync()
    {
        Revisions++;

        return hotel.RevisionAsync();
    }
}

public sealed class PluginWithCountingCatalog : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (ICatalog)builder.Services.Last(service => service.ServiceType == typeof(ICatalog)).ImplementationInstance!;
        builder.Services.AddSingleton<ICatalog>(new CountingCatalog(hotel));
        base.Configure(builder);
    }
}

/// <summary>A hotel that has no catalogue to read.</summary>
public sealed class MissingCatalog : ICatalog
{
    public ValueTask<CatalogPages> PagesAsync() => ValueTask.FromException<CatalogPages>(new PluginCallException(CallError.Unavailable, "The hotel has no catalogue."));

    public ValueTask<int> RevisionAsync() => ValueTask.FromException<int>(new PluginCallException(CallError.Unavailable, "The hotel has no catalogue."));
}

public sealed class PluginWithoutCatalogue : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        builder.Services.AddSingleton<ICatalog>(new MissingCatalog());
        base.Configure(builder);
    }
}

public sealed class KnownTextsTests
{
    private const string Control = "Control text here";

    private static string Translated(string text) => $"[de] {text}";

    private static async Task ReadsAsync(FakeHotel hotel, params string[] texts)
    {
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, texts);

        Assert.Equal(texts.Select(Translated), answers);
    }

    [Fact]
    public async Task TheTextsOfEveryKindOfFileAreKnown()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/external_texts.json", """{ "a.key": "Open the door", "b.key": "Close the door" }""");
        files.Add("/furnidata.json", """
            {
              "roomitemtypes": { "furnitype": [ { "id": 1, "classname": "Floorthing", "name": "Green chair", "description": "A chair to sit on" } ] },
              "wallitemtypes": { "furnitype": [ { "id": 2, "classname": "Wallthing", "name": "Old poster", "description": "A poster for the wall" } ] }
            }
            """);
        files.Add("/productdata.json", """{ "productdata": { "product": [ { "code": "Productcode", "name": "Gold coin", "description": "Shines very bright" } ] } }""");
        files.Add("/ui.jsonc", """
            // The texts of the interface.
            {
              "save": "Save the changes", /* the button */
              "cancel": "Cancel the changes",
            }
            """);
        files.Add("/bom.json", [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(HotelJson.Flat("Text behind a mark"))]);
        var addresses = string.Join(' ', new[] { "/external_texts.json", "/furnidata.json", "/productdata.json", "/ui.jsonc", "/bom.json" }.Select(files.Address));
        await using var hotel = await TextHotels.StartAsync(azure, addresses);

        await ReadsAsync(hotel, "Open the door", "Close the door", "Green chair", "A chair to sit on", "Old poster", "A poster for the wall",
            "Gold coin", "Shines very bright", "Save the changes", "Cancel the changes", "Text behind a mark");

        var hans = await hotel.JoinAsync("Gina", "de");
        Assert.Equal(["", "", ""], await hotel.TranslateTextsAsync(hans, "Floorthing", "Wallthing", "Productcode"));
    }

    [Fact]
    public async Task ValuesThatAreNotTextsAreSkippedAndTheRestOfTheFileIsRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/texts.json", """{ "number": 12345, "flag": true, "nothing": null, "object": { "inner": "Inner words" }, "list": ["Listed words"], "good": "Good words" }""");
        files.Add("/furnidata.json", """{ "roomitemtypes": { "furnitype": [ { "name": null, "description": "Only a description" }, { "name": "Only a name" }, { "name": 7 } ] } }""");
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Address("/texts.json")} {files.Address("/furnidata.json")}");

        await ReadsAsync(hotel, "Good words", "Only a description", "Only a name");

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal(["", ""], await hotel.TranslateTextsAsync(gina, "Inner words", "Listed words"));
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task BackslashAndNInAFlatFileIsALineBreak()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var address = files.Texts("/texts.json", @"First line\nSecond line");
        await using var hotel = await TextHotels.StartAsync(azure, address);

        await ReadsAsync(hotel, "First line\nSecond line");

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal([""], await hotel.TranslateTextsAsync(gina, @"First line\nSecond line"));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData(",")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData(" ,\n  ")]
    public async Task TheAddressesAreSplitBySpacesCommasAndLineBreaks(string between)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var addresses = string.Join(between, files.Texts("/one.json", "The first file"), files.Texts("/two.json", "The second file"));
        await using var hotel = await TextHotels.StartAsync(azure, addresses);

        await ReadsAsync(hotel, "The first file", "The second file");
    }

    [Fact]
    public async Task AChangeOfTheSettingReadsTheNewFiles()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync(azure, files.Texts("/one.json", "The first file", "Gone after the change"));
        await hotel.ChangeAsync("timeout_ms", "4000");
        await hotel.SettleTextsAsync();
        Assert.Equal(1, files.RequestsFor("/one.json"));

        await hotel.ChangeAsync("text_files", files.Texts("/two.json", "The second file"));
        await hotel.SettleTextsAsync();

        await ReadsAsync(hotel, "The second file");
        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal([""], await hotel.TranslateTextsAsync(gina, "Gone after the change"));
    }

    [Fact]
    public async Task TheFilesAreReadAgainADayAfterTheyWereRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync(azure, files.Texts("/texts.json", "The old words", "The words that stay"));
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.TranslateTextsAsync(hans, "The old words");
        files.Texts("/texts.json", "The new words", "The words that stay");

        await hotel.AdvanceAsync(new TimeSpan(23, 50, 0));
        await hotel.SettleTextsAsync();
        Assert.Equal(1, files.RequestsFor("/texts.json"));
        Assert.Equal([""], await hotel.TranslateTextsAsync(hans, "The new words"));

        await hotel.PassMinutesAsync(20);

        Assert.Equal(2, files.RequestsFor("/texts.json"));
        Assert.Equal(["", Translated("The new words"), Translated("The words that stay")],
            await hotel.TranslateTextsAsync(hans, "The old words", "The new words", "The words that stay"));
    }

    [Fact]
    public async Task TryingAFailedFileAgainDoesNotPutOffTheDailyRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var failing = files.Add("/late.json", HotelJson.Flat("Text that came late"));
        failing.Status = 500;
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Address("/late.json")} {files.Texts("/good.json", Control)}");

        // The second try of the failed file waits for its answer, so it ends five hours after the first load.
        failing.Status = 200;
        failing.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await hotel.AdvanceAsync(TimeSpan.FromHours(5));
        failing.Held.SetResult();
        await hotel.SettleTextsAsync();
        Assert.Equal(2, files.RequestsFor("/late.json"));

        await hotel.AdvanceAsync(new TimeSpan(18, 30, 0));
        await hotel.SettleTextsAsync();
        Assert.Equal(1, files.RequestsFor("/good.json"));

        await hotel.PassMinutesAsync(40);

        Assert.Equal(2, files.RequestsFor("/good.json"));
        await ReadsAsync(hotel, Control, "Text that came late");
    }

    [Fact]
    public async Task TheCatalogueIsKnownAtTheStartWithoutAnyFile()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithCatalogue>(azure, "");

        await ReadsAsync(hotel, "Chairs and sofas", "Sit down and rest.", "Only the finest wood.");

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal(["", ""], await hotel.TranslateTextsAsync(gina, "Cost ${price} today", ""));
    }

    [Fact]
    public async Task ACatalogueThatTheHotelLoadsAgainIsReadAgain()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync(azure, "");
        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Summer chairs", ["For warm days."]));
        await hotel.PassMinutesAsync(2);
        await ReadsAsync(hotel, "Summer chairs", "For warm days.");

        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Winter chairs", []));
        await hotel.PassMinutesAsync(2);

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal([Translated("Winter chairs")], await hotel.TranslateTextsAsync(gina, "Winter chairs"));
        Assert.Equal([""], await hotel.TranslateTextsAsync(await hotel.JoinAsync("Kurt", "de"), "Summer chairs"));
    }

    [Fact]
    public async Task TheCatalogueRevisionIsReadAtMostOnceAMinuteAndThePagesOnlyAfterAChange()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithCountingCatalog>(azure, "");
        var catalogue = (CountingCatalog)hotel.Services.GetRequiredService<ICatalog>();
        var hans = await hotel.JoinAsync("Hans", "de");

        for (var i = 0; i < 40; i++) {
            await hotel.AdvanceAsync(TimeSpan.FromSeconds(15));
            await hotel.AskAsync(hans, $"Unknown text {i}");
            await hotel.SettleTextsAsync();
        }

        Assert.Equal(1, catalogue.Pages);
        Assert.InRange(catalogue.Revisions, 1, 13);
    }

    [Fact]
    public async Task ACatalogueThatCannotBeReadLeavesTheFilesAndTheChat()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync<PluginWithoutCatalogue>(azure, files.Texts("/texts.json", "Still known text"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal([Translated("Still known text")], await hotel.TranslateTextsAsync(hans, "Still known text"));
        Assert.Empty(hotel.Failures);
    }

    private static async Task<(FakeAzure Azure, List<string?> Answers)> AskWithControlAsync(string text)
    {
        var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync(azure, files.Texts("/texts.json", text, Control));
        var hans = await hotel.JoinAsync("Hans", "de");

        return (azure, await hotel.TranslateTextsAsync(hans, text, Control));
    }

    [Theory]
    [InlineData("12345 - 67!")]
    [InlineData("event:navigator/goto/1 now")]
    [InlineData("http://example.com/a page")]
    [InlineData("  https://example.com/a page")]
    [InlineData("/help me")]
    [InlineData(":sit down")]
    [InlineData("\n /help me")]
    [InlineData("Cost ${price} now")]
    [InlineData("Say %{name} now")]
    [InlineData("Watch <!this> now")]
    [InlineData("catalog/pages/name")]
    [InlineData("two_words")]
    [InlineData("icons/coin.png")]
    [InlineData("<b>furni_name</b>")]
    [InlineData("<a href=\"one\">one</a> and <a href=\"two\">two</a>")]
    [InlineData("Hello <b world")]
    [InlineData("x </ y")]
    [InlineData("Is <?php here")]
    public async Task ATextThatTheClientNeverReplacesIsNotKnown(string text)
    {
        var (azure, answers) = await AskWithControlAsync(text);
        await using var _ = azure;

        Assert.Equal(["", Translated(Control)], answers);
        Assert.Equal([Control], azure.SentTexts());
    }

    [Theory]
    [InlineData("<3 you all")]
    [InlineData("a < b and b > a")]
    [InlineData("and/or maybe")]
    [InlineData("snake_case is here")]
    [InlineData("Go to http://example.com")]
    [InlineData("Time: now")]
    [InlineData("Price $ {x} here")]
    [InlineData("<b>Bold</b> move")]
    [InlineData("<b>Hello</b>")]
    [InlineData("Line one<br />line two")]
    [InlineData("Read <a href=\"event:help\">the help</a> now")]
    public async Task ATextThatTheClientCanReplaceIsKnown(string text)
    {
        var (azure, answers) = await AskWithControlAsync(text);
        await using var _ = azure;

        Assert.Equal([Translated(text), Translated(Control)], answers);
    }

    [Theory]
    [InlineData(4000, true)]
    [InlineData(4001, false)]
    public async Task ATextIsKnownUpTo4000Characters(int length, bool known)
    {
        var text = Letters('a', length);

        var (azure, answers) = await AskWithControlAsync(text);
        await using var _ = azure;

        Assert.Equal([known ? Translated(text) : "", Translated(Control)], answers);
    }

    [Fact]
    public void TwoTextsWithOneHashAreBothUnknown()
    {
        var index = new TextIndex(["First", "Second", "Third", "Fourth"], text => text is "First" or "Second" or "Fourth" ? "same" : "own");

        Assert.Equal("Third", index.Find("own"));
        Assert.Null(index.Find("same"));
    }

    [Fact]
    public void ATextThatComesTwiceIsNotACollision()
    {
        var index = new TextIndex(["First", "First", "Second"], text => text[..1]);

        Assert.Equal("First", index.Find("F"));
        Assert.Equal("Second", index.Find("S"));
        Assert.Null(index.Find("T"));
    }

    [Theory]
    [InlineData("http://0.0.0.0:{port}/refused.json")]
    [InlineData("http://reader:s3cr3tpass@127.0.0.1:{port}/refused.json")]
    [InlineData("ftp://127.0.0.1:{port}/refused.json")]
    public async Task ARefusedAddressGetsNoRequestAndOneWarning(string address)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var refused = address.Replace("{port}", ((IPEndPoint)listener.LocalEndpoint).Port.ToString());
        await using var hotel = await TextHotels.StartAsync(azure, $"{refused} {files.Texts("/good.json", Control)}");

        await ReadsAsync(hotel, Control);

        Assert.False(listener.Pending(), "The refused address got a connection.");
        var warning = Assert.Single(hotel.Warnings(), line => line.Contains("refused.json"));
        Assert.DoesNotContain("s3cr3tpass", warning);
    }

    [Fact]
    public async Task AFileOfTheMachineIsNotRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var path = Path.GetTempFileName();

        try {
            await File.WriteAllTextAsync(path, HotelJson.Flat("Text from the disk"));
            await using var hotel = await TextHotels.StartAsync(azure, $"{new Uri(path).AbsoluteUri} {path} {files.Texts("/good.json", Control)}");

            await ReadsAsync(hotel, Control);

            var gina = await hotel.JoinAsync("Gina", "de");
            Assert.Equal([""], await hotel.TranslateTextsAsync(gina, "Text from the disk"));
        }
        finally {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ARedirectIsNotFollowed()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/target.json", HotelJson.Flat("Behind the redirect"));
        files.Add("/moved.json", "").RedirectTo = files.Address("/target.json");
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Address("/moved.json")} {files.Texts("/good.json", Control)}");

        await ReadsAsync(hotel, Control);

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal([""], await hotel.TranslateTextsAsync(gina, "Behind the redirect"));
        Assert.Equal(0, files.RequestsFor("/target.json"));
        Assert.Single(hotel.Warnings(), line => line.Contains("moved.json"));
    }

    [Fact]
    public async Task AtMost20FilesAreRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var addresses = Enumerable.Range(1, 25).Select(number => files.Texts($"/file{number}.json", $"Text of file {number}"));
        await using var hotel = await TextHotels.StartAsync(azure, string.Join(' ', addresses));

        await ReadsAsync(hotel, "Text of file 1", "Text of file 20");

        Assert.Equal(20, files.Requests.Count);
    }

    private static byte[] FileOf(int bytes, string text)
    {
        var start = Encoding.UTF8.GetBytes($"{{\"good\":\"{text}\",\"padding\":\"");
        var body = new byte[bytes];
        Array.Fill(body, (byte)'x');
        start.CopyTo(body, 0);
        "\"}"u8.CopyTo(body.AsSpan(bytes - 2));

        return body;
    }

    [Fact]
    public async Task AFileOfSomeMegabytesIsRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/large.json", FileOf(5 * 1024 * 1024, "Text of a large file"));
        await using var hotel = await TextHotels.StartAsync(azure, files.Address("/large.json"));

        await ReadsAsync(hotel, "Text of a large file");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFileOfMoreThan32MegabytesIsNotRead(bool chunked)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/huge.json", FileOf(70_000_000, "Text of a huge file")).Chunked = chunked;
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Address("/huge.json")} {files.Texts("/good.json", Control)}");

        await ReadsAsync(hotel, Control);

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal([""], await hotel.TranslateTextsAsync(gina, "Text of a huge file"));
        Assert.Single(hotel.Warnings(), line => line.Contains("huge.json"));
    }

    [Fact]
    public async Task AFileThatNeverAnswersIsGivenUpAfter30Seconds()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/slow.json", HotelJson.Flat("Text of a slow file")).Held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var addresses = $"{files.Address("/slow.json")} {files.Texts("/good.json", Control)}";
        var clock = Stopwatch.StartNew();
        await using var hotel = await Hotels.StartAsync(azure, ("mode", "Both"), ("text_files", addresses));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), "The start waited for a file.");

        await hotel.SettleTextsAsync();

        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(55));
        Assert.Single(hotel.Warnings(), line => line.Contains("slow.json"));
        await ReadsAsync(hotel, Control);
    }

    [Fact]
    public async Task TheRequestForAFileCarriesNoKeyAndNoRegion()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync(azure, files.Texts("/texts.json", Control), ("azure_region", "westeurope"));

        var request = Assert.Single(files.Requests);
        Assert.Null(request.Headers["Ocp-Apim-Subscription-Key"]);
        Assert.Null(request.Headers["Ocp-Apim-Subscription-Region"]);
        Assert.DoesNotContain(FakeAzure.Key, string.Join('\n', request.Headers.AllKeys.Select(name => request.Headers[name])));
    }

    [Theory]
    [InlineData("status 404")]
    [InlineData("status 500")]
    [InlineData("bad JSON")]
    public async Task AFileThatFailsGivesOneWarningWithoutItsQueryOrContentAndTheOthersAreRead(string failure)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = files.Add("/broken.json", failure == "bad JSON" ? "{ \"key\": SECRETCONTENT " : HotelJson.Flat("SECRETCONTENT here"));
        file.Status = failure == "bad JSON" ? 200 : int.Parse(failure[^3..]);
        var addresses = $"{files.Address("/broken.json")}?token=s3cr3ttoken {files.Texts("/good.json", Control)}";
        await using var hotel = await TextHotels.StartAsync(azure, addresses);

        await ReadsAsync(hotel, Control);

        Assert.Equal("?token=s3cr3ttoken", files.Requests.Single(request => request.Path == "/broken.json").Query);
        var warning = Assert.Single(hotel.Warnings(), line => line.Contains("broken.json"));
        Assert.DoesNotContain("s3cr3ttoken", warning);
        Assert.DoesNotContain("SECRETCONTENT", warning);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task AFailedFileIsTriedAgainAtMostEveryTenMinutes()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = files.Add("/late.json", HotelJson.Flat("Text that came late"));
        file.Status = 500;
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Address("/late.json")} {files.Texts("/good.json", Control)}");
        file.Status = 200;
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.PassMinutesAsync(9);
        await hotel.TranslateTextsAsync(hans, "Text that came late");
        Assert.Equal(1, files.RequestsFor("/late.json"));

        await hotel.PassMinutesAsync(12);
        await hotel.TranslateTextsAsync(hans, "Text that came late");

        Assert.Equal([Translated("Text that came late")], await hotel.TranslateTextsAsync(hans, "Text that came late"));
        Assert.Equal(2, files.RequestsFor("/late.json"));
        Assert.Equal(1, files.RequestsFor("/good.json"));
    }
}
