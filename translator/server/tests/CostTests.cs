using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

public sealed class CostTests
{
    private static readonly TimeSpan SaveTime = TimeSpan.FromMinutes(1);

    [Fact]
    public async Task OneLineMakesOneCallWithEachNeededLanguageOnce()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        await hotel.JoinAsync("Anna", "en");
        await hotel.JoinAsync("Pierre", "fr", chat: false);
        await hotel.JoinAsync("Maria", "es", ready: false);
        await hotel.JoinAsync("Joao", "pt", room: Hotels.Garden);

        await hotel.ChatAsync(frank, "Hello");

        var call = Assert.Single(azure.TranslateCalls);
        Assert.Equal(["de", "it"], call.To.Order());
        Assert.Null(call.Query["from"]);
        Assert.Equal(["Hello"], call.Texts);
        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(["[de] Hello"], greta.Translated());
        Assert.Equal(["[it] Hello"], luca.Translated());
    }

    [Fact]
    public async Task TheSendersLanguageIsNeverAsked()
    {
        await using var azure = new FakeAzure { DetectedLanguage = "de" };
        await using var hotel = await Hotels.StartAsync(azure);
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.JoinAsync("Greta", "de");
        var frank = await hotel.JoinAsync("Frank", "en");

        await hotel.ChatAsync(hans, "Hallo");

        Assert.Equal(["en"], Assert.Single(azure.TranslateCalls).To);
        Assert.Equal(["[en] Hallo"], frank.Translated());
    }

    [Fact]
    public async Task NoCallIsMadeWhenNobodyNeedsATranslation()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.ChatAsync(frank, "Alone here");
        await hotel.JoinAsync("Anna", "en");
        await hotel.JoinAsync("Carl", "de", chat: false);
        await hotel.JoinAsync("Bob", "de", ready: false);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Empty(azure.TranslateCalls);

        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Good morning");
        Assert.Single(azure.TranslateCalls);
        Assert.Equal(["[de] Good morning"], hans.Translated());
    }

    [Fact]
    public async Task TheSameLineAgainIsSentFromMemoryAtOnce()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");
        azure.Hold();

        await hotel.SayAsync(frank, "Hello");

        Assert.Equal(["[de] Hello", "[de] Hello"], hans.Translated());
        Assert.Single(azure.TranslateCalls);
    }

    [Fact]
    public async Task TheSameLineSaidWhileItsCallRunsMakesOneCallAndBothGetAMessage()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var bob = await hotel.JoinAsync("Bob", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.Hold();

        await hotel.SayAsync(frank, "Hello");
        await hotel.SayAsync(bob, "Hello");
        await azure.WaitForTranslateCallsAsync(1);
        azure.Release();
        await hotel.SettleAsync();

        Assert.Single(azure.TranslateCalls);
        Assert.Equal([frank.Id.Value, bob.Id.Value], hans.Lines().Select(line => line.Sender.Value).Order());
        Assert.Equal(["[de] Hello", "[de] Hello"], hans.Translated());
    }

    [Theory]
    [InlineData("de", "de")]
    [InlineData("de", "DE")]
    [InlineData("pt", "pt-br")]
    [InlineData("zh-Hans", "zh")]
    public async Task ALineInTheListenersLanguageIsNotSentAndNotAskedAgain(string target, string detected)
    {
        await using var azure = new FakeAzure { DetectedLanguage = detected };
        await using var hotel = await Hotels.StartAsync(azure, ("languages", "en,de,it,pt,zh-Hans"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var listener = await hotel.JoinAsync("Hans", target);
        var luca = await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hallo");
        await hotel.ChatAsync(frank, "Hallo");

        Assert.Empty(listener.Lines());
        Assert.Equal(["[it] Hallo", "[it] Hallo"], luca.Translated());
        Assert.Single(azure.TranslateCalls);
    }

    [Fact]
    public async Task ATranslationThatEqualsTheLineIsNotSentAndNotAskedAgain()
    {
        await using var azure = new FakeAzure();
        azure.Translate("Hello", "de", "  HELLO ");
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var luca = await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Empty(hans.Lines());
        Assert.Equal(["[it] Hello", "[it] Hello"], luca.Translated());
        Assert.Single(azure.TranslateCalls);
    }

    [Theory]
    [InlineData("?")]
    [InlineData("12:30 !!!")]
    [InlineData("a")]
    [InlineData("x 9!")]
    [InlineData("😀😀 <3")]
    public async Task ALineWithFewerThanTwoLettersMakesNoCall(string text)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, text);

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());

        await hotel.ChatAsync(frank, "no");
        Assert.Equal(["[de] no"], hans.Translated());
    }

    [Theory]
    [InlineData(":sit")]
    [InlineData(":translator")]
    [InlineData(":pickall now please")]
    public async Task ALineThatStartsLikeACommandMakesNoCall(string text)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, text);

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());

        await hotel.ChatAsync(frank, "sit: now");
        Assert.Equal(["[de] sit: now"], hans.Translated());
    }

    [Fact]
    public async Task TwoWritingsOfOneLanguageAreTranslatedForEachOther()
    {
        await using var azure = new FakeAzure { DetectedLanguage = "zh-Hant" };
        await using var hotel = await Hotels.StartAsync(azure, ("languages", "en,zh-Hans"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var lin = await hotel.JoinAsync("Lin", "zh-Hans");

        await hotel.ChatAsync(frank, "你好嗎");

        Assert.Equal(["[zh-Hans] 你好嗎"], lin.Translated());
    }

    [Theory]
    [InlineData("Ça")]
    [InlineData("你好")]
    [InlineData("a 1 b")]
    public async Task ALineWithTwoLettersOfAnyScriptIsTranslated(string text)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, text);

        Assert.Equal([$"[de] {text}"], hans.Translated());
    }

    [Fact]
    public async Task ACachedLineIsFetchedAgainAfterCacheMinutes()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("cache_minutes", "1"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(59));
        await hotel.ChatAsync(frank, "Hello");
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(2, azure.TranslateCalls.Count);
        Assert.Equal(3, hans.Lines().Count);
    }

    [Fact]
    public async Task AFullCacheDropsTheOldestLine()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("cache_lines", "1"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");
        Assert.Single(azure.TranslateCalls);

        await hotel.ChatAsync(frank, "World");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(3, azure.TranslateCalls.Count);
        Assert.Equal(4, hans.Lines().Count);
    }

    [Fact]
    public async Task WithoutCacheLinesEveryLineIsAsked()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("cache_lines", "0"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(2, azure.TranslateCalls.Count);
        Assert.Equal(2, hans.Lines().Count);
    }

    [Fact]
    public async Task TheSavedUsageCountsUtf16CodeUnitsForEachTargetLanguage()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hi 😀😀");
        await hotel.AdvanceAsync(SaveTime);
        Assert.Equal((14, 1), await hotel.UsageAsync());

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.AdvanceAsync(SaveTime);
        Assert.Equal((24, 2), await hotel.UsageAsync());
    }

    [Fact]
    public async Task TheUsageIsSavedWhenThePluginStopsAndFollowsTheMeteredUsageHeader()
    {
        await using var azure = new FakeAzure { MeteredUsage = "7" };
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.StopAsync();

        Assert.Equal((7, 1), await hotel.UsageAsync());
    }

    [Fact]
    public async Task ACallThatWouldPassTheMonthlyLimitIsNotMade()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("monthly_characters", "10"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");
        await hotel.ChatAsync(frank, "Again");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(2, azure.TranslateCalls.Count);
        Assert.Equal(["[de] Hello", "[de] World", "[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task TheMonthlyLimitCountsEveryTargetLanguage()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("monthly_characters", "9"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hi");
        await hotel.ChatAsync(frank, "Hello");
        Assert.Single(azure.TranslateCalls);
        Assert.Equal(["[de] Hi"], hans.Translated());
    }

    [Fact]
    public async Task TheMeteredUsageCountsTowardTheMonthlyLimit()
    {
        await using var azure = new FakeAzure { MeteredUsage = "10" };
        await using var hotel = await Hotels.StartAsync(azure, ("monthly_characters", "10"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");

        Assert.Single(azure.TranslateCalls);
        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task ALimitOfZeroMeansNoLimit()
    {
        await using var azure = new FakeAzure { MeteredUsage = "5000000" };
        await using var hotel = await Hotels.StartAsync(azure, ("monthly_characters", "0"), ("characters_per_minute", "0"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");

        Assert.Equal(["[de] Hello", "[de] World"], hans.Translated());
    }

    [Fact]
    public async Task ANewMonthStartsAtZero()
    {
        await using var azure = new FakeAzure();
        var lastMinute = new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.Zero);
        await using var hotel = await Hotels.StartAsync(azure, lastMinute, ("monthly_characters", "5"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(2));
        await hotel.ChatAsync(frank, "World");
        await hotel.StopAsync();

        Assert.Equal(["[de] Hello", "[de] World"], hans.Translated());
        Assert.Equal((5, 1), await hotel.UsageAsync("2026-12"));
        Assert.Equal((5, 1), await hotel.UsageAsync("2027-01"));
    }

    [Fact]
    public async Task TheSavedUsageOfTheMonthStillCountsAfterARestart()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await FakeHotel.StartAsync<PluginWithSavedUsage>(options =>
        {
            options.PluginId = "translator";
            options.Classes = typeof(TranslatorPlugin).Assembly.GetTypes().Where(type => type != typeof(TranslatorPlugin)).ToList();
            Hotels.Set(options, azure, ("monthly_characters", "103"));
        });
        await hotel.SettleAsync();
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hi");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.StopAsync();

        Assert.Equal(["[de] Hi"], hans.Translated());
        Assert.Equal((102, 4), await hotel.UsageAsync());
    }

    [Fact]
    public async Task ACallThatWouldPassThePerMinuteLimitIsNotMadeAndAMinuteLaterCallsWorkAgain()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("characters_per_minute", "10"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");

        await hotel.ChatAsync(frank, "Again");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(59));
        await hotel.ChatAsync(frank, "Later");
        Assert.Equal(2, azure.TranslateCalls.Count);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Again");

        Assert.Equal(["[de] Hello", "[de] World", "[de] Again"], hans.Translated());
    }

    private static async Task<(FakePlayer Frank, FakePlayer Hans)> TalkersAsync(FakeHotel hotel) =>
        (await hotel.JoinAsync("Frank", "en"), await hotel.JoinAsync("Hans", "de"));

    private static async Task<long?> DayAsync(FakeHotel hotel, string day = "2026-12-07") =>
        (await hotel.Storage.Table<DayUsageRow>().GetAsync(day))?.Characters;

    [Fact]
    public async Task OneSpeakerIsHeldToTheirOwnSourceCharactersPerMinute()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("player_characters_per_minute", "10"));
        var (frank, hans) = await TalkersAsync(hotel);
        var bob = await hotel.JoinAsync("Bob", "en");
        await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");
        await hotel.ChatAsync(frank, "Again");
        Assert.Equal(["[de] Hello", "[de] World"], hans.Translated());
        Assert.Equal(2, azure.TranslateCalls.Count);

        await hotel.ChatAsync(bob, "Again");
        Assert.Equal(["[de] Hello", "[de] World", "[de] Again"], hans.Translated());

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(59));
        await hotel.ChatAsync(frank, "Later");
        Assert.Equal(3, azure.TranslateCalls.Count);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Later");
        Assert.Equal(["[de] Hello", "[de] World", "[de] Again", "[de] Later"], hans.Translated());
    }

    [Fact]
    public async Task ALineFromMemoryCostsTheSpeakerNothing()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("player_characters_per_minute", "10"));
        var (frank, hans) = await TalkersAsync(hotel);

        foreach (var line in new[] { "Hello", "Hello", "Hello", "World", "Again", "Hello" }) {
            await hotel.ChatAsync(frank, line);
        }

        Assert.Equal(["[de] Hello", "[de] Hello", "[de] Hello", "[de] World", "[de] Hello"], hans.Translated());
        Assert.Equal(2, azure.TranslateCalls.Count);
    }

    [Fact]
    public async Task TheLimitOfASpeakerCountsUtf16CodeUnits()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("player_characters_per_minute", "7"));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hi 😀😀");
        await hotel.ChatAsync(frank, "no");

        Assert.Equal(["[de] Hi 😀😀"], hans.Translated());
    }

    [Fact]
    public async Task AnEmojiCountsTwiceInAChatLine()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "hi 😀😀😀");
        await hotel.StopAsync();

        Assert.Equal(["[de] hi 😀😀😀"], hans.Translated());
        Assert.Equal((9, 1), await hotel.UsageAsync());
        Assert.Equal(9, await DayAsync(hotel));
    }

    [Theory]
    [InlineData("monthly_characters")]
    [InlineData("daily_characters")]
    [InlineData("characters_per_minute")]
    [InlineData("player_characters_per_minute")]
    public async Task ALineWhoseEmojiPassTheEndOfALimitIsNotSent(string setting)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "17"));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "hi 😀😀😀");
        await hotel.ChatAsync(frank, "yo 😀😀😀");

        Assert.Single(azure.TranslateCalls);
        Assert.Equal(["[de] hi 😀😀😀"], hans.Translated());
    }

    private static string LongLine(int number) => $"ab {number} ".PadRight(200, '7');

    [Fact]
    public async Task ASpeakerGets600CharactersAMinuteByDefault()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        for (var i = 0; i < 3; i++) {
            await hotel.ChatAsync(frank, LongLine(i));
        }

        await hotel.ChatAsync(frank, "no");

        Assert.Equal(3, hans.Lines().Count);
        Assert.Equal(3, azure.TranslateCalls.Count);
    }

    [Fact]
    public async Task ASpeakerLimitOfZeroMeansNoLimit()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("player_characters_per_minute", "0"));
        var (frank, hans) = await TalkersAsync(hotel);

        for (var i = 0; i < 4; i++) {
            await hotel.ChatAsync(frank, LongLine(i));
        }

        Assert.Equal(4, hans.Lines().Count);
    }

    [Fact]
    public async Task ACallThatWouldPassTheDailyLimitIsNotMadeUntilTheNextUtcDay()
    {
        await using var azure = new FakeAzure();
        var beforeMidnight = new DateTimeOffset(2026, 12, 7, 23, 58, 0, TimeSpan.Zero);
        await using var hotel = await Hotels.StartAsync(azure, beforeMidnight, ("daily_characters", "10"));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");
        await hotel.ChatAsync(frank, "Again");
        Assert.Equal(["[de] Hello", "[de] World"], hans.Translated());
        Assert.Equal(2, azure.TranslateCalls.Count);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(3));
        await hotel.ChatAsync(frank, "Again");

        Assert.Equal(["[de] Hello", "[de] World", "[de] Again"], hans.Translated());
    }

    [Fact]
    public async Task TheDailyLimitCountsEveryTargetLanguage()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("daily_characters", "9"));
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hi");
        await hotel.ChatAsync(frank, "Hello");
        Assert.Single(azure.TranslateCalls);
        Assert.Equal(["[de] Hi"], hans.Translated());
    }

    [Fact]
    public async Task TheCharactersOfTheDayAreSavedEveryMinute()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, _) = await TalkersAsync(hotel);
        await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.AdvanceAsync(SaveTime);

        Assert.Equal(10, await DayAsync(hotel));
    }

    [Fact]
    public async Task TheSavedCharactersOfTheDayStillCountAfterARestart()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithUsedDay>(azure, ("daily_characters", "99999"));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hi");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.StopAsync();

        Assert.Equal(["[de] Hi"], hans.Translated());
        Assert.Equal(PluginWithUsedDay.Used + 2, await DayAsync(hotel));
    }

    [Fact]
    public async Task TheDailyLimitIs100000ByDefault()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithUsedDay>(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hi");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hi"], hans.Translated());
    }

    [Fact]
    public async Task ADailyLimitOfZeroMeansNoLimit()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithUsedDay>(azure, ("daily_characters", "0"));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task AnIdleListenerGetsNoTranslationAndTheirLanguageIsNotAsked()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        greta.IsIdle = true;
        luca.IsIdle = true;

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["de"], Assert.Single(azure.TranslateCalls).To);
        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Empty(greta.Lines());
        Assert.Empty(luca.Lines());
    }

    [Fact]
    public async Task ALineForIdleListenersOnlyMakesNoCall()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        hans.IsIdle = true;

        await hotel.ChatAsync(frank, "Hello");
        Assert.Empty(azure.TranslateCalls);

        hans.IsIdle = false;
        await hotel.ChatAsync(frank, "Good morning");
        Assert.Equal(["[de] Good morning"], hans.Translated());
    }

    [Fact]
    public async Task AnIdleListenerGetsNoLineFromMemory()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");

        hans.IsIdle = true;
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task AListenerWhoBecomesIdleWhileTheCallRunsGetsNothing()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        var greta = await hotel.JoinAsync("Greta", "de");
        azure.Hold();

        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);
        greta.IsIdle = true;
        azure.Release();
        await hotel.SettleAsync();

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Empty(greta.Lines());
    }

    private static async Task FailOnceAsync(FakeHotel hotel, FakeAzure azure, FakePlayer sender, string kind, string line)
    {
        if (kind == "refused") {
            // Nothing listens on port 1.
            await hotel.ChangeAsync("azure_endpoint", "http://127.0.0.1:1");
            await hotel.ChatAsync(sender, line);
            await hotel.ChangeAsync("azure_endpoint", azure.Url);

            return;
        }

        if (kind == "timeout") {
            azure.Hold();
            await hotel.ChatAsync(sender, line);
            azure.Release();

            return;
        }

        azure.FailWith = int.Parse(kind);
        await hotel.ChatAsync(sender, line);
        azure.FailWith = null;
    }

    private static readonly (string, string)[] AllLimitsAt200 =
        [("monthly_characters", "200"), ("daily_characters", "200"), ("characters_per_minute", "200"), ("player_characters_per_minute", "200")];

    [Theory]
    [InlineData("400")]
    [InlineData("401")]
    [InlineData("403")]
    [InlineData("404")]
    [InlineData("429")]
    [InlineData("refused")]
    public async Task ACallThatAzureDidNotTranslateGivesItsCharactersBack(string kind)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, AllLimitsAt200);
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        var (failed, good) = (new string('a', 100), new string('b', 137));
        await FailOnceAsync(hotel, azure, frank, kind, failed);

        // These answers pause the calls. The others leave the minute open, so its limits must have the characters back too.
        if (kind is "401" or "403" or "429") {
            await hotel.AdvanceAsync(TimeSpan.FromMinutes(61));
        }

        await hotel.ChatAsync(frank, good);

        Assert.Equal([$"[de] {good}"], hans.Translated());
        var status = await hotel.StatusAsync(staff);
        Assert.Contains("137", status);
        Assert.DoesNotContain("237", status);
        await hotel.StopAsync();
        Assert.Equal(137, (await hotel.UsageAsync()).Characters);
        Assert.Equal(137, await DayAsync(hotel));
    }

    [Theory]
    [InlineData("500")]
    [InlineData("503")]
    [InlineData("timeout")]
    public async Task ACallThatAzureMayHaveTranslatedStaysCounted(string kind)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("monthly_characters", "200"), ("timeout_ms", "2000"));
        var (frank, hans) = await TalkersAsync(hotel);
        await FailOnceAsync(hotel, azure, frank, kind, new string('a', 100));

        await hotel.ChatAsync(frank, new string('b', 137));
        await hotel.StopAsync();

        Assert.Empty(hans.Lines());
        Assert.Equal(100, (await hotel.UsageAsync()).Characters);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("3")]
    [InlineData("11")]
    [InlineData("1000")]
    [InlineData("9223372036854775807")]
    public async Task TheMeteredUsageStaysBetweenTheCountedNumberAndTwiceThat(string metered)
    {
        await using var azure = new FakeAzure { MeteredUsage = metered };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, _) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");
        await hotel.StopAsync();

        Assert.InRange((await hotel.UsageAsync()).Characters, 5, 10);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("9223372036854775807")]
    public async Task AWrongMeteredUsageDoesNotBreakTheMonthlyLimit(string metered)
    {
        await using var azure = new FakeAzure { MeteredUsage = metered };
        await using var hotel = await Hotels.StartAsync(azure, ("monthly_characters", "10"));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");
        await hotel.ChatAsync(frank, "Again");
        await hotel.StopAsync();

        Assert.DoesNotContain("[de] Again", hans.Translated());
        Assert.Equal(10, (await hotel.UsageAsync()).Characters);
    }

    [Theory]
    [InlineData("  Hello there")]
    [InlineData("Hello there  ")]
    [InlineData("Hello   there")]
    public async Task ALineThatDiffersOnlyInSpacesComesFromMemory(string again)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello there");
        await hotel.ChatAsync(frank, again);

        Assert.Single(azure.TranslateCalls);
        Assert.Equal(2, hans.Lines().Count);
    }

    [Fact]
    public async Task ALineThatDiffersOnlyInSpacesJoinsTheRunningCall()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.Hold();

        await hotel.SayAsync(frank, "Hello there");
        await hotel.SayAsync(frank, " Hello  there ");
        await azure.WaitForTranslateCallsAsync(1);
        azure.Release();
        await hotel.SettleAsync();

        Assert.Single(azure.TranslateCalls);
        Assert.Equal(2, hans.Lines().Count);
    }

    [Fact]
    public async Task CaseAndPunctuationMakeAnotherLine()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, _) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "hello");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello!");

        Assert.Equal(3, azure.TranslateCalls.Count);
    }

    [Fact]
    public async Task OldLinesLeaveMemoryWithoutANewLine()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("cache_minutes", "10"));
        var (frank, _) = await TalkersAsync(hotel);
        var cache = hotel.Services.GetRequiredService<TranslationCache>();
        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(1, cache.Count);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(5));
        Assert.Equal(1, cache.Count);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(7));
        Assert.Equal(0, cache.Count);
    }

    private static ShiftedClock ClockOf(FakeHotel hotel) => (ShiftedClock)hotel.Services.GetRequiredService<TimeProvider>();

    [Theory]
    [InlineData("characters_per_minute", 1)]
    [InlineData("characters_per_minute", -1)]
    [InlineData("player_characters_per_minute", 1)]
    [InlineData("player_characters_per_minute", -1)]
    public async Task AMinuteLimitDoesNotFollowAWallClockThatIsSet(string limit, int hours)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithShiftedClock>(azure, (limit, "10"));
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");

        ClockOf(hotel).Shift = TimeSpan.FromHours(hours);
        await hotel.ChatAsync(frank, "Again");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(59));
        await hotel.ChatAsync(frank, "Later");
        Assert.Equal(2, azure.TranslateCalls.Count);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Again");

        Assert.Equal(["[de] Hello", "[de] World", "[de] Again"], hans.Translated());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task TheAgeOfALineInMemoryDoesNotFollowAWallClockThatIsSet(int hours)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithShiftedClock>(azure, ("cache_minutes", "10"));
        var (frank, _) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");

        ClockOf(hotel).Shift = TimeSpan.FromHours(hours);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(9));
        await hotel.ChatAsync(frank, "Hello");
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(2));
        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(2, azure.TranslateCalls.Count);
    }

    [Fact]
    public async Task TheDayFollowsTheWallClock()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithShiftedClock>(azure, ("daily_characters", "5"));
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");
        Assert.Equal(["[de] Hello"], hans.Translated());

        ClockOf(hotel).Shift = TimeSpan.FromDays(1);
        await hotel.ChatAsync(frank, "World");

        Assert.Equal(["[de] Hello", "[de] World"], hans.Translated());
    }

    [Fact]
    public async Task AWallClockSetBackDoesNotStartTheMonthAgain()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithShiftedClock>(azure, ("monthly_characters", "10"));
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");

        ClockOf(hotel).Shift = TimeSpan.FromDays(-40);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(2));
        await hotel.ChatAsync(frank, "Again");

        Assert.Equal(["[de] Hello", "[de] World"], hans.Translated());
    }

    private static readonly string FirstLine = new('a', 60), RefusedLine = new('b', 60), ShortLine = new('c', 10);

    /// <summary>With a limit of 100, the first line is translated and the second is refused, although the short line would still fit.</summary>
    private static async Task RefuseALineAsync(FakeHotel hotel, FakePlayer speaker)
    {
        await hotel.ChatAsync(speaker, FirstLine);
        await hotel.ChatAsync(speaker, RefusedLine);
    }

    private static async Task<string> StateLineAsync(FakeHotel hotel, FakePlayer staff) => (await hotel.StatusAsync(staff)).Split('\n')[0];

    [Theory]
    [InlineData("daily_characters")]
    [InlineData("monthly_characters")]
    public async Task AfterALineIsRefusedForALimitOnlyLinesFromMemoryAreTranslated(string setting)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "100"));
        var (frank, hans) = await TalkersAsync(hotel);
        var bob = await hotel.JoinAsync("Bob", "en");
        await RefuseALineAsync(hotel, frank);

        await hotel.ChatAsync(bob, ShortLine);
        await hotel.ChatAsync(bob, FirstLine);

        Assert.Single(azure.TranslateCalls);
        Assert.Equal([$"[de] {FirstLine}", $"[de] {FirstLine}"], hans.Translated());
    }

    [Theory]
    [InlineData("daily_characters", "day|daily")]
    [InlineData("monthly_characters", "month")]
    public async Task TheStatusShowsALimitThatRefusedALineAlthoughCharactersAreLeft(string setting, string period)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "100"));
        var (frank, _) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        await hotel.ChatAsync(frank, FirstLine);
        Assert.Contains("Chat translation: on.", await StateLineAsync(hotel, staff));

        await hotel.ChatAsync(frank, RefusedLine);

        var state = await StateLineAsync(hotel, staff);
        Assert.DoesNotContain("Chat translation: on.", state);
        Assert.Contains("limit", state, StringComparison.OrdinalIgnoreCase);
        Assert.Matches($"(?i){period}", state);
    }

    [Theory]
    [InlineData("daily_characters", "2026-12-07T23:58:00Z", 1, 2)]
    [InlineData("monthly_characters", "2026-12-30T23:58:00Z", 3, 1440)]
    public async Task AReachedLimitStaysReachedUntilItsNextUtcPeriod(string setting, string start, int minutesInThePeriod, int minutesToTheNext)
    {
        await using var azure = new FakeAzure();
        var startsAt = DateTimeOffset.Parse(start, CultureInfo.InvariantCulture);
        await using var hotel = await Hotels.StartAsync(azure, startsAt, (setting, "100"));
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        await RefuseALineAsync(hotel, frank);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(minutesInThePeriod));
        await hotel.ChatAsync(frank, ShortLine);
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(minutesToTheNext));
        await hotel.ChatAsync(frank, ShortLine);

        Assert.Equal([$"[de] {FirstLine}", $"[de] {ShortLine}"], hans.Translated());
        Assert.Contains("Chat translation: on.", await StateLineAsync(hotel, staff));
    }

    [Theory]
    [InlineData("daily_characters", "200")]
    [InlineData("daily_characters", "80")]
    [InlineData("monthly_characters", "200")]
    [InlineData("monthly_characters", "80")]
    public async Task AChangeOfTheLimitSettingEndsAReachedLimit(string setting, string value)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "100"));
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        await RefuseALineAsync(hotel, frank);
        await hotel.ChatAsync(frank, ShortLine);
        Assert.Single(azure.TranslateCalls);

        await hotel.ChangeAsync(setting, value);
        await hotel.ChatAsync(frank, ShortLine);

        Assert.Equal([$"[de] {FirstLine}", $"[de] {ShortLine}"], hans.Translated());
        Assert.Contains("Chat translation: on.", await StateLineAsync(hotel, staff));
    }

    [Theory]
    [InlineData("daily_characters", "monthly_characters", "5000")]
    [InlineData("daily_characters", "timeout_ms", "4000")]
    [InlineData("monthly_characters", "daily_characters", "5000")]
    [InlineData("monthly_characters", "timeout_ms", "4000")]
    public async Task AChangeOfAnotherSettingKeepsAReachedLimit(string setting, string other, string value)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "100"));
        var (frank, hans) = await TalkersAsync(hotel);
        await RefuseALineAsync(hotel, frank);

        await hotel.ChangeAsync(other, value);
        await hotel.ChatAsync(frank, ShortLine);

        Assert.Single(azure.TranslateCalls);
        Assert.Equal([$"[de] {FirstLine}"], hans.Translated());
    }

    [Theory]
    [InlineData("daily_characters")]
    [InlineData("monthly_characters")]
    public async Task CharactersThatAFailedCallGivesBackDoNotEndAReachedLimit(string setting)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "100"));
        var (frank, _) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        azure.Hold();
        await hotel.SayAsync(frank, FirstLine);
        await azure.WaitForTranslateCallsAsync(1);
        await hotel.SayAsync(frank, RefusedLine);
        azure.FailWith = 400;
        azure.Release();
        await hotel.SettleAsync();
        azure.FailWith = null;

        await hotel.ChatAsync(frank, ShortLine);

        Assert.Single(azure.TranslateCalls);
        Assert.DoesNotContain("Chat translation: on.", await StateLineAsync(hotel, staff));
    }

    [Theory]
    [InlineData("characters_per_minute")]
    [InlineData("player_characters_per_minute")]
    public async Task ALineRefusedForAMinuteLimitLeavesTheStateOn(string setting)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "100"));
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        await RefuseALineAsync(hotel, frank);
        Assert.Single(azure.TranslateCalls);

        Assert.Contains("Chat translation: on.", await StateLineAsync(hotel, staff));
        await hotel.ChatAsync(frank, ShortLine);

        Assert.Equal([$"[de] {FirstLine}", $"[de] {ShortLine}"], hans.Translated());
    }
}

/// <summary>A plugin that starts with the usage row that an earlier run saved.</summary>
public sealed class PluginWithSavedUsage : TranslatorPlugin
{
    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var storage = context.Services.GetRequiredService<IStorage>();
        await storage.Table<UsageRow>().UpsertAsync(new UsageRow { Month = "2026-12", Characters = 100, Calls = 3 });
        await base.StartAsync(context, cancellation);
    }
}
