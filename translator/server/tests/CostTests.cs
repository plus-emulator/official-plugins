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
    public async Task TheSavedUsageCountsCodePointsForEachTargetLanguage()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hi 😀😀");
        await hotel.AdvanceAsync(SaveTime);
        Assert.Equal((10, 1), await hotel.UsageAsync());

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");
        await hotel.AdvanceAsync(SaveTime);
        Assert.Equal((20, 2), await hotel.UsageAsync());
    }

    [Fact]
    public async Task TheUsageIsSavedWhenThePluginStopsAndFollowsTheMeteredUsageHeader()
    {
        await using var azure = new FakeAzure { MeteredUsage = "77" };
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.StopAsync();

        Assert.Equal((77, 1), await hotel.UsageAsync());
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

        await hotel.ChatAsync(frank, "Hello");
        Assert.Empty(azure.TranslateCalls);

        await hotel.ChatAsync(frank, "Hi");
        Assert.Equal(["[de] Hi"], hans.Translated());
    }

    [Fact]
    public async Task TheMeteredUsageCountsTowardTheMonthlyLimit()
    {
        await using var azure = new FakeAzure { MeteredUsage = "100" };
        await using var hotel = await Hotels.StartAsync(azure, ("monthly_characters", "100"));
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

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hi");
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
