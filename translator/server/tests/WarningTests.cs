using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

public sealed class WarningTests
{
    private static List<string> Warnings(FakeHotel hotel) =>
        hotel.Log.Where(line => line.Level == PluginLogLevel.Warning).Select(line => line.Message).ToList();

    private static FailingWordFilter FilterOf(FakeHotel hotel) => (FailingWordFilter)hotel.Services.GetRequiredService<IWordFilter>();

    private static UnreachableClients ClientsOf(FakeHotel hotel) => (UnreachableClients)hotel.Services.GetRequiredService<IClientMessages>();

    [Fact]
    public async Task ATranslationThatTheWordFilterCannotCheckIsNotSentAndTheOthersStillAre()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartRecordingFailuresAsync<PluginWithFailingWordFilter>(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        FilterOf(hotel).Failing.Add("[de]");

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Empty(hans.Lines());
        Assert.Empty(greta.Lines());
        Assert.Equal(["[it] Hello", "[it] Hello"], luca.Translated());
        Assert.Empty(hotel.Failures);
        Assert.Single(Warnings(hotel));

        FilterOf(hotel).Failing.Clear();
        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task AFailingWordFilterGivesAtMostOneWarningAMinute()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartRecordingFailuresAsync<PluginWithFailingWordFilter>(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        await hotel.JoinAsync("Luca", "it");
        FilterOf(hotel).Failing.Add("[");

        await hotel.ChatAsync(frank, "One line");
        await hotel.ChatAsync(frank, "Two lines");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(59));
        await hotel.ChatAsync(frank, "Three lines");
        Assert.Single(Warnings(hotel));

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Four lines");
        Assert.Equal(2, Warnings(hotel).Count);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task ALineThatCannotBeSentGivesAtMostOneWarningAMinuteWithoutChatText()
    {
        await using var azure = new FakeAzure();
        azure.Translate("Purple giraffe", "de", "Lila Giraffe");
        await using var hotel = await Hotels.StartRecordingFailuresAsync<PluginWithUnreachablePlayers>(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        ClientsOf(hotel).Unreachable.Add(hans.Id);

        await hotel.ChatAsync(frank, "Purple giraffe");
        await hotel.ChatAsync(frank, "Purple giraffe");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(59));
        await hotel.ChatAsync(frank, "Purple giraffe");
        Assert.Single(Warnings(hotel));

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Purple giraffe");

        var warnings = Warnings(hotel);
        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, warning => Assert.DoesNotContain("giraffe", warning, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task AStateThatCannotBeSentGivesAtMostOneWarningAMinute()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartRecordingFailuresAsync<PluginWithUnreachablePlayers>(azure);
        var hans = await hotel.JoinAsync("Hans", ready: false);
        ClientsOf(hotel).Unreachable.Add(hans.Id);

        // The plugin tries again every 15 seconds.
        await hotel.ClientReadyAsync(hans);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(59));
        Assert.Single(Warnings(hotel));

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(16));
        Assert.Equal(2, Warnings(hotel).Count);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("languages")]
    [InlineData("hotel_language")]
    public async Task AKeyPastedIntoALanguageSettingDoesNotReachTheLog(string setting)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, FakeAzure.Key));

        var warning = Assert.Single(Warnings(hotel));
        Assert.DoesNotContain(FakeAzure.Key[..8], warning, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("32", warning);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(200)]
    public async Task ADroppedCodeOf32CharactersOrMoreIsShownAsItsLength(int length)
    {
        var code = new string('q', length);
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("languages", $"en,{code},en_US,de"));

        var warning = Assert.Single(Warnings(hotel));
        Assert.DoesNotContain("qqqq", warning);
        Assert.Contains($"{length}", warning);
        Assert.Contains("en_US", warning);
    }

    [Fact]
    public async Task ADroppedCodeOf31CharactersIsStillNamed()
    {
        var code = new string('q', 31);
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("languages", $"en,{code},de"));

        Assert.Contains(code, Assert.Single(Warnings(hotel)));
    }
}
