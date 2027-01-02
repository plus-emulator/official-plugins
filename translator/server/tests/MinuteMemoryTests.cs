using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>Azure for hotel texts, which answers at once and keeps no reference to its answers.</summary>
public sealed class ForgettingTextAzure(TimeProvider clock) : AzureTranslator(clock)
{
    /// <summary>Each answer and the list of its translations, by a reference that does not keep them.</summary>
    public List<WeakReference> Answers { get; } = [];

    public override Task<TranslateReply> TranslateTextsAsync(Connection connection, IReadOnlyList<string> texts, string from, string to, TimeSpan timeout)
    {
        var translations = texts.Select(text => $"[{to}] {text}").ToList();
        var reply = new TranslateReply(CallResult.Done) { HotelTexts = translations };

        lock (Answers) {
            Answers.Add(new WeakReference(reply));
            Answers.Add(new WeakReference(translations));
        }

        return Task.FromResult(reply);
    }
}

public sealed class PluginWithForgettingAzure : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        base.Configure(builder);
        builder.Services.AddSingleton<AzureTranslator>(services => new ForgettingTextAzure(services.GetRequiredService<TimeProvider>()));
    }
}

/// <summary>The plugin counts the calls of the last minute. That count must not keep what Azure answered.</summary>
public sealed class MinuteMemoryTests
{
    private const string Door = "Open the door";
    private const string Window = "Close the window";

    [Fact]
    public async Task ACallThatEndedKeepsNoTranslationForTheCountOfTheMinute()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync<PluginWithForgettingAzure>(azure, files.Texts("/texts.json", Door, Window));
        var answers = ((ForgettingTextAzure)hotel.Services.GetRequiredService<AzureTranslator>()).Answers;
        var hans = await hotel.JoinAsync("Hans", "de");
        var budget = hotel.Services.GetRequiredService<Budget>();
        var room = budget.TextRoom;

        Assert.Equal([$"[de] {Door}"], await hotel.TranslateTextsAsync(hans, Door));
        Assert.Equal([$"[de] {Window}"], await hotel.TranslateTextsAsync(hans, Window));

        for (var pass = 0; pass < 20 && answers.Any(answer => answer.IsAlive); pass++) {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(20);
        }

        Assert.Equal(4, answers.Count);
        Assert.All(answers, answer => Assert.False(answer.IsAlive, "The plugin still keeps an answer of Azure."));

        // Both calls are still in the count of this minute.
        Assert.Equal(room - Door.Length - Window.Length, budget.TextRoom);
    }
}
