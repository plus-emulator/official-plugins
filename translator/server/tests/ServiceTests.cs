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
        await hotel.ChangeAsync("timeout_ms", "300");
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

    [Fact]
    public async Task ATimeoutBelowTheLowestValueIsRaised()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChangeAsync("timeout_ms", "0");

        await hotel.ChatAsync(frank, "Good morning");

        Assert.Equal(["[de] Hello", "[de] Good morning"], hans.Translated());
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
}
