using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

public sealed class StateTests
{
    private static void AssertState(FakePlayer player, TranslatorMode mode, string[] languages, string language, bool chat)
    {
        var state = player.State();
        Assert.Equal((mode, language, chat), (state.Mode, state.Language, state.Chat));
        Assert.Equal(languages, state.Languages);
    }

    [Theory]
    [InlineData("Off", TranslatorMode.Off)]
    [InlineData("Chat", TranslatorMode.Chat)]
    [InlineData("Ui", TranslatorMode.Ui)]
    [InlineData("Both", TranslatorMode.Both)]
    public async Task AReadyClientPartGetsTheStateWithTheHotelLanguageAndChatOn(string setting, TranslatorMode mode)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("mode", setting), ("hotel_language", "nl"));

        var frank = await hotel.JoinAsync("Frank");

        AssertState(frank, mode, Hotels.DefaultLanguages, "nl", true);
    }

    [Fact]
    public async Task APlayerWhoNeverPickedReadsInTheHotelLanguage()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("hotel_language", "de"));
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans");

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task APickIsSavedIgnoringCaseAndAnswersWithTheNewState()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var states = frank.Messages.OfType<StateMessage>().Count();

        await hotel.SendFromClientAsync(frank, new PickMessage("DE", false));

        Assert.Equal(states + 1, frank.Messages.OfType<StateMessage>().Count());
        AssertState(frank, TranslatorMode.Chat, Hotels.DefaultLanguages, "de", false);
        Assert.Equal(("de", false), (frank.Data<Choice>().Language, frank.Data<Choice>().Chat));

        await hotel.LogoutAsync(frank);
        var saved = await hotel.Storage.Table<Choice>().GetAsync(frank.Id);
        Assert.Equal(("de", false), (saved?.Language, saved?.Chat));

        await hotel.LoginAsync(frank);
        await hotel.ClientReadyAsync(frank);
        AssertState(frank, TranslatorMode.Chat, Hotels.DefaultLanguages, "de", false);
    }

    [Fact]
    public async Task APickOfChatOffStopsTheTranslationsAndChatOnBringsThemBack()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "One");

        await hotel.SendFromClientAsync(hans, new PickMessage("de", false));
        await hotel.ChatAsync(frank, "Two");
        await hotel.SendFromClientAsync(hans, new PickMessage("de", true));
        await hotel.ChatAsync(frank, "Three");

        Assert.Equal(["[de] One", "[de] Three"], hans.Translated());
    }

    [Fact]
    public async Task AChangeOfModeSendsReadyPlayersTheNewState()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "de");
        var hans = await hotel.JoinAsync("Hans");

        await hotel.ChangeAsync("mode", "Off");

        AssertState(frank, TranslatorMode.Off, Hotels.DefaultLanguages, "de", true);
        AssertState(hans, TranslatorMode.Off, Hotels.DefaultLanguages, "en", true);

        await hotel.ChangeAsync("mode", "Both");
        AssertState(frank, TranslatorMode.Both, Hotels.DefaultLanguages, "de", true);
    }

    [Fact]
    public async Task APlayerWhoseLanguageLeftTheListGetsTheHotelLanguage()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("languages", "en,de,fi"), ("hotel_language", "de"));
        var anna = await hotel.JoinAsync("Anna", "en");
        var frank = await hotel.JoinAsync("Frank", "fi");
        AssertState(frank, TranslatorMode.Chat, ["en", "de", "fi"], "fi", true);

        await hotel.ChangeAsync("languages", "en,de");

        AssertState(frank, TranslatorMode.Chat, ["en", "de"], "de", true);
        await hotel.ChatAsync(anna, "Hello");
        Assert.Equal(["[de] Hello"], frank.Translated());
    }

    [Fact]
    public async Task TheStatusCommandNeedsItsPermissionKey()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");

        var without = await hotel.SayAsync(frank, ":translator");

        Assert.Equal(ChatOutcome.Shown, without.Outcome);
        Assert.Empty(frank.Whispers);

        frank.Grant(Hotels.StatusKey);
        var with = await hotel.SayAsync(frank, ":translator");
        Assert.Equal(ChatOutcome.Command, with.Outcome);
        Assert.NotEmpty(frank.Whispers);
    }

    [Fact]
    public async Task TheStatusShowsModeLanguagesAndTheUsageOfTheMonth()
    {
        await using var azure = new FakeAzure { MeteredUsage = "199" };
        await using var hotel = await Hotels.StartAsync(azure, ("mode", "Both"), ("languages", "en,zh-Hans,sr-Cyrl"), ("monthly_characters", "123456"));
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Ming", "zh-Hans");
        var staff = await hotel.StaffAsync();
        await hotel.ChatAsync(frank, new string('a', 137));

        var status = (await hotel.StatusAsync(staff)).Replace(",", "");

        Assert.Contains("both", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("zh-Hans", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sr-Cyrl", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("199", status);
        Assert.Contains("123456", status);
    }

    [Fact]
    public async Task TheStatusShowsWhetherAKeyIsSet()
    {
        await using var azure = new FakeAzure();
        await using var withKey = await Hotels.StartAsync(azure);
        await using var withoutKey = await Hotels.StartAsync(azure, ("azure_key", ""));

        var set = await withKey.StatusAsync(await withKey.StaffAsync());
        var unset = await withoutKey.StatusAsync(await withoutKey.StaffAsync());

        Assert.NotEqual(set, unset);
        Assert.DoesNotContain(FakeAzure.Key, set);
    }

    private static async Task<(string Before, string Paused)> StatusAroundAsync(int failure)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        var staff = await hotel.StaffAsync();
        var before = await hotel.StatusAsync(staff);
        azure.FailWith = failure;

        await hotel.ChatAsync(frank, "Hello");

        return (before, await hotel.StatusAsync(staff));
    }

    [Fact]
    public async Task TheStatusShowsAnActivePauseAndItsReason()
    {
        var quota = await StatusAroundAsync(403);
        var key = await StatusAroundAsync(401);

        Assert.NotEqual(quota.Before, quota.Paused);
        Assert.Contains("paus", quota.Paused, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("paus", key.Paused, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(quota.Paused, key.Paused);
    }

    [Fact]
    public async Task AStateThatCannotReachOnePlayerReachesTheOthersAndThatPlayerLater()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartRecordingFailuresAsync<PluginWithUnreachablePlayers>(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var clients = (UnreachableClients)hotel.Services.GetRequiredService<IClientMessages>();
        clients.Unreachable.Add(frank.Id);

        await hotel.ChangeAsync("mode", "Both");

        Assert.Equal(TranslatorMode.Both, hans.State().Mode);
        Assert.Empty(hotel.Failures);

        clients.Unreachable.Clear();
        await hotel.ChangeAsync("timeout_ms", "4000");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        await hotel.ChatAsync(hans, "Hallo");

        Assert.Equal(TranslatorMode.Both, frank.State().Mode);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task TheStatusSaysThatNoKeyIsSetAlsoWhenTheEndpointIsRefused()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("azure_key", ""), ("azure_endpoint", "https://evil.example"));

        var status = await hotel.StatusAsync(await hotel.StaffAsync());

        Assert.Contains("Azure key: not set", status);
    }

    [Theory]
    [InlineData("monthly_characters", "month")]
    [InlineData("daily_characters", "day|daily")]
    public async Task TheStatusShowsThatALimitIsReached(string setting, string period)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, "10"));
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        var staff = await hotel.StaffAsync();
        Assert.Contains("Chat translation: on.", await hotel.StatusAsync(staff));

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "World");

        var state = (await hotel.StatusAsync(staff)).Split('\n')[0];
        Assert.DoesNotContain("Chat translation: on.", state);
        Assert.Contains("limit", state, StringComparison.OrdinalIgnoreCase);
        Assert.Matches($"(?i){period}", state);
    }

    [Fact]
    public async Task TheStatusShowsTheCharactersOfTheDayNextToThoseOfTheMonth()
    {
        await using var azure = new FakeAzure();
        var beforeMidnight = new DateTimeOffset(2026, 12, 7, 23, 59, 0, TimeSpan.Zero);
        await using var hotel = await Hotels.StartAsync(azure, beforeMidnight);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        var staff = await hotel.StaffAsync();
        await hotel.ChatAsync(frank, new string('a', 137));

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(2));
        await hotel.ChatAsync(frank, new string('b', 113));

        var status = (await hotel.StatusAsync(staff)).Replace(",", "");
        Assert.Contains("250", status);
        Assert.Contains("113", status);
    }

    [Fact]
    public async Task ADroppedLanguageCodeGivesOneWarningThatNamesIt()
    {
        const string code = "this-code-is-far-too-long";
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("languages", $"en,{code},de"));
        await hotel.JoinAsync("Frank");

        await hotel.ChangeAsync("timeout_ms", "4000");

        var warning = Assert.Single(hotel.Log, line => line.Level == PluginLogLevel.Warning);
        Assert.Contains(code, warning.Message);
    }
}
