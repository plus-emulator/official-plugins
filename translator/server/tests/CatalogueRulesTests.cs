using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>A catalogue with a page that needs a club level, pages below it and an open page.</summary>
public abstract class PluginWithClubPage(int level) : TranslatorPlugin
{
    public static readonly string[] OpenTexts = ["Open front page", "Welcome everyone.", "Words of both pages"];

    public static readonly string[] ClubTexts =
    [
        "Club corner", "Only for the members.", "Club child page", "Child of the club page.", "Club grandchild", "Grandchild of the club page.",
    ];

    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(
            // A page can come before the pages above it.
            new CatalogPageInfo(5, 3, "Club grandchild", ["Grandchild of the club page."]),
            new CatalogPageInfo(1, -1, "Open front page", ["Welcome everyone.", "Words of both pages"]),
            new CatalogPageInfo(2, -1, "Club corner", ["Only for the members.", "Words of both pages"], RequiredClubLevel: level),
            new CatalogPageInfo(3, 2, "Club child page", ["Child of the club page."]));

        return base.StartAsync(context, cancellation);
    }
}

public sealed class PluginWithClubPage1() : PluginWithClubPage(1);

public sealed class PluginWithClubPage2() : PluginWithClubPage(2);

/// <summary>A catalogue with pages that are switched off, and pages below them.</summary>
public sealed class PluginWithSwitchedOffPages : TranslatorPlugin
{
    public static readonly string[] KnownTexts =
    [
        "Closed corner", "Open page below a closed one", "Still open to read.", "Closed child page", "Words of an open page too",
    ];

    public static readonly string[] UnknownTexts =
    [
        "Words of a closed page.", "Child of a closed page.",
        "Staff page below a closed one", "Staff words below.",
        "Club page below a closed one", "Club words below.",
        "Closed staff corner", "Closed staff words.", "Page below a closed staff page",
        "Closed club corner", "Closed club words.", "Page below a closed club page",
    ];

    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(
            new CatalogPageInfo(2, -1, "Closed corner", ["Words of a closed page.", "Words of an open page too"], IsSwitchedOn: false),
            new CatalogPageInfo(3, 2, "Open page below a closed one", ["Still open to read.", "Words of an open page too"]),
            new CatalogPageInfo(4, 2, "Closed child page", ["Child of a closed page."], IsSwitchedOn: false),
            new CatalogPageInfo(5, 2, "Staff page below a closed one", ["Staff words below."], "catalog.staff"),
            new CatalogPageInfo(6, 2, "Club page below a closed one", ["Club words below."], RequiredClubLevel: 1),
            new CatalogPageInfo(7, -1, "Closed staff corner", ["Closed staff words."], "catalog.staff", false),
            new CatalogPageInfo(8, 7, "Page below a closed staff page", []),
            new CatalogPageInfo(9, -1, "Closed club corner", ["Closed club words."], IsSwitchedOn: false, RequiredClubLevel: 2),
            new CatalogPageInfo(10, 9, "Page below a closed club page", []));

        return base.StartAsync(context, cancellation);
    }
}

/// <summary>A catalogue with two pages, so that one text of it can wait while another goes out.</summary>
public sealed class PluginWithTwoCataloguePages : TranslatorPlugin
{
    public static readonly string First = Letters('a', 20);
    public static readonly string Second = Letters('b', 20);

    public static CatalogPageInfo FirstPage => new(1, -1, "Front page here", [First]);

    public static CatalogPageInfo SecondPage => new(2, -1, "Other page here", [Second]);

    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (ICatalog)builder.Services.Last(service => service.ServiceType == typeof(ICatalog)).ImplementationInstance!;
        builder.Services.AddSingleton<ICatalog>(new BreakableCatalog(hotel));
        base.Configure(builder);
    }

    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(FirstPage, SecondPage);

        return base.StartAsync(context, cancellation);
    }
}

/// <summary>Which pages of the catalogue have texts that can be translated, and what happens when the catalogue cannot be read.</summary>
public sealed class CatalogueRulesTests
{
    private const string FileText = "Words of a file";

