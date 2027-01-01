using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>A plugin that starts with these saved rows of the count.</summary>
public sealed class PluginWithSavedRows : TranslatorPlugin
{
    public static readonly AsyncLocal<(UsageRow? Month, DayUsageRow? Day)> Rows = new();

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var storage = context.Services.GetRequiredService<IStorage>();
        var (month, day) = Rows.Value;

        if (month != null) {
            await storage.Table<UsageRow>().UpsertAsync(month);
        }

        if (day != null) {
            await storage.Table<DayUsageRow>().UpsertAsync(day);
        }

        await base.StartAsync(context, cancellation);
    }
}

/// <summary>What the plugin makes of a saved count that cannot be right or that is very large.</summary>
public sealed class SavedCountTests
{
    private const string Door = "Open the door";
    private const string Window = "Close the window";
    private const string ThisMonth = "2026-12";
    private const string Today = "2026-12-31";

    /// <summary>A count from this number on is used up for every limit.</summary>
    private const long UsedUp = long.MaxValue / 4;
    private const string MonthUsedUp = "Chat translation: at the limit in monthly_characters.";
    private const string DayUsedUp = "Chat translation: at the limit in daily_characters.";

    private static readonly DateTimeOffset BeforeNewYear = new(2026, 12, 31, 23, 59, 0, TimeSpan.Zero);

