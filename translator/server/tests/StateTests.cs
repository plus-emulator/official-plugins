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
    public async Task TheStatusSaysForChatAndHotelTextsThatAzureDidNotAcceptTheKeyOrTheRegion()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("mode", "Both"));
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        var staff = await hotel.StaffAsync();
        azure.FailWith = 401;

        await hotel.ChatAsync(frank, "Hello");
        var status = (await hotel.StatusAsync(staff)).Split('\n');

        var chat = Assert.Single(status, line => line.StartsWith("Chat translation: paused until ", StringComparison.Ordinal));
        Assert.Contains("UTC, because Azure did not accept the key or the region.", chat);
        var texts = Assert.Single(status, line => line.StartsWith("Hotel texts: paused until ", StringComparison.Ordinal));
        Assert.Contains("UTC, because Azure did not accept the key or the region.", texts);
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

    [Fact]
    public async Task TheStateCarriesTheHotelLanguageAndWhetherThePlayerPicked()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("hotel_language", "nl"), ("languages", "en,de,nl"));
        var frank = await hotel.JoinAsync("Frank");
        Assert.Equal(("nl", false), (frank.State().HotelLanguage, frank.State().Picked));

        await hotel.SendFromClientAsync(frank, new PickMessage("xx", true));
        await hotel.ClientReadyAsync(frank);
        Assert.False(frank.State().Picked);

        await hotel.SendFromClientAsync(frank, new PickMessage("nl", true));
        Assert.Equal(("nl", true), (frank.State().HotelLanguage, frank.State().Picked));

        await hotel.ChangeAsync("hotel_language", "de");
        Assert.Equal(("de", "nl", true), (frank.State().HotelLanguage, frank.State().Language, frank.State().Picked));
    }

    [Fact]
    public async Task APlayerWhoseSavedLanguageLeftTheListStillHasPicked()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("languages", "en,de,fi"));
        var frank = await hotel.JoinAsync("Frank", "fi");

        await hotel.ChangeAsync("languages", "en,de");

        Assert.Equal(("en", true), (frank.State().Language, frank.State().Picked));
    }

    private static string[] Lines(string status) => status.Split('\n');

    private static string TextsLine(string status) =>
        Assert.Single(Lines(status), line => line.Contains("hotel text", StringComparison.OrdinalIgnoreCase));

    [Fact]
    public async Task TheStatusHasOneMoreLineWithTheKnownTextsTheFilesAndTheCharactersOfToday()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var long1 = TextHotels.Letters('a', 200);
        var long2 = TextHotels.Letters('b', 113);
        var first = files.Texts("/one.json", [long1, long2, .. TextHotels.Numbered(1000, 12)]);
        var second = files.Texts("/two.json", [.. TextHotels.Numbered(235, 14), "/not known", "123"]);
        await using var hotel = await TextHotels.StartAsync(azure, $"{first} {second}", ("ui_daily_characters", "45678"));
        var hans = await hotel.JoinAsync("Hans", "de");
        var staff = await hotel.StaffAsync();
        await hotel.TranslateTextsAsync(hans, long1, long2);

        var status = await hotel.StatusAsync(staff);

        Assert.Equal(4, Lines(status).Length);
        var line = TextsLine(status).Replace(",", "");
        Assert.Matches(@"\b1237\b", line);
        Assert.Matches(@"\b2\b", line);
        Assert.Matches(@"\b313\b", line);
        Assert.Matches(@"\b45678\b", line);
    }

    [Theory]
    [InlineData("Off")]
    [InlineData("Chat")]
    public async Task TheStatusSaysThatHotelTextsAreOff(string mode)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("mode", mode));
        var staff = await hotel.StaffAsync();

        var status = await hotel.StatusAsync(staff);

        Assert.Equal(4, Lines(status).Length);
        Assert.Matches(@"(?i)\boff\b", TextsLine(status));
    }

    [Fact]
    public async Task TheStatusNamesAFailedFileWithoutItsQueryOrPassword()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var addresses = $"{files.Address("/broken.json")}?token=s3cr3ttoken http://reader:s3cr3tpass@127.0.0.1:1/private.json {files.Texts("/good.json", "Good words")}";
        await using var hotel = await TextHotels.StartAsync(azure, addresses);
        var staff = await hotel.StaffAsync();

        var status = await hotel.StatusAsync(staff);

        Assert.Contains("broken.json", TextsLine(status));
        Assert.Contains("private.json", TextsLine(status));
        Assert.DoesNotContain("good.json", status);
        Assert.DoesNotContain("s3cr3t", status);
    }

    [Fact]
    public async Task TheStatusStillAnswersWhenManyFilesWithLongAddressesFail()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var addresses = Enumerable.Range(1, 20).Select(number => files.Address($"/missing{number:D2}-{new string('x', 120)}.json"));
        await using var hotel = await TextHotels.StartAsync(azure, string.Join(' ', addresses));
        var staff = await hotel.StaffAsync();

        var status = await hotel.StatusAsync(staff);

        Assert.Equal(4, Lines(status).Length);
        Assert.Contains("missing", TextsLine(status));
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task NoLogLineOrStatusHoldsTheKeyOrAHotelText()
    {
        await using var azure = new FakeAzure { ErrorMessage = $"The key {FakeAzure.Key} and SECRETWORDS are not good." };
        await using var files = new TextServer();
        string[] texts = ["SECRETWORDS first %SECRETWORDS%", "SECRETWORDS second", "SECRETWORDS third"];
        files.Add("/broken.json", "{ \"a\": SECRETWORDS");
        await using var hotel = await TextHotels.StartAsync(azure, $"{files.Texts("/texts.json", texts)} {files.Address("/broken.json")}");
        var hans = await hotel.JoinAsync("Hans", "de");
        var staff = await hotel.StaffAsync();
        azure.Answer = (_, _) => "<b>SECRETWORDS</b>";
        await hotel.TranslateTextsAsync(hans, texts[0]);
        azure.Answer = null;
        azure.RawBody = $"<html>SECRETWORDS {FakeAzure.Key}";
        await hotel.TranslateTextsAsync(hans, texts[1]);
        azure.RawBody = null;
        azure.FailWith = 401;
        await hotel.TranslateTextsAsync(hans, texts[2]);

        var status = await hotel.StatusAsync(staff);

        Assert.Equal(3, azure.TextCalls().Count);
        var written = string.Join('\n', hotel.Log.Select(line => line.Message).Append(status));
        Assert.DoesNotContain("SECRETWORDS", written);
        Assert.DoesNotContain(FakeAzure.Key, written);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData(null, 3000)]
    [InlineData("120", 120)]
    [InlineData("0", 0)]
    [InlineData("-5", 0)]
    public async Task TheStateTellsTheClientHowManyTextsItCanAskForInAMinute(string? setting, int told)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, setting == null ? [] : [("player_texts_per_minute", setting)]);

        var frank = await hotel.JoinAsync("Frank");

        Assert.Equal(told, frank.State().TextsPerMinute);
    }

    [Fact]
    public async Task AChangeOfTheTextsPerMinuteSendsReadyPlayersTheNewState()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        var states = (frank.Messages.OfType<StateMessage>().Count(), hans.Messages.OfType<StateMessage>().Count());

        await hotel.ChangeAsync("player_texts_per_minute", "120");

        Assert.Equal((states.Item1 + 1, states.Item2 + 1), (frank.Messages.OfType<StateMessage>().Count(), hans.Messages.OfType<StateMessage>().Count()));
        Assert.Equal((120, 120), (frank.State().TextsPerMinute, hans.State().TextsPerMinute));
        Assert.Equal("de", hans.State().Language);

        await hotel.ChangeAsync("player_texts_per_minute", "0");

        Assert.Equal((0, 0), (frank.State().TextsPerMinute, hans.State().TextsPerMinute));
    }
}