    private static string Translated(string text) => $"[de] {text}";

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TheTextsOfAPageThatNeedsAClubLevelAndOfThePagesBelowItAreNotKnown(int level)
    {
        await using var azure = new FakeAzure();
        await using var hotel = level == 1
            ? await TextHotels.StartAsync<PluginWithClubPage1>(azure, "")
            : await TextHotels.StartAsync<PluginWithClubPage2>(azure, "");
        await hotel.SaveAsync("de", "Only for the members.", "Nur für Mitglieder.");
        var hans = await hotel.JoinAsync("Hans", "de");

        var answers = await hotel.TranslateTextsAsync(hans, PluginWithClubPage.ClubTexts);

        Assert.Equal(PluginWithClubPage.ClubTexts.Select(_ => ""), answers);
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(PluginWithClubPage.OpenTexts.Select(Translated), await hotel.TranslateTextsAsync(hans, PluginWithClubPage.OpenTexts));
        Assert.Equal(PluginWithClubPage.OpenTexts.Order(), azure.SentTexts().Order());
    }

    [Fact]
    public async Task APageThatIsSwitchedOffHasOnlyItsCaptionKnownAndThePagesBelowItCountByThemselves()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithSwitchedOffPages>(azure, "");
        await hotel.SaveAsync("de", "Words of a closed page.", "Wörter einer geschlossenen Seite.");
        var hans = await hotel.JoinAsync("Hans", "de");

        var unknown = await hotel.TranslateTextsAsync(hans, PluginWithSwitchedOffPages.UnknownTexts);

