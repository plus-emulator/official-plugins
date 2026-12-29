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

/// <summary>A catalogue with pages that only staff can open, and pages below them.</summary>
public sealed class PluginWithStaffPages : TranslatorPlugin
{
    private const string Staff = "catalog.staff";

    public static readonly string[] OpenTexts =
        ["Open front page", "Welcome everyone.", "Words of both pages", "Open child page", "Child of an open page."];

    public static readonly string[] StaffTexts =
    [
        "Staff corner", "Only for the staff.", "Staff child page", "Child of the staff page.",
        "Staff grandchild", "Grandchild of the staff page.", "Fourth level page", "Deep below the staff page.",
    ];

    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(
            // A page can come before the pages above it.
            new CatalogPageInfo(6, 5, "Fourth level page", ["Deep below the staff page."]),
            new CatalogPageInfo(1, -1, "Open front page", ["Welcome everyone.", "Words of both pages"]),
            new CatalogPageInfo(2, -1, "Staff corner", ["Only for the staff.", "Words of both pages", "Words of a file too"], Staff),
            new CatalogPageInfo(3, 2, "Staff child page", ["Child of the staff page."]),
            new CatalogPageInfo(4, 1, "Open child page", ["Child of an open page."]),
            new CatalogPageInfo(5, 3, "Staff grandchild", ["Grandchild of the staff page."]));

        return base.StartAsync(context, cancellation);
    }
}

/// <summary>A catalogue with pages that are above each other, which a broken database can have.</summary>
public sealed class PluginWithPageCircle : TranslatorPlugin
{
    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(
            new CatalogPageInfo(1, -1, "Open front page", []),
            new CatalogPageInfo(8, 9, "Page in a circle", []),
            new CatalogPageInfo(9, 8, "Staff page in a circle", [], "catalog.staff"),
            new CatalogPageInfo(10, 10, "Page above itself", []));

        return base.StartAsync(context, cancellation);
    }
}

/// <summary>A catalogue page whose name and description are still placeholders.</summary>
public sealed class PluginWithPlaceholderPage : TranslatorPlugin
{
    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(
            new CatalogPageInfo(3, -1, "rare_dragon_lamp name", ["rare_dragon_lamp desc", "Only the finest wood."]));

        return base.StartAsync(context, cancellation);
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
    [InlineData("%url%")]
    [InlineData("%hours%h")]
    [InlineData("%days%d %hours%h %minutes%m")]
    [InlineData("%from%-%to%")]
    [InlineData("{reason}")]
    [InlineData("<b>%name%</b>")]
    [InlineData("%amount%x")]
    [InlineData("(%seconds%s)")]
    [InlineData("%a% - %b%")]
    [InlineData("%width%x%height%")]
    [InlineData("<i>(%amount%x)</i>")]
    [InlineData("12 %count%")]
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

    [Theory]
    [InlineData("hween_c21_chair desc")]
    [InlineData("hween_c21_chair name")]
    [InlineData("wf_cnd_triggerer_match desc")]
    [InlineData("bc_quartercircle_6 name")]
    [InlineData("CF_350_emergencyduck desc")]
    [InlineData("rare_dragonlamp*4 name")]
    [InlineData("a_b desc")]
    [InlineData("1_2 name")]
    public async Task APlaceholderTextOfFurniIsNotKnown(string text)
    {
        var (azure, answers) = await AskWithControlAsync(text);
        await using var _ = azure;

        Assert.Equal(["", Translated(Control)], answers);
        Assert.Equal([Control], azure.SentTexts());
    }

