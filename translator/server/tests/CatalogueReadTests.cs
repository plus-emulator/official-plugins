using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>The catalogue of the hotel, which a test can break and repair.</summary>
public sealed class BreakableCatalog(ICatalog hotel) : ICatalog
{
    public Exception? PagesError { get; set; }

    public Exception? RevisionError { get; set; }

    public ValueTask<CatalogPages> PagesAsync() => PagesError is { } error ? ValueTask.FromException<CatalogPages>(error) : hotel.PagesAsync();

    public ValueTask<int> RevisionAsync() => RevisionError is { } error ? ValueTask.FromException<int>(error) : hotel.RevisionAsync();
}

public sealed class PluginWithBreakableCatalog : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (ICatalog)builder.Services.Last(service => service.ServiceType == typeof(ICatalog)).ImplementationInstance!;
        builder.Services.AddSingleton<ICatalog>(new BreakableCatalog(hotel));
        base.Configure(builder);
    }
}

public sealed class CatalogueReadTests
{
    private const string PageName = "Secret summer chairs";

    /// <summary>The message of an error can have a text of the hotel, which must not reach the log.</summary>
    private static Exception ErrorOf(string kind) => kind switch
    {
        "too large" => new PluginCallException(CallError.Invalid, $"The page '{PageName}' is too large."),
        "not available" => new PluginCallException(CallError.Unavailable, $"The page '{PageName}' is not available."),
        _ => new InvalidOperationException($"The page '{PageName}' broke."),
    };

    private static List<string> CatalogueWarnings(FakeHotel hotel) =>
        hotel.Warnings().Where(warning => warning.Contains("catalogue", StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>The last line of <c>:translator</c>.</summary>
    private static async Task<string> TextsLineAsync(FakeHotel hotel, FakePlayer staff) => (await hotel.StatusAsync(staff)).Split('\n').Last();

    /// <summary>The hotel loads another catalogue, and the plugin gets some minutes to read it.</summary>
    private static async Task LoadAndReadAsync(FakeHotel hotel, string caption)
    {
        hotel.LoadCatalog(new CatalogPageInfo(3, -1, caption, [PageName]));
        await hotel.PassMinutesAsync(5);
    }

    [Theory]
    [InlineData("pages", "too large")]
    [InlineData("pages", "not available")]
    [InlineData("pages", "unexpected")]
    [InlineData("revision", "not available")]
    public async Task ACatalogueThatCannotBeReadIsNamedInTheStatusAndWarnedOnceUntilItWorksAgain(string call, string kind)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithBreakableCatalog>(azure, "");
        var catalogue = (BreakableCatalog)hotel.Services.GetRequiredService<ICatalog>();
        var staff = await hotel.StaffAsync();
        Assert.DoesNotContain("Not read:", await TextsLineAsync(hotel, staff));

        Break();
        await LoadAndReadAsync(hotel, "Winter chairs");

        var warning = Assert.Single(CatalogueWarnings(hotel));
        Assert.DoesNotContain(PageName, warning);
        Assert.EndsWith(" Not read: the catalogue", await TextsLineAsync(hotel, staff));

        (catalogue.PagesError, catalogue.RevisionError) = (null, null);
        await LoadAndReadAsync(hotel, "Spring chairs");

        Assert.DoesNotContain("Not read:", await TextsLineAsync(hotel, staff));
        Assert.Single(CatalogueWarnings(hotel));
        var hans = await hotel.JoinAsync("Hans", "de");
        Assert.Equal(["[de] Spring chairs"], await hotel.TranslateTextsAsync(hans, "Spring chairs"));

        Break();
        await LoadAndReadAsync(hotel, "Autumn chairs");

        Assert.Equal(2, CatalogueWarnings(hotel).Count);
        Assert.EndsWith(" Not read: the catalogue", await TextsLineAsync(hotel, staff));

        void Break()
        {
            if (call == "pages") {
                catalogue.PagesError = ErrorOf(kind);
            }
            else {
                catalogue.RevisionError = ErrorOf(kind);
            }
        }
    }

    [Fact]
    public async Task TheStatusNamesTheCatalogueAfterTheFilesThatAreNotRead()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var missing = files.Address("/missing.json");
        await using var hotel = await TextHotels.StartAsync<PluginWithBreakableCatalog>(azure, missing);
        var catalogue = (BreakableCatalog)hotel.Services.GetRequiredService<ICatalog>();
        var staff = await hotel.StaffAsync();

        catalogue.PagesError = ErrorOf("too large");
        await LoadAndReadAsync(hotel, "Winter chairs");

        Assert.EndsWith($" Not read: {missing}, the catalogue", await TextsLineAsync(hotel, staff));
    }

    [Fact]
    public async Task AHotelWithoutACatalogueFromTheStartNamesItInTheStatusAndWarnsOnce()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await TextHotels.StartAsync<PluginWithoutCatalogue>(azure, "");
        var staff = await hotel.StaffAsync();

        await hotel.PassMinutesAsync(5);

        Assert.Single(CatalogueWarnings(hotel));
        Assert.EndsWith(" Not read: the catalogue", await TextsLineAsync(hotel, staff));
    }
}
