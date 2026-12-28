using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

public sealed class ServiceTests
{
    private static async Task<(FakePlayer Frank, FakePlayer Hans)> TalkersAsync(FakeHotel hotel) =>
        (await hotel.JoinAsync("Frank", "en"), await hotel.JoinAsync("Hans", "de"));

    [Fact]
    public async Task ASlowServiceHoldsUpNeitherChatNorTheStatusCommand()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        azure.Hold();

        await hotel.SayAsync(frank, "Hello").WaitAsync(TimeSpan.FromSeconds(30));
        await hotel.StatusAsync(staff);
        Assert.Empty(hans.Lines());
        azure.Release();
        await hotel.SettleAsync();

        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task AnAnswerAfterTheTimeoutIsDroppedAndALaterLineWorks()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChangeAsync("timeout_ms", "2000");
        azure.Hold();

        await hotel.ChatAsync(frank, "Slow line");
        Assert.Equal(2, azure.TranslateCalls.Count);
        azure.Release();
        await hotel.SettleAsync();

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Empty(hotel.Failures);

        await hotel.ChangeAsync("timeout_ms", "5000");
        await hotel.ChatAsync(frank, "Next line");
        Assert.Equal(["[de] Hello", "[de] Next line"], hans.Translated());
    }

    // Reads the config, because a real answer within 300 ms cannot be relied on.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(299)]
    public void ATimeoutBelowTheLowestValueIsRaised(int timeout)
    {
        var config = Config.From(new TranslatorSettings { TimeoutMs = timeout }, null);

        Assert.Equal(TimeSpan.FromMilliseconds(300), config.Timeout);
    }

    [Fact]
    public async Task ATimeoutAboveTheHighestValueIsLowered()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("timeout_ms", "600000"));
        var (frank, hans) = await TalkersAsync(hotel);
        azure.Hold();

        await hotel.ChatAsync(frank, "Hello");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task TheStartAsksForTheLanguagesWithoutTheKeyAndDropsUnlistedOnes()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("languages", "en,xx,de"));

        var call = Assert.Single(azure.Calls);
        Assert.Equal(("GET", "/languages", "3.0", "translation"), (call.Method, call.Path, call.Query["api-version"], call.Query["scope"]));
        Assert.Null(call.Headers["Ocp-Apim-Subscription-Key"]);

        var frank = await hotel.JoinAsync("Frank");
        Assert.Equal(["en", "de"], frank.State().Languages);

        await hotel.SendFromClientAsync(frank, new PickMessage("xx", true));
        await hotel.ClientReadyAsync(frank);
        Assert.Equal("en", frank.State().Language);
    }

    [Theory]
    [InlineData("mode", "Off")]
    [InlineData("mode", "Ui")]
    [InlineData("azure_key", "")]
    public async Task TheLanguagesAreAskedOnlyWhenChatTranslationIsOn(string setting, string off)
    {
        await using var unused = new FakeAzure();
        await using var switchedOff = await Hotels.StartAsync(unused, (setting, off));
        await using var azure = new FakeAzure();
        await using var switchedOn = await Hotels.StartAsync(azure);

        Assert.Single(azure.LanguageCalls);
        Assert.Empty(unused.Calls);
    }

    [Theory]
    [InlineData("500")]
    [InlineData("malformed")]
    [InlineData("drop")]
    public async Task AFailedLanguagesCallLeavesTheConfiguredList(string failure)
    {
        await using var azure = new FakeAzure
        {
            FailLanguagesWith = failure == "500" ? 500 : null,
            RawLanguagesBody = failure == "malformed" ? "<html>" : null,
            DropLanguages = failure == "drop",
        };
        await using var hotel = await Hotels.StartAsync(azure, ("languages", "en,xx,de"));

        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");

        Assert.NotEmpty(azure.LanguageCalls);
        Assert.Equal(["en", "xx", "de"], frank.State().Languages);
        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("")]
    [InlineData("westeurope")]
    public async Task ACallCarriesTheKeyTheRegionWhenSetAndATraceId(string region)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("azure_region", region));
        var (frank, _) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        var call = Assert.Single(azure.TranslateCalls);
        Assert.Equal(("POST", "/translate", "3.0"), (call.Method, call.Path, call.Query["api-version"]));
        Assert.Equal(FakeAzure.Key, call.Headers["Ocp-Apim-Subscription-Key"]);
        Assert.Equal(region == "" ? null : region, call.Headers["Ocp-Apim-Subscription-Region"]);
        Assert.Equal("application/json; charset=utf-8", call.Headers["Content-Type"], ignoreCase: true, ignoreAllWhiteSpace: true);
        Assert.True(Guid.TryParse(call.Headers["X-ClientTraceId"], out _), "X-ClientTraceId is not a GUID.");
        Assert.NotEqual("html", call.Query["textType"]);
    }

    [Theory]
    [InlineData("30", 30)]
    [InlineData(null, 60)]
    public async Task After429NoCallGoesOutUntilThePauseEnds(string? retryAfter, int seconds)
    {
        await using var azure = new FakeAzure { RetryAfter = retryAfter };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Cached");
        azure.FailWith = 429;
        azure.ErrorCode = 429001;

        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;
        await hotel.ChatAsync(frank, "Two");
        await hotel.ChatAsync(frank, "Cached");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(seconds - 1));
        await hotel.ChatAsync(frank, "Three");
        Assert.Equal(2, azure.TranslateCalls.Count);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Four");

        Assert.Equal(["[de] Cached", "[de] Cached", "[de] Four"], hans.Translated());
    }

    [Fact]
    public async Task After403NoCallGoesOutForAnHour()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.FailWith = 403;
        azure.ErrorCode = 403001;

        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;
        await hotel.ChatAsync(frank, "Two");
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(59));
        await hotel.ChatAsync(frank, "Three");
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(2));
        await hotel.ChatAsync(frank, "Four");

        Assert.Equal(["[de] Four"], hans.Translated());
    }

    [Fact]
    public async Task After401NoCallGoesOutForTenMinutesAndTheLogWarnsOnce()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.ExpectedKey = "rotated-key";

        await hotel.ChatAsync(frank, "One");
        azure.ExpectedKey = FakeAzure.Key;
        await hotel.ChatAsync(frank, "Two");
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1));
        await hotel.ChatAsync(frank, "Three");
        Assert.Single(azure.TranslateCalls);
        Assert.Single(hotel.Log, line => line.Level == PluginLogLevel.Warning);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Four");

        Assert.Equal(["[de] Four"], hans.Translated());
        Assert.Single(hotel.Log, line => line.Level == PluginLogLevel.Warning);
    }

    [Fact]
    public async Task A400DoesNotPauseAndTheSameLineIsNotAskedAgain()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.FailWith = 400;
        azure.ErrorCode = 400036;

        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;
        await hotel.ChatAsync(frank, "One");
        Assert.Single(azure.TranslateCalls);

        await hotel.ChatAsync(frank, "Two");
        Assert.Equal(["[de] Two"], hans.Translated());
    }

    private static async Task FailAsync(FakeHotel hotel, FakeAzure azure, FakePlayer sender, string kind, string line)
    {
        if (kind == "timeout") {
            azure.Hold();
            await hotel.ChatAsync(sender, line);
            azure.Release();

            return;
        }

        if (kind == "refused") {
            await azure.GoOfflineAsync();
            await hotel.ChatAsync(sender, line);
            azure.GoOnline();

            return;
        }

        azure.Drop = kind == "drop";
        azure.FailWith = kind == "drop" ? null : int.Parse(kind);
        await hotel.ChatAsync(sender, line);
        azure.Drop = false;
        azure.FailWith = null;
    }

    [Theory]
    [InlineData("500 500 500 500 500")]
    [InlineData("503 503 503 503 503")]
    [InlineData("408 408 408 408 408")]
    [InlineData("drop drop drop drop drop")]
    [InlineData("refused refused refused refused refused")]
    [InlineData("timeout timeout timeout timeout timeout")]
    [InlineData("500 drop 408 timeout 503")]
    public async Task FiveFailuresInARowPauseTheCallsFor30Seconds(string failures)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("timeout_ms", "1000"));
        var (frank, hans) = await TalkersAsync(hotel);
        var kinds = failures.Split(' ');

        for (var i = 0; i < kinds.Length; i++) {
            var before = azure.TranslateCalls.Count;
            await FailAsync(hotel, azure, frank, kinds[i], $"Line {i}");
            Assert.True(kinds[i] == "refused" || azure.TranslateCalls.Count > before, $"Failure {i + 1} made no call.");
        }

        var failed = azure.TranslateCalls.Count;
        await hotel.ChatAsync(frank, "Paused");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(29));
        await hotel.ChatAsync(frank, "Still paused");
        Assert.Equal(failed, azure.TranslateCalls.Count);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Back");

        Assert.Equal(["[de] Back"], hans.Translated());
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task ASuccessStartsTheCountOfFailuresAgain()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        for (var i = 0; i < 4; i++) {
            await FailAsync(hotel, azure, frank, "500", $"Before {i}");
        }

        await hotel.ChatAsync(frank, "Works");

        for (var i = 0; i < 4; i++) {
            await FailAsync(hotel, azure, frank, "500", $"After {i}");
        }

        await hotel.ChatAsync(frank, "Still works");

        Assert.Equal(10, azure.TranslateCalls.Count);
        Assert.Equal(["[de] Works", "[de] Still works"], hans.Translated());
    }

    [Fact]
    public async Task ARedirectIsNotFollowedAndCountsAsAFailure()
    {
        await using var elsewhere = new FakeAzure();
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.RedirectTo = elsewhere.Url;

        for (var i = 0; i < 6; i++) {
            await hotel.ChatAsync(frank, $"Line {i}");
        }

        Assert.Equal(5, azure.TranslateCalls.Count);
        Assert.Empty(elsewhere.Calls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task ARedirectedLanguagesCallIsNotFollowed()
    {
        await using var elsewhere = new FakeAzure();
        await using var azure = new FakeAzure { RedirectTo = elsewhere.Url };
        await using var hotel = await Hotels.StartAsync(azure);

        Assert.Single(azure.LanguageCalls);
        Assert.Empty(elsewhere.Calls);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>Bad gateway</html>")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    [InlineData("""[{"translations":null}]""")]
    [InlineData("""[{"translations":[]}]""")]
    [InlineData("""[{"translations":[null]}]""")]
    [InlineData("""[{"detectedLanguage":{"language":"en"},"translations":[{"text":null,"to":"de"}]}]""")]
    [InlineData("""[{"detectedLanguage":{"language":"en"},"translations":[{"to":"de"}]}]""")]
    [InlineData("""[{"detectedLanguage":{"language":"en"},"translations":[{"text":7,"to":"de"}]}]""")]
    public async Task AMalformedAnswerGivesNoMessageAndNoFailure(string body)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.RawBody = body;

        await hotel.ChatAsync(frank, "Hello");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);

        azure.RawBody = null;
        await hotel.ChatAsync(frank, "Good morning");
        Assert.Equal(["[de] Good morning"], hans.Translated());
    }

    [Theory]
    [InlineData("2147483647")]
    [InlineData("Fri, 31 Dec 9999 23:59:59 GMT")]
    public async Task AVeryLongRetryAfterPausesForOneHourAtMost(string retryAfter)
    {
        await using var azure = new FakeAzure { RetryAfter = retryAfter };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.FailWith = 429;
        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(59));
        await hotel.ChatAsync(frank, "Two");
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        await hotel.ChatAsync(frank, "Three");

        Assert.Equal(["[de] Three"], hans.Translated());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("Mon, 01 Jan 2024 00:00:00 GMT")]
    public async Task ARetryAfterThatIsOverStillPausesForASecond(string retryAfter)
    {
        await using var azure = new FakeAzure { RetryAfter = retryAfter };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.FailWith = 429;
        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;

        await hotel.ChatAsync(frank, "Two");
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Three");

        Assert.Equal(["[de] Three"], hans.Translated());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task APauseDoesNotFollowAWallClockThatIsSet(int hours)
    {
        await using var azure = new FakeAzure { RetryAfter = "30" };
        await using var hotel = await Hotels.StartAsync<PluginWithShiftedClock>(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.FailWith = 429;
        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;

        ((ShiftedClock)hotel.Services.GetRequiredService<TimeProvider>()).Shift = TimeSpan.FromHours(hours);
        await hotel.ChatAsync(frank, "Two");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(29));
        await hotel.ChatAsync(frank, "Three");
        Assert.Single(azure.TranslateCalls);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));
        await hotel.ChatAsync(frank, "Four");

        Assert.Equal(["[de] Four"], hans.Translated());
    }

    [Fact]
    public async Task AFailedLanguagesCallIsTriedAgainAndItsAnswerIsUsed()
    {
        await using var azure = new FakeAzure { FailLanguagesWith = 500 };
        await using var hotel = await Hotels.StartAsync(azure, ("languages", "en,xx,de"));
        var (frank, _) = await TalkersAsync(hotel);
        Assert.Equal(["en", "xx", "de"], frank.State().Languages);
        azure.FailLanguagesWith = null;

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(90));
        await hotel.SettleAsync();
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(2, azure.LanguageCalls.Count);
        Assert.Equal(["en", "de"], frank.State().Languages);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(5));
        await hotel.ChatAsync(frank, "Good morning");
        Assert.Equal(2, azure.LanguageCalls.Count);
    }

    [Fact]
    public async Task AFailingLanguagesCallIsMadeAtMostOnceAMinute()
    {
        await using var azure = new FakeAzure { FailLanguagesWith = 500 };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, _) = await TalkersAsync(hotel);

        for (var i = 0; i < 5; i++) {
            await hotel.ChatAsync(frank, $"Line {i}");
        }

        Assert.Single(azure.LanguageCalls);

        for (var i = 0; i < 15; i++) {
            await hotel.AdvanceAsync(TimeSpan.FromSeconds(20));
            await hotel.SettleAsync();
            await hotel.ChatAsync(frank, $"Later {i}");
        }

        Assert.InRange(azure.LanguageCalls.Count, 2, 6);
    }

    [Fact]
    public async Task A400ForSeveralLanguagesIsNotRemembered()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        var luca = await hotel.JoinAsync("Luca", "it");
        azure.FailWith = 400;
        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;

        await hotel.ChatAsync(frank, "One");

        Assert.Equal(2, azure.TranslateCalls.Count);
        Assert.Equal(["[de] One"], hans.Translated());
        Assert.Equal(["[it] One"], luca.Translated());
    }

    /// <summary>Says a line, lets the hotel's time pass while Azure holds the answer, then lets the answer arrive.</summary>
    private static async Task AnswerAfterAsync(FakeHotel hotel, FakeAzure azure, FakePlayer sender, string line, TimeSpan time)
    {
        azure.Hold();
        await hotel.SayAsync(sender, line);
        await azure.WaitForTranslateCallsAsync(1);
        await hotel.AdvanceAsync(time);
        azure.Release();
        await hotel.SettleAsync();
    }

    [Fact]
    public async Task AnAnswerThatArrivesTooLateIsNotSentButIsRemembered()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        // The timeout is 5 seconds, so a line is too late after 6.
        await AnswerAfterAsync(hotel, azure, frank, "Hello", TimeSpan.FromSeconds(6.5));
        Assert.Empty(hans.Lines());

        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Single(azure.TranslateCalls);
    }

    [Fact]
    public async Task AnAnswerWithinTheTimeoutAndOneSecondIsSent()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await AnswerAfterAsync(hotel, azure, frank, "Hello", TimeSpan.FromSeconds(5.5));

        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Fact]
    public async Task TheAgeOfEachLineThatWaitsForOneCallCountsFromItsOwnChat()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        var bob = await hotel.JoinAsync("Bob", "en");
        azure.Hold();
        await hotel.SayAsync(frank, "Hello");
        await azure.WaitForTranslateCallsAsync(1);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(4));
        await hotel.SayAsync(bob, "Hello");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(3));
        azure.Release();
        await hotel.SettleAsync();

        Assert.Equal([bob.Id], hans.Lines().Select(line => line.Sender));
    }

    [Fact]
    public async Task AChangeOfTheKeyEndsARunningPause()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.FailWith = 403;
        await hotel.ChatAsync(frank, "One");
        azure.FailWith = null;
        await hotel.ChatAsync(frank, "Two");
        Assert.Single(azure.TranslateCalls);

        azure.ExpectedKey = "second-key";
        await hotel.ChangeAsync("azure_key", "second-key");
        await hotel.ChatAsync(frank, "Three");

        Assert.Equal(["[de] Three"], hans.Translated());
    }

    /// <summary>Says a line with the first key and changes the key while the call runs.</summary>
    private static async Task ChangeKeyDuringACallAsync(FakeHotel hotel, FakeAzure azure, FakePlayer sender)
    {
        azure.Hold();
        await hotel.SayAsync(sender, "Old");
        await azure.WaitForTranslateCallsAsync(1);
        azure.ExpectedKey = "second-key";
        await hotel.ChangeSettingAsync("azure_key", "second-key");
        azure.Release();
        await hotel.SettleAsync();
    }

    [Fact]
    public async Task ARefusalOfTheOldKeyDoesNotPauseTheNewKey()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        await ChangeKeyDuringACallAsync(hotel, azure, frank);

        await hotel.ChatAsync(frank, "New");

        Assert.Equal(["[de] New"], hans.Translated());
    }

    [Fact]
    public async Task AFailureOfTheOldKeyDoesNotCountAgainstTheNewKey()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.FailWith = 500;
        await ChangeKeyDuringACallAsync(hotel, azure, frank);

        for (var i = 0; i < 4; i++) {
            await hotel.ChatAsync(frank, $"Fails {i}");
        }

        azure.FailWith = null;
        await hotel.ChatAsync(frank, "Works");

        Assert.Equal(["[de] Works"], hans.Translated());
    }

    private static async Task WaitForPauseAsync(FakeHotel hotel, FakePlayer staff)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        while (!(await hotel.StatusAsync(staff)).Contains("paused", StringComparison.OrdinalIgnoreCase)) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "The calls were not paused.");
            await Task.Delay(10);
            await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
        }
    }

    [Fact]
    public async Task AShortPauseDoesNotEndALongerOneThatRuns()
    {
        await using var azure = new FakeAzure { RetryAfter = "1" };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        var first = azure.Hold();
        await hotel.SayAsync(frank, "One");
        await azure.WaitForTranslateCallsAsync(1);
        var second = azure.Hold();
        await hotel.SayAsync(frank, "Two");
        await azure.WaitForTranslateCallsAsync(2);

        azure.FailWith = 403;
        first.SetResult();
        await WaitForPauseAsync(hotel, staff);
        azure.FailWith = 429;
        second.SetResult();
        await hotel.SettleAsync();
        azure.FailWith = null;
        azure.Release();

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        await hotel.ChatAsync(frank, "Three");
        Assert.Equal(2, azure.TranslateCalls.Count);

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(60));
        await hotel.ChatAsync(frank, "Four");
        Assert.Equal(["[de] Four"], hans.Translated());
    }

    [Fact]
    public async Task AnAnswerLargerThanOneMegabyteGivesNoMessageAndNoFailure()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        azure.RawBody = $$"""[{"detectedLanguage":{"language":"en"},"translations":[{"text":"{{new string('a', 2_000_000)}}","to":"de"}]}]""";

        await hotel.ChatAsync(frank, "Hello");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }
}