    private sealed record World(FakeAzure Azure, TextServer Files, FakeHotel Hotel, FakePlayer Frank, FakePlayer Hans) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Hotel.DisposeAsync();
            await Files.DisposeAsync();
            await Azure.DisposeAsync();
        }
    }

    private static UsageRow Month(long characters, long textCharacters, long calls = 1) =>
        new() { Month = ThisMonth, Characters = characters, TextCharacters = textCharacters, Calls = calls };

    private static DayUsageRow Day(long characters, long textCharacters) => new() { Day = Today, Characters = characters, TextCharacters = textCharacters };

    private static async Task<World> StartAsync(UsageRow? month, DayUsageRow? day, long monthly = 0, long daily = 0, long uiDaily = 0)
    {
        PluginWithSavedRows.Rows.Value = (month, day);
        var (azure, files) = (new FakeAzure(), new TextServer());
        var hotel = await Hotels.StartAsync<PluginWithSavedRows>(azure, BeforeNewYear, ("mode", "Both"), ("text_files", files.Texts("/texts.json", Door, Window)),
            ("monthly_characters", $"{monthly}"), ("daily_characters", $"{daily}"), ("ui_daily_characters", $"{uiDaily}"));
        await hotel.SettleTextsAsync();

        return new World(azure, files, hotel, await hotel.JoinAsync("Frank", "en"), await hotel.JoinAsync("Hans", "de"));
    }

    private static async Task<bool> ChatIsTranslatedAsync(World world, string line)
    {
        var before = world.Hans.Lines().Count;
        await world.Hotel.ChatAsync(world.Frank, line);

        return world.Hans.Lines().Count > before;
    }

    private static async Task<bool> TextIsTranslatedAsync(World world, string text) =>
        (await world.Hotel.TranslateTextsAsync(world.Hans, text)).Single() == $"[de] {text}";

    private static async Task<string> StatusOfAsync(World world) => await world.Hotel.StatusAsync(await world.Hotel.StaffAsync());

    /// <summary>The month and the day end, and both kinds of translation work again.</summary>
    private static async Task WorksAgainTomorrowAsync(World world)
    {
        await world.Hotel.AdvanceAsync(TimeSpan.FromMinutes(2));

        Assert.True(await ChatIsTranslatedAsync(world, "Good morning"));
        Assert.True(await TextIsTranslatedAsync(world, Window));
    }

    [Theory]
    [InlineData(-200_000, 0, 1)]
    [InlineData(long.MinValue, 0, 1)]
    [InlineData(10, -1, 1)]
    [InlineData(10, 0, -1)]
    [InlineData(10, 11, 1)]
    public async Task AnImpossibleMonthCountsAsUsedUpAndIsWarnedAboutOnce(long characters, long textCharacters, long calls)
    {
        await using var world = await StartAsync(Month(characters, textCharacters, calls), null, monthly: 1000);

        Assert.Contains(MonthUsedUp, await StatusOfAsync(world));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello again"));
        Assert.False(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);
        var warning = Assert.Single(world.Hotel.Warnings());
        Assert.Contains(ThisMonth, warning);
        Assert.DoesNotContain(Today, warning);

        await WorksAgainTomorrowAsync(world);
    }

    [Theory]
    [InlineData(-200_000, 0)]
    [InlineData(long.MinValue, 0)]
    [InlineData(10, -1)]
    [InlineData(10, 11)]
    public async Task AnImpossibleDayCountsAsUsedUpAndIsWarnedAboutOnce(long characters, long textCharacters)
    {
        await using var world = await StartAsync(null, Day(characters, textCharacters), daily: 1000, uiDaily: 1000);

        Assert.Contains(DayUsedUp, await StatusOfAsync(world));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello again"));
        Assert.False(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);
        Assert.Contains(Today, Assert.Single(world.Hotel.Warnings()));

        await WorksAgainTomorrowAsync(world);
    }

    [Theory]
    [InlineData(1000, 0)]
    [InlineData(0, 1000)]
    public async Task AnImpossibleDayStopsWhatHasADayLimit(long daily, long uiDaily)
    {
        await using var world = await StartAsync(null, Day(-200_000, 0), daily: daily, uiDaily: uiDaily);

        Assert.False(daily > 0 ? await ChatIsTranslatedAsync(world, "Hello") : await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);
    }

    [Fact]
    public async Task AnImpossibleDayStopsNothingWhenNoDayHasALimit()
    {
        await using var world = await StartAsync(null, Day(-200_000, 0), monthly: 1000);

        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.True(await TextIsTranslatedAsync(world, Door));
    }

    [Theory]
    [InlineData(-200_000, 0)]
    [InlineData(long.MinValue, 0)]
    [InlineData(10, -1)]
    [InlineData(10, 11)]
    public async Task WithoutLimitsCallsStillGoOutWithImpossibleRows(long characters, long textCharacters)
    {
        await using var world = await StartAsync(Month(characters, textCharacters), Day(characters, textCharacters));

        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.True(await TextIsTranslatedAsync(world, Door));
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
    }

    [Theory]
    [InlineData("monthly_characters")]
    [InlineData("daily_characters")]
    public async Task AnImpossibleRowIsStillUsedUpWhenALimitIsSetLater(string setting)
    {
        await using var world = await StartAsync(Month(setting == "monthly_characters" ? -200_000 : 0, 0), Day(setting == "daily_characters" ? -200_000 : 0, 0));
        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));

        await world.Hotel.ChangeAsync(setting, "1000");

        Assert.False(await ChatIsTranslatedAsync(world, "Good evening"));
        Assert.Single(world.Azure.TranslateCalls);
    }

    [Fact]
    public async Task ARowWhoseHotelTextsAreAllOfItsCharactersIsTrusted()
    {
        await using var world = await StartAsync(Month(10, 10), Day(10, 10), monthly: 1000, daily: 1000, uiDaily: 1000);

        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.True(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Hotel.Warnings());
    }

    [Theory]
    [InlineData(long.MaxValue, 0)]
    [InlineData(long.MaxValue, long.MaxValue)]
    [InlineData(long.MaxValue - 1, long.MaxValue - 1)]
    public async Task AVeryLargeMonthRefusesAndNeverOverflows(long characters, long textCharacters)
    {
        await using var world = await StartAsync(Month(characters, textCharacters), null, monthly: 1000);

        // The status comes first, before any call was refused.
        Assert.Contains(MonthUsedUp, await StatusOfAsync(world));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.False(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);
    }

    [Theory]
    [InlineData(long.MaxValue)]
    [InlineData(long.MaxValue - 1)]
    public async Task AVeryLargeDayOfChatRefusesAndNeverOverflows(long characters)
    {
        await using var world = await StartAsync(null, Day(characters, 0), daily: 1000);

        Assert.Contains(DayUsedUp, await StatusOfAsync(world));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.Empty(world.Azure.TranslateCalls);
    }

    [Theory]
    [InlineData(long.MaxValue)]
    [InlineData(long.MaxValue - 1)]
    public async Task AVeryLargeDayOfHotelTextsRefusesAndNeverOverflows(long characters)
    {
        await using var world = await StartAsync(null, Day(characters, characters), uiDaily: 1000);

        Assert.False(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);
    }

    [Theory]
    [InlineData(long.MaxValue, 0)]
    [InlineData(long.MaxValue, long.MaxValue)]
    [InlineData(long.MaxValue - 1, long.MaxValue - 1)]
    public async Task WithoutLimitsCallsStillGoOutWithVeryLargeRowsAndTheCountDoesNotOverflow(long characters, long textCharacters)
    {
        await using var world = await StartAsync(Month(characters, textCharacters, long.MaxValue), Day(characters, textCharacters));

        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.True(await TextIsTranslatedAsync(world, Door));
        await world.Hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        await world.Hotel.StopAsync();

        var month = await world.Hotel.Storage.Table<UsageRow>().GetAsync(ThisMonth);
        var day = await world.Hotel.Storage.Table<DayUsageRow>().GetAsync(Today);
        Assert.NotNull(month);
        Assert.NotNull(day);
        Assert.InRange(month.Characters, characters, long.MaxValue);
        Assert.InRange(month.TextCharacters, textCharacters, month.Characters);
        Assert.Equal(long.MaxValue, month.Calls);
        Assert.InRange(day.Characters, characters, long.MaxValue);
        Assert.InRange(day.TextCharacters, textCharacters, day.Characters);
    }

    [Theory]
    [InlineData(UsedUp - 1, 1000)]
    [InlineData(UsedUp, 1000)]
    [InlineData(UsedUp, long.MaxValue)]
    [InlineData(long.MaxValue, long.MaxValue)]
    public async Task AMonthThatIsTooLargeForALimitRefusesChatAndHotelTexts(long characters, long limit)
    {
        await using var world = await StartAsync(Month(characters, 0), null, monthly: limit);

        Assert.Contains(MonthUsedUp, await StatusOfAsync(world));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.False(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheCallThatBringsAMonthToTheLargestUsableCountUsesItUp(bool chatFirst)
    {
        await using var world = await StartAsync(Month(UsedUp - 1, 0), null, monthly: long.MaxValue);

        Assert.True(chatFirst ? await ChatIsTranslatedAsync(world, "Hello") : await TextIsTranslatedAsync(world, Door));

        Assert.False(await ChatIsTranslatedAsync(world, "Good evening"));
        Assert.False(await TextIsTranslatedAsync(world, Window));
        Assert.Single(world.Azure.TranslateCalls);
    }

    [Fact]
    public async Task AMonthBelowTheLargestUsableCountWorksWithTheLargestLimit()
    {
        await using var world = await StartAsync(Month(UsedUp - 1000, 0), null, monthly: long.MaxValue);

        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.True(await TextIsTranslatedAsync(world, Door));
    }

    [Theory]
    [InlineData(UsedUp - 1, 0, 1000)]
    [InlineData(UsedUp, UsedUp - 10, 1000)]
    [InlineData(UsedUp, 0, long.MaxValue)]
    [InlineData(long.MaxValue, long.MaxValue - 99_995, 100_000)]
    [InlineData(long.MaxValue, long.MaxValue, 1000)]
    public async Task ADayThatIsTooLargeForALimitRefusesChat(long characters, long textCharacters, long limit)
    {
        await using var world = await StartAsync(null, Day(characters, textCharacters), daily: limit);

        Assert.Contains(DayUsedUp, await StatusOfAsync(world));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.Empty(world.Azure.TranslateCalls);
    }

    [Theory]
    [InlineData(UsedUp - 1, UsedUp - 11, 1000)]
    [InlineData(UsedUp - 1000, 0, long.MaxValue)]
    public async Task ADayOfChatBelowTheLargestUsableCountCountsAsUsual(long characters, long textCharacters, long limit)
    {
        await using var world = await StartAsync(null, Day(characters, textCharacters), daily: limit);

        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));
    }

    [Theory]
    [InlineData(UsedUp, 0, 1000)]
    [InlineData(UsedUp, 0, long.MaxValue)]
    [InlineData(UsedUp, UsedUp - 10, long.MaxValue)]
    [InlineData(long.MaxValue, 0, 1000)]
    public async Task ADayThatIsTooLargeForALimitRefusesHotelTexts(long characters, long textCharacters, long limit)
    {
        await using var world = await StartAsync(null, Day(characters, textCharacters), uiDaily: limit);

        Assert.False(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);
    }

    [Theory]
    [InlineData(UsedUp - 1, 1000)]
    [InlineData(UsedUp - 1000, long.MaxValue)]
    public async Task ADayOfHotelTextsBelowTheLargestUsableCountCountsAsUsual(long characters, long limit)
    {
        await using var world = await StartAsync(null, Day(characters, 0), uiDaily: limit);

        Assert.True(await TextIsTranslatedAsync(world, Door));
    }

    [Theory]
    [InlineData(UsedUp - 1)]
    [InlineData(UsedUp)]
    public async Task WithoutLimitsCallsStillGoOutAtTheLargestUsableCount(long characters)
    {
        await using var world = await StartAsync(Month(characters, 0), Day(characters, 0));

        Assert.True(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.True(await TextIsTranslatedAsync(world, Door));
    }

    [Theory]
    [InlineData("month")]
    [InlineData("day")]
    public async Task AnImpossibleRowAlsoStopsWithTheLargestLimit(string row)
    {
        var limit = long.MaxValue;
        await using var world = row == "month"
            ? await StartAsync(Month(-200_000, 0), null, monthly: limit)
            : await StartAsync(null, Day(-200_000, 0), daily: limit, uiDaily: limit);

        Assert.Contains(row == "month" ? MonthUsedUp : DayUsedUp, await StatusOfAsync(world));
        Assert.False(await ChatIsTranslatedAsync(world, "Hello"));
        Assert.False(await TextIsTranslatedAsync(world, Door));
        Assert.Empty(world.Azure.TranslateCalls);

        await WorksAgainTomorrowAsync(world);
    }
}
