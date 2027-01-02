using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

public sealed class HearingTests
{
    private sealed class NoContext : EventContext
    {
        public override CancellationToken Cancellation => CancellationToken.None;
    }

    // The fake hotel cannot leave a whisper's target or the speaker out, so the event goes to the handler itself.
    private static async Task ChattedAsync(FakeHotel hotel, PlayerChatted chat)
    {
        await hotel.Services.GetRequiredService<Translations>().HandleAsync(chat, new NoContext());
        await hotel.SettleAsync();
    }

    [Theory]
    [InlineData(ChatKind.Talk)]
    [InlineData(ChatKind.Shout)]
    public async Task OnlyThePlayersWhoHeardALineGetItsTranslation(ChatKind kind)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        var paul = await hotel.JoinAsync("Paul", "fr");

        await hotel.SayAsync(frank, "Hello", kind, [hans, luca]);
        await hotel.SettleAsync();

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(["[it] Hello"], luca.Translated());
        Assert.Empty(paul.Lines());
        Assert.Equal(["de", "it"], Assert.Single(azure.TranslateCalls).To.Order());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        Assert.Equal((10, 1), await hotel.UsageAsync());
    }

    [Fact]
    public async Task ALineHeardOnlyByPlayersWithTheSpeakersLanguageMakesNoCall()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var anna = await hotel.JoinAsync("Anna", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.SayAsync(frank, "Hello", ChatKind.Talk, [anna]);
        await hotel.SettleAsync();

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());

        await hotel.ChatAsync(frank, "Good morning");
        Assert.Equal(["[de] Good morning"], hans.Translated());
    }

    [Fact]
    public async Task ALineFromMemoryAlsoGoesOnlyToThePlayersWhoHeardIt()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        await hotel.ChatAsync(frank, "Hello");

        await hotel.SayAsync(frank, "Hello", ChatKind.Talk, [greta]);
        await hotel.SettleAsync();

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(["[de] Hello", "[de] Hello"], greta.Translated());
        Assert.Single(azure.TranslateCalls);
    }

    [Fact]
    public async Task AWhisperThatItsTargetDidNotGetIsNotTranslated()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var whisper = new PlayerChatted(frank, Hotels.Lobby.Id, "A secret", ChatKind.Whisper) { Target = hans, HeardBy = [frank.Id] };

        await ChattedAsync(hotel, whisper);

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());

        await ChattedAsync(hotel, whisper with { HeardBy = [frank.Id, hans.Id] });
        Assert.Equal(["[de] A secret"], hans.Translated());
    }

    [Theory]
    [InlineData(ChatKind.Talk)]
    [InlineData(ChatKind.Shout)]
    [InlineData(ChatKind.Whisper)]
    public async Task ALineThatNobodyGotMakesNoCall(ChatKind kind)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var line = new PlayerChatted(frank, Hotels.Lobby.Id, "Hello", kind) { Target = kind == ChatKind.Whisper ? hans : null, HeardBy = [] };

        await ChattedAsync(hotel, line);

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());

        await ChattedAsync(hotel, line with { HeardBy = [frank.Id, hans.Id] });
        Assert.Equal(["[de] Hello"], hans.Translated());
    }
}
