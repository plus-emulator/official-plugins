using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Xunit;

namespace Translator.Tests;

public sealed class DeliveryTests
{
    [Fact]
    public async Task AListenerWithAnotherLanguageGetsTheTranslationAndTheSenderGetsNone()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal([new LineMessage(frank.Id, Hotels.Lobby.Id, ChatKind.Talk, "Hello", "[de] Hello", "en")], hans.Lines());
        Assert.Empty(frank.Lines());
    }

    [Fact]
    public async Task OnlyReadyListenersInTheRoomWithAnotherLanguageAndChatOnGetALine()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var anna = await hotel.JoinAsync("Anna", "en");
        var notReady = await hotel.JoinAsync("Bob", "de", ready: false);
        var chatOff = await hotel.JoinAsync("Carl", "de", chat: false);
        var elsewhere = await hotel.JoinAsync("Dora", "de", room: Hotels.Garden);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Empty(anna.Lines());
        Assert.Empty(notReady.Lines());
        Assert.Empty(chatOff.Lines());
        Assert.Empty(elsewhere.Lines());
    }

    [Fact]
    public async Task AListenerWhoLeftBeforeTheAnswerCameGetsNothing()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var stays = await hotel.JoinAsync("Hans", "de");
        var leaves = await hotel.JoinAsync("Greta", "de");
        var moves = await hotel.JoinAsync("Dora", "de");
        var logsOut = await hotel.JoinAsync("Carl", "de");
        azure.Hold();

        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);
        await hotel.LeaveRoomAsync(leaves);
        await hotel.EnterRoomAsync(moves, Hotels.Garden);
        await hotel.LogoutAsync(logsOut);
        azure.Release();
        await hotel.SettleAsync();

        Assert.Equal(["[de] Hello"], stays.Translated());
        Assert.Empty(leaves.Lines());
        Assert.Empty(moves.Lines());
        Assert.Empty(logsOut.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task AShoutIsTranslatedLikeTalk()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello", ChatKind.Shout);

        Assert.Equal([new LineMessage(frank.Id, Hotels.Lobby.Id, ChatKind.Shout, "Hello", "[de] Hello", "en")], hans.Lines());
    }

    [Fact]
    public async Task AWhisperIsTranslatedForItsTargetOnly()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");

        await hotel.WhisperAsync(frank, hans, "A secret");
        await hotel.SettleAsync();

        Assert.Equal([new LineMessage(frank.Id, Hotels.Lobby.Id, ChatKind.Whisper, "A secret", "[de] A secret", "en")], hans.Lines());
        Assert.Empty(greta.Lines());
        Assert.Empty(luca.Lines());
        Assert.Empty(frank.Lines());
        Assert.Equal(["de"], Assert.Single(azure.TranslateCalls).To);
    }

    [Fact]
    public async Task TheSameWordsSaidAloudAndThenWhisperedKeepTheKindOfTheirOwnLine()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.WhisperAsync(frank, hans, "Hello");
        await hotel.SettleAsync();
        await hotel.ChatAsync(frank, "Hello", ChatKind.Shout);

        Assert.Equal([ChatKind.Talk, ChatKind.Whisper, ChatKind.Shout], hans.Lines().Select(line => line.Kind));
        Assert.Single(azure.TranslateCalls);
    }

    [Fact]
    public async Task LinesThatWaitForOneCallKeepTheKindOfTheirOwnLine()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.Hold();

        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);
        await hotel.WhisperAsync(frank, hans, "Hello");
        azure.Release();
        await hotel.SettleAsync();

        Assert.Equal([ChatKind.Talk, ChatKind.Whisper], hans.Lines().Select(line => line.Kind).Order());
        Assert.Single(azure.TranslateCalls);
    }

    [Fact]
    public async Task AWhisperWithoutATargetMakesNoCall()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "A secret", ChatKind.Whisper);

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());

        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task AWhisperIsNotTranslatedWhenTheOwnerSwitchedWhispersOff()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("translate_whispers", "false"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.WhisperAsync(frank, hans, "A secret");
        await hotel.SettleAsync();

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());

        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Theory]
    [InlineData("mode", "Off", "Chat")]
    [InlineData("mode", "Ui", "Both")]
    [InlineData("azure_key", "", FakeAzure.Key)]
    public async Task NoLineGoesToAzureWhileChatTranslationIsOffAndSwitchingItOnNeedsNoRestart(string setting, string off, string on)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, off));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");

        await hotel.ChatAsync(frank, "Hello");

        // Mode Ui asks for the list of languages, and for nothing else.
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(off == "Ui" ? 1 : 0, azure.Calls.Count);
        Assert.Empty(hans.Lines());

        await hotel.ChangeAsync(setting, on);
        await hotel.ChatAsync(frank, "Good morning");
        Assert.Equal(["[de] Good morning"], hans.Translated());
    }

    [Theory]
    [InlineData("mode", "Off")]
    [InlineData("mode", "Ui")]
    [InlineData("azure_key", "")]
    public async Task SwitchingChatTranslationOffStopsCallsAndMessagesAtOnce(string setting, string off)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");

        await hotel.ChangeAsync(setting, off);
        await hotel.ChatAsync(frank, "Good morning");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Single(azure.TranslateCalls);
    }

    [Fact]
    public async Task ANewKeyIsUsedWithoutARestart()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");

        azure.ExpectedKey = "second-key";
        await hotel.ChangeAsync("azure_key", "second-key");
        await hotel.ChatAsync(frank, "Good morning");

        Assert.Equal(["[de] Hello", "[de] Good morning"], hans.Translated());
        Assert.Equal("second-key", azure.TranslateCalls[^1].Headers["Ocp-Apim-Subscription-Key"]);
    }

    [Fact]
    public async Task ALineCarriesTheRoomItWasSaidInAlsoFromMemory()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "Hello");

        await hotel.EnterRoomAsync(frank, Hotels.Garden);
        await hotel.EnterRoomAsync(hans, Hotels.Garden);
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal([Hotels.Lobby.Id, Hotels.Garden.Id], hans.Lines().Select(line => line.Room));
    }

    [Fact]
    public async Task OneListenerWhoCannotBeReachedDoesNotStopTheOthers()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartRecordingFailuresAsync<PluginWithUnreachablePlayers>(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        ((UnreachableClients)hotel.Services.GetRequiredService<IClientMessages>()).Unreachable.Add(hans.Id);

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello", "[de] Hello"], greta.Translated());
        Assert.Equal(["[it] Hello", "[it] Hello"], luca.Translated());
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task AListenerWhoPicksAnotherLanguageWhileTheCallRunsGetsNoLineInTheOldOne()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        azure.Hold();

        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);
        await hotel.SendFromClientAsync(hans, new PickMessage("it", true));
        azure.Release();
        await hotel.SettleAsync();

        Assert.Empty(hans.Lines());
        Assert.Equal(["[de] Hello"], greta.Translated());
    }

    [Theory]
    [InlineData("Off")]
    [InlineData("Ui")]
    public async Task NothingIsSentAfterChatTranslationIsSwitchedOffWhileTheCallRuns(string mode)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        azure.Hold();

        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);
        await hotel.ChangeSettingAsync("mode", mode);
        azure.Release();
        await hotel.SettleAsync();

        Assert.Empty(hans.Lines());
    }

    [Theory]
    [InlineData("Azure")]
    [InlineData("the word filter")]
    public async Task ALineOfASpeakerWhoLogsOutDuringTheWaitIsStillTranslated(string waitsFor)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync<PluginWithFailingWordFilter>(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var filter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        if (waitsFor == "Azure") {
            azure.Hold();
        }
        else {
            ((FailingWordFilter)hotel.Services.GetRequiredService<IWordFilter>()).DuringHide = asked => asked == "Hello" ? filter.Task : Task.CompletedTask;
        }

        var said = hotel.SayAsync(frank, "Hello");

        if (waitsFor == "Azure") {
            await azure.WaitForTranslateCallsAsync(1);
        }

        await hotel.LogoutAsync(frank);
        azure.Release();
        filter.SetResult();
        await said.WaitAsync(TimeSpan.FromSeconds(30));
        await hotel.SettleAsync();

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Empty(hotel.Failures);
    }
}