        Assert.Equal(PluginWithSwitchedOffPages.UnknownTexts.Select(_ => ""), unknown);
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(PluginWithSwitchedOffPages.KnownTexts.Select(Translated), await hotel.TranslateTextsAsync(hans, PluginWithSwitchedOffPages.KnownTexts));
        Assert.Equal(PluginWithSwitchedOffPages.KnownTexts.Order(), azure.SentTexts().Order());
    }

    [Theory]
    [InlineData("switched off")]
    [InlineData("club")]
    public async Task APageThatIsClosedLaterIsNoLongerKnownAsBefore(string change)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync(azure, "");
        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Summer chairs", ["For warm days."]), new CatalogPageInfo(4, 3, "Beach chairs", []));
        await hotel.PassMinutesAsync(2);
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs"), Translated("For warm days."), Translated("Beach chairs")],
            await hotel.TranslateTextsAsync(hans, "Summer chairs", "For warm days.", "Beach chairs"));

        hotel.LoadCatalog(
            change == "club"
                ? new CatalogPageInfo(3, -1, "Summer chairs", ["For warm days."], RequiredClubLevel: 1)
                : new CatalogPageInfo(3, -1, "Summer chairs", ["For warm days."], IsSwitchedOn: false),
            new CatalogPageInfo(4, 3, "Beach chairs", []));
        await hotel.PassMinutesAsync(2);

        var gina = await hotel.JoinAsync("Gina", "de");
        string[] expected = change == "club" ? ["", "", ""] : [Translated("Summer chairs"), "", Translated("Beach chairs")];
        Assert.Equal(expected, await hotel.TranslateTextsAsync(gina, "Summer chairs", "For warm days.", "Beach chairs"));
    }

    [Theory]
    [InlineData("pages", "too large")]
    [InlineData("pages", "not available")]
    [InlineData("pages", "unexpected")]
    [InlineData("revision", "not available")]
    public async Task WhileTheCatalogueCannotBeReadItsTextsAreNotKnownAndTheTextsOfFilesStay(string call, string kind)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync<PluginWithBreakableCatalog>(azure, files.Texts("/texts.json", FileText));
        var catalogue = (BreakableCatalog)hotel.Services.GetRequiredService<ICatalog>();
        CatalogPageInfo page = new(3, -1, "Summer chairs", ["For warm days.", FileText]);
        hotel.LoadCatalog(page);
        await hotel.PassMinutesAsync(2);
        await hotel.SaveAsync("de", "For warm days.", "Für warme Tage.");
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs"), "Für warme Tage."], await hotel.TranslateTextsAsync(hans, "Summer chairs", "For warm days."));

        Exception error = kind switch
        {
            "too large" => new PluginCallException(CallError.Invalid, "A page is too large."),
            "not available" => new PluginCallException(CallError.Unavailable, "The catalogue is not available."),
            _ => new InvalidOperationException("The catalogue broke."),
        };

        if (call == "pages") {
            catalogue.PagesError = error;
            hotel.LoadCatalog(page);
        }
        else {
            catalogue.RevisionError = error;
        }

        await hotel.PassMinutesAsync(2);

        var kurt = await hotel.JoinAsync("Kurt", "de");
        var answers = await hotel.TranslateTextsAsync(kurt, "Summer chairs", "For warm days.", FileText, "Not a text of the hotel");

        Assert.Equal([null, null, Translated(FileText), null], answers);
        Assert.Equal(["Summer chairs", FileText], azure.SentTexts());

        (catalogue.PagesError, catalogue.RevisionError) = (null, null);
        hotel.LoadCatalog(page);
        await hotel.PassMinutesAsync(2);

        Assert.Equal([Translated("Summer chairs"), "Für warme Tage.", ""],
            await hotel.TranslateTextsAsync(kurt, "Summer chairs", "For warm days.", "Not a text of the hotel"));
    }

    [Fact]
    public async Task ALoadOfTheCatalogueThatEndsUnexpectedlyForgetsItsTextsUntilItIsReadAgain()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithFailingQueue>(azure, "");
        var queue = (FailingQueue)hotel.Services.GetRequiredService<IPluginQueue>();
        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Summer chairs", []));
        await hotel.PassMinutesAsync(2);
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal([Translated("Summer chairs")], await hotel.TranslateTextsAsync(hans, "Summer chairs"));

        // The load hands what it read to the queue, and that fails.
        hotel.LoadCatalog(new CatalogPageInfo(3, -1, "Winter chairs", []));
        queue.FailNextPost();
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await hotel.SettleThroughErrorsAsync();
        Assert.Equal(1, queue.Failed);

        var kurt = await hotel.JoinAsync("Kurt", "de");
        Assert.Equal([null], await hotel.TranslateTextsAsync(kurt, "Summer chairs"));

        await hotel.PassMinutesAsync(2);

        Assert.Equal([Translated("Winter chairs"), ""], await hotel.TranslateTextsAsync(kurt, "Winter chairs", "Summer chairs"));
    }

    [Theory]
    [InlineData("staff")]
    [InlineData("club")]
    [InlineData("switched off")]
    [InlineData("catalogue not read")]
    public async Task ATextThatWaitsForItsCallAndIsNotKnownAnyMoreIsForgottenAndCostsNothing(string change)
    {
        var (first, second, third) = (PluginWithTwoCataloguePages.First, PluginWithTwoCataloguePages.Second, Letters('c', 20));
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        // Hotel texts get half of the minute, so one of these texts goes out in a minute.
        await using var hotel = await TextHotels.StartAsync<PluginWithTwoCataloguePages>(azure, files.Texts("/texts.json", third), ("characters_per_minute", "40"));
        var catalogue = (BreakableCatalog)hotel.Services.GetRequiredService<ICatalog>();
        var hans = await hotel.JoinAsync("Hans", "de");
        var kurt = await hotel.JoinAsync("Kurt", "de");
        // The plugin looks for a new catalogue a minute after its start, before the minute of the first call ends.
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(29));
        await hotel.AskAsync(hans, first, second, third);
        await hotel.SettleTextsAsync();
        Assert.Equal([first], azure.SentTexts());

        var (secondPage, secondCaption) = (PluginWithTwoCataloguePages.SecondPage, "Other page here");

        switch (change) {
            case "staff":
                hotel.LoadCatalog(PluginWithTwoCataloguePages.FirstPage, new CatalogPageInfo(2, -1, secondCaption, [second], "catalog.staff"));
                break;
            case "club":
                hotel.LoadCatalog(PluginWithTwoCataloguePages.FirstPage, new CatalogPageInfo(2, -1, secondCaption, [second], RequiredClubLevel: 1));
                break;
            case "switched off":
                hotel.LoadCatalog(PluginWithTwoCataloguePages.FirstPage, new CatalogPageInfo(2, -1, secondCaption, [second], IsSwitchedOn: false));
                break;
            default:
                catalogue.PagesError = new PluginCallException(CallError.Unavailable, "The catalogue is not available.");
                hotel.LoadCatalog(PluginWithTwoCataloguePages.FirstPage, secondPage);
                break;
        }

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(31));
        await hotel.SettleTextsAsync();
        Assert.Equal([change == "catalogue not read" ? null : ""], await hotel.TranslateTextsAsync(kurt, second));
        Assert.Equal([first], azure.SentTexts());

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(40));
        await hotel.SettleTextsAsync();

        // The text of the file that waited behind it still goes out.
        Assert.Equal([first, third], azure.SentTexts());
        Assert.DoesNotContain(hans.TextAnswers(), answer => answer.Hash == HashOf(second));
        await hotel.PassMinutesAsync(1);
        Assert.Equal((40, 2), await hotel.UsageAsync());

        catalogue.PagesError = null;
        hotel.LoadCatalog(PluginWithTwoCataloguePages.FirstPage, secondPage);
        await hotel.PassMinutesAsync(3);

        Assert.Equal([first, third], azure.SentTexts());
        Assert.Equal([Translated(second)], await hotel.TranslateTextsAsync(hans, second));
    }
}