    [Theory]
    [InlineData("Room name")]
    [InlineData("Short desc")]
    [InlineData("chair desc")]
    [InlineData("chair_1 description")]
    [InlineData("chair_1 names")]
    [InlineData("chair_1 Desc")]
    [InlineData("chair_1 NAME")]
    [InlineData("my_chair name tag")]
    [InlineData("The my_chair desc")]
    [InlineData("_chair desc")]
    [InlineData("chair_ desc")]
    [InlineData("my__chair desc")]
    [InlineData("my-old_chair desc")]
    [InlineData("my.old_chair name")]
    [InlineData("my_chair  desc")]
    [InlineData("my_chair\tdesc")]
    [InlineData("my_chair\ndesc")]
    [InlineData(" my_chair desc")]
    [InlineData("my_chair desc ")]
    [InlineData("my_chair desc\n")]
    [InlineData("my_chair desc.")]
    public async Task ATextThatOnlyLooksLikeAPlaceholderIsKnown(string text)
    {
        var (azure, answers) = await AskWithControlAsync(text);
        await using var _ = azure;

        Assert.Equal([Translated(text), Translated(Control)], answers);
    }

    [Fact]
    public async Task PlaceholdersInFurnitureAndProductDataAreNotKnownAndNotCounted()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/furnidata.json", """
            {
              "roomitemtypes": { "furnitype": [ { "name": "hween_c21_chair name", "description": "hween_c21_chair desc" }, { "name": "Green chair", "description": "wf_cnd_triggerer_match desc" } ] },
              "wallitemtypes": { "furnitype": [ { "name": "bc_quartercircle_6 name", "description": "A poster for the wall" } ] }
            }
            """);
        files.Add("/productdata.json", """{ "productdata": { "product": [ { "code": "duck", "name": "CF_350_emergencyduck name", "description": "CF_350_emergencyduck desc" } ] } }""");
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Address("/furnidata.json")} {files.Address("/productdata.json")}");
        var staff = await hotel.StaffAsync();
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, "hween_c21_chair name", "hween_c21_chair desc", "wf_cnd_triggerer_match desc",
            "bc_quartercircle_6 name", "CF_350_emergencyduck name", "CF_350_emergencyduck desc");

        Assert.Equal(["", "", "", "", "", ""], answers);
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal([Translated("Green chair"), Translated("A poster for the wall")],
            await hotel.TranslateTextsAsync(hans, "Green chair", "A poster for the wall"));
        Assert.Contains(" 2 texts are known,", await hotel.StatusAsync(staff));
    }

    [Fact]
    public async Task PlaceholdersOfACataloguePageAreNotKnown()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithPlaceholderPage>(azure, "");
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, "rare_dragon_lamp name", "rare_dragon_lamp desc", "Only the finest wood.");

        Assert.Equal(["", "", Translated("Only the finest wood.")], answers);
        Assert.Equal(["Only the finest wood."], azure.SentTexts());
    }

    [Fact]
    public async Task ASavedTranslationOfAPlaceholderIsNotSent()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync(azure, files.Texts("/texts.json", "hween_c21_chair desc", Control));
        await hotel.SaveAsync("de", "hween_c21_chair desc", "Stuhl Beschreibung");
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, "hween_c21_chair desc", Control);

        Assert.Equal(["", Translated(Control)], answers);
    }

    [Fact]
    public async Task APlaceholderGetsNoAnswerWhileAFileIsUnread()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var addresses = $"{files.Texts("/texts.json", "hween_c21_chair desc", Control)} {files.Address("/missing.json")}";
        await using var hotel = await TextHotels.StartAsync(azure, addresses);
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, "hween_c21_chair desc", Control);

        Assert.Equal([null, Translated(Control)], answers);
        Assert.Equal([Control], azure.SentTexts());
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
        // An address that is never read is not a file that the plugin still waits for.
        Assert.Equal([""], await hotel.TranslateTextsAsync(await hotel.JoinAsync("Gina", "de"), "Not a text of the hotel"));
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
        Assert.Equal([null], await hotel.TranslateTextsAsync(gina, "Behind the redirect"));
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

    /// <summary>A file of this many bytes with one short text and many values of padding, each well below 1 MB.</summary>
    private static byte[] FileOf(int bytes, string text)
    {
        var json = new StringBuilder($"{{\"good\":\"{text}\"");
        var padding = new string('x', 100_000);

        for (var value = 0; json.Length + padding.Length + 200 < bytes; value++) {
            json.Append($",\"padding{value:D6}\":\"{padding}\"");
        }

        json.Append(",\"last\":\"");
        json.Append('x', bytes - json.Length - 2);

        return Encoding.UTF8.GetBytes(json.Append("\"}").ToString());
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
        Assert.Equal([null], await hotel.TranslateTextsAsync(gina, "Text of a huge file"));
        var warning = Assert.Single(hotel.Warnings(), line => line.Contains("huge.json"));
        Assert.Contains("32 MB", warning);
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

    [Theory]
    [InlineData('x', 1_048_576, false)]
    [InlineData('x', 1_048_577, true)]
    // Two bytes each, so the value has fewer characters than 1 MB and more bytes.
    [InlineData('\u0436', 524_289, true)]
    public async Task AValueOfMoreThan1MegabyteFailsItsFile(char letter, int length, bool fails)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        files.Add("/long.json", $"{{\"good\":\"Text before a long value\",\"long\":\"{Letters(letter, length)}\"}}");
        var addresses = $"{files.Address("/long.json")} {files.Texts("/good.json", Control)}";
        await using var hotel = await TextHotels.StartAsync(azure, addresses);
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, "Text before a long value", Control);

        Assert.Equal([fails ? null : Translated("Text before a long value"), Translated(Control)], answers);
        var warnings = hotel.Warnings().Where(line => line.Contains("long.json")).ToList();

        if (fails) {
            var warning = Assert.Single(warnings);
            Assert.Contains("too long", warning);
            Assert.DoesNotContain("connection failed", warning);
        }
        else {
            Assert.Empty(warnings);
        }
    }

    [Fact]
    public async Task WhileAFileIsNotReadAnUnknownTextGetsNoAnswer()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = files.Add("/late.json", HotelJson.Flat("Text that came late"));
        file.Status = 500;
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Address("/late.json")} {files.Texts("/good.json", Control)}");
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, "Text that came late", "Not a text of the hotel", Control);

        Assert.Equal([null, null, Translated(Control)], answers);

        file.Status = 200;
        await hotel.PassMinutesAsync(12);

        Assert.Equal([Translated("Text that came late"), ""], await hotel.TranslateTextsAsync(hans, "Text that came late", "Not a text of the hotel"));
    }

    [Fact]
    public async Task AFileThatFailsWhenItIsReadAgainHoldsBackUnknownTexts()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync(azure, files.Texts("/texts.json", "The old words"));
        var hans = await hotel.JoinAsync("Hans", "de");
        var file = files.Add("/texts.json", HotelJson.Flat("The new words"));
        file.Status = 500;

        await hotel.AdvanceAsync(new TimeSpan(23, 50, 0));
        await hotel.SettleTextsAsync();
        await hotel.PassMinutesAsync(20);

        Assert.True(files.RequestsFor("/texts.json") > 1, "The file was not read again.");
        Assert.Equal([Translated("The old words"), null], await hotel.TranslateTextsAsync(hans, "The old words", "The new words"));

        file.Status = 200;
        await hotel.PassMinutesAsync(12);

        Assert.Equal([Translated("The new words")], await hotel.TranslateTextsAsync(hans, "The new words"));
        Assert.Equal([""], await hotel.TranslateTextsAsync(hans, "Not a text of the hotel"));
    }

    [Fact]
    public async Task WhileTheFilesAreReadAnUnknownTextGetsNoAnswer()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = files.Add("/slow.json", HotelJson.Flat("Text of a slow file"));
        file.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hotel = await Hotels.StartAsync(azure, ("mode", "Both"), ("text_files", files.Address("/slow.json")));
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.AskAsync(hans, "Text of a slow file", "Not a text of the hotel");

        Assert.Empty(hans.TextAnswers());

        file.Held.SetResult();
        await hotel.SettleTextsAsync();
        Assert.Equal([Translated("Text of a slow file"), ""], await hotel.TranslateTextsAsync(hans, "Text of a slow file", "Not a text of the hotel"));
    }

    [Fact]
    public async Task ALoadThatEndsWithAnUnexpectedErrorEndsAndTheFileIsReadAgain()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var file = files.Add("/texts.json", HotelJson.Flat("Text of the file"));
        file.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hotel = await Hotels.StartAsync<PluginWithFailingQueue>(azure, ("mode", "Both"), ("text_files", files.Address("/texts.json")));
        var queue = (FailingQueue)hotel.Services.GetRequiredService<IPluginQueue>();
        var hans = await hotel.JoinAsync("Hans", "de");

        // The load hands the texts of the file to the queue, and that fails.
        queue.FailNextPost();
        file.Held.SetResult();
        await hotel.SettleThroughErrorsAsync();
        Assert.Equal(1, queue.Failed);
        // A retry that comes at once must not read the file either.
        file.Status = 500;
        await PassAsync(1);

        Assert.False(hotel.Services.GetRequiredService<KnownTexts>().IsLoading);
        // The file is still not read, so its text gets no answer instead of "no translation".
        await hotel.AskAsync(hans, "Text of the file");
        await hotel.SettleThroughErrorsAsync();
        Assert.Empty(hans.TextAnswers());

        file.Status = 200;
        await PassAsync(12);

        Assert.Equal([Translated("Text of the file")], await hotel.TranslateTextsAsync(hans, "Text of the file"));

        async Task PassAsync(int minutes)
        {
            for (var minute = 0; minute < minutes; minute++) {
                await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
                await hotel.SettleThroughErrorsAsync();
            }
        }
    }

    [Fact]
    public async Task TheTextsOfStaffPagesAndOfThePagesBelowThemAreNotKnown()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync<PluginWithStaffPages>(azure, files.Texts("/texts.json", "Words of a file too"));
        await hotel.SaveAsync("de", "Only for the staff.", "Nur für das Team.");
        var hans = await hotel.JoinAsync("Hans", "de");
        var staff = (await hotel.JoinAsync("Admin", "de")).Grant("catalog.staff");
        string[] open = [.. PluginWithStaffPages.OpenTexts, "Words of a file too"];

        var hidden = await hotel.TranslateTextsAsync(hans, PluginWithStaffPages.StaffTexts);
        var forStaff = await hotel.TranslateTextsAsync(staff, PluginWithStaffPages.StaffTexts);

        Assert.Equal(PluginWithStaffPages.StaffTexts.Select(_ => ""), hidden);
        Assert.Equal(PluginWithStaffPages.StaffTexts.Select(_ => ""), forStaff);
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(open.Select(Translated), await hotel.TranslateTextsAsync(hans, open));
        Assert.Equal(open.Order(), azure.SentTexts().Order());
    }

    [Fact]
    public async Task APageThatBecomesAStaffPageIsNoLongerKnown()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync(azure, "");
        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Summer chairs", ["For warm days."]));
        await hotel.PassMinutesAsync(2);
        await ReadsAsync(hotel, "Summer chairs", "For warm days.");

        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Summer chairs", ["For warm days."], "catalog.staff"));
        await hotel.PassMinutesAsync(2);

        var gina = await hotel.JoinAsync("Gina", "de");
        Assert.Equal(["", ""], await hotel.TranslateTextsAsync(gina, "Summer chairs", "For warm days."));
    }

    [Fact]
    public async Task PagesThatAreAboveEachOtherDoNotStopTheCatalogueFromBeingRead()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithPageCircle>(azure, "");
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, "Open front page", "Page in a circle", "Staff page in a circle");

        Assert.Equal([Translated("Open front page"), "", ""], answers);
        Assert.False(hotel.Services.GetRequiredService<KnownTexts>().IsLoading);
    }

    [Fact]
    public async Task TheWarningAboutTooManyTextsStaysWhenALaterFileFails()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        // One text more than the 16,000,000 characters that the plugin holds.
        var full = files.Texts("/full.json", Numbered(TextCollection.MostCharacters / 4000 + 1, 4000));
        files.Add("/broken.json", "").Status = 500;
        await using var hotel = await TextHotels.StartAsync(azure, $"{full} {files.Address("/broken.json")}");

        await hotel.PassMinutesAsync(12);

        Assert.Equal(2, files.RequestsFor("/broken.json"));
        Assert.Single(hotel.Warnings(), line => line.Contains("more texts than the plugin can hold"));
    }
}
