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
        await using var azure = new FakeAzure { MeteredUsage = "4242" };
        await using var hotel = await Hotels.StartAsync(azure, ("mode", "Both"), ("languages", "en,zh-Hans,sr-Cyrl"), ("monthly_characters", "123456"));
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Ming", "zh-Hans");
        var staff = await hotel.StaffAsync();
        await hotel.ChatAsync(frank, "Hello");

        var status = (await hotel.StatusAsync(staff)).Replace(",", "");

        Assert.Contains("both", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("zh-Hans", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sr-Cyrl", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("4242", status);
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
}
