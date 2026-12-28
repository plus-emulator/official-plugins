using System.Text.Encodings.Web;
using System.Text.Json;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

public sealed class SafetyTests
{
    private static async Task<(FakePlayer Frank, FakePlayer Hans)> TalkersAsync(FakeHotel hotel) =>
        (await hotel.JoinAsync("Frank", "en"), await hotel.JoinAsync("Hans", "de"));

    // Without this, the serializer writes `<` as an escape and a search for the raw value finds nothing.
    private static readonly JsonSerializerOptions Raw = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Sent(FakePlayer player) =>
        string.Join('\n', player.Messages.Select(message => JsonSerializer.Serialize(message, message.GetType(), Raw))
            .Concat(player.Whispers).Concat(player.Alerts).Concat(player.Bubbles.Select(bubble => bubble.Text)));

    private static string Everything(FakeHotel hotel, params FakePlayer[] players) =>
        string.Join('\n', hotel.Log.Select(line => line.Message)
            .Concat(hotel.Failures.Select(failure => $"{failure.What} {failure.Exception}"))
            .Concat(players.Select(Sent)));

    [Theory]
    [InlineData("400")]
    [InlineData("401")]
    [InlineData("403")]
    [InlineData("408")]
    [InlineData("429")]
    [InlineData("500")]
    [InlineData("503")]
    [InlineData("malformed")]
    [InlineData("redirect")]
    [InlineData("timeout")]
    [InlineData("drop")]
    [InlineData("languages")]
    public async Task TheKeyNeverShowsInTheLogAMessageAWhisperOrAFailure(string scenario)
    {
        await using var elsewhere = new FakeAzure();
        await using var azure = new FakeAzure { ErrorMessage = $"The key {FakeAzure.Key} is not good." };
        azure.FailLanguagesWith = scenario == "languages" ? 500 : null;
        await using var hotel = await Hotels.StartAsync(azure, ("timeout_ms", "1000"));
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();
        azure.FailWith = int.TryParse(scenario, out var status) ? status : null;
        azure.RawBody = scenario == "malformed" ? $"<html>{FakeAzure.Key}" : null;
        azure.RedirectTo = scenario == "redirect" ? $"{elsewhere.Url}/{FakeAzure.Key}" : null;
        azure.Drop = scenario == "drop";

        if (scenario == "timeout") {
            azure.Hold();
        }

        for (var i = 0; i < 6; i++) {
            await hotel.ChatAsync(frank, $"Line {i}");
        }

        await hotel.StatusAsync(staff);

        Assert.NotEmpty(azure.TranslateCalls);
        Assert.DoesNotContain(FakeAzure.Key, Everything(hotel, frank, hans, staff), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://api.cognitive.microsofttranslator.com")]
    [InlineData("https://microsofttranslator.com.evil.example")]
    [InlineData("https://evilmicrosofttranslator.com")]
    [InlineData("https://cognitiveservices.azure.com.evil.example/translator/text/v3.0")]
    [InlineData("https://x@api.cognitive.microsofttranslator.com")]
    [InlineData("http://127.0.0.1.evil.example")]
    [InlineData("ftp://api.cognitive.microsofttranslator.com")]
    [InlineData("not an address")]
    [InlineData("http://x@{loopback}")]
    public async Task ARefusedEndpointGetsNoRequestAndTheStatusSaysSo(string endpoint)
    {
        await using var azure = new FakeAzure();
        var address = endpoint.Replace("{loopback}", new Uri(azure.Url).Authority);
        await using var hotel = await Hotels.StartAsync(azure, ("azure_endpoint", address));
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();

        await hotel.ChatAsync(frank, "Hello");
        var status = await hotel.StatusAsync(staff);

        Assert.Contains("endpoint", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("refused", status, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeAzure.Key, Everything(hotel, frank, hans, staff));
        Assert.Empty(azure.Calls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("https://api.cognitive.microsofttranslator.com")]
    [InlineData("https://api-eur.cognitive.microsofttranslator.com/")]
    [InlineData("https://api-nam.cognitive.microsofttranslator.com")]
    [InlineData("https://api-apc.cognitive.microsofttranslator.com")]
    [InlineData("https://plushotel.cognitiveservices.azure.com/translator/text/v3.0")]
    [InlineData("http://127.0.0.1:1")]
    [InlineData("https://xn--bcher-kva.microsofttranslator.com")]
    public async Task AnAzureOrLoopbackEndpointIsNotRefused(string endpoint)
    {
        await using var azure = new FakeAzure();
        // Mode Off keeps the test from calling Azure.
        await using var hotel = await Hotels.StartAsync(azure, ("azure_endpoint", endpoint), ("mode", "Off"));
        var staff = await hotel.StaffAsync();

        var status = await hotel.StatusAsync(staff);

        Assert.DoesNotContain("refused", status, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/translator/text/v3.0")]
    [InlineData("/translator/text/v3.0/")]
    public async Task AnEndpointKeepsItsPath(string path)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, ("azure_endpoint", azure.Url + path));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["/translator/text/v3.0/languages", "/translator/text/v3.0/translate"], azure.Calls.Select(call => call.Path));
        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Theory]
    [InlineData("xx")]
    [InlineData("")]
    [InlineData("de;it")]
    [InlineData("ja")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("long")]
    public async Task APickOfALanguageThatIsNotOfferedChangesNothing(string language)
    {
        var bad = language == "long" ? new string('q', 4000) : language;
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "de");
        Assert.Equal("de", frank.State().Language);

        await hotel.SendFromClientAsync(frank, new PickMessage(bad, false));

        Assert.Equal(("de", true), (frank.Data<Choice>().Language, frank.Data<Choice>().Chat));
        Assert.Empty(hotel.Failures);

        if (bad != "") {
            Assert.DoesNotContain(bad, Sent(frank));
            Assert.DoesNotContain(frank.Messages.OfType<StateMessage>(), state => state.Language == bad);
        }

        await hotel.ClientReadyAsync(frank);
        Assert.Equal(("de", true), (frank.State().Language, frank.State().Chat));
    }

    [Fact]
    public async Task TheOnlyMessagesFromAClientAreAPickAndAnAskAndNeitherCarriesATextToTranslate()
    {
        var received = typeof(TranslatorPlugin).Assembly.GetTypes()
            .SelectMany(type => type.GetInterfaces())
            .Where(contract => contract.IsGenericType
                && (contract.GetGenericTypeDefinition() == typeof(IMessageHandler<>) || contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)))
            .Select(contract => contract.GetGenericArguments()[0]);
        Assert.Equal([typeof(PickMessage), typeof(TextsAskMessage)], received.OrderBy(message => message.Name));
        Assert.Equal(["Hashes"], typeof(TextsAskMessage).GetProperties().Select(property => property.Name));

        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        await using var hotel = await TextHotels.StartAsync(azure, files.Texts("/texts.json", "Buy a chair"));
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.SendFromClientAsync(frank, new PickMessage("Translate this for me", true));
        await hotel.AskHashesAsync(hans, "Translate this for me");
        var answers = await hotel.TranslateTextsAsync(hans, "Translate this for me");

        Assert.Equal([""], answers);
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(0, await hotel.Storage.Table<TextRow>().CountAsync());

        Assert.Equal(["[de] Buy a chair"], await hotel.TranslateTextsAsync(hans, "Buy a chair"));
        Assert.Equal(["Buy a chair"], azure.SentTexts());

        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(2, azure.TranslateCalls.Count);
    }

    private static async Task<List<string>> TranslationsOfAsync(string answer)
    {
        await using var azure = new FakeAzure();
        azure.Translate("Hello", "de", answer);
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hotel.Failures);

        return hans.Translated();
    }

    [Theory]
    [InlineData("Hallo\nWelt", "Hallo Welt")]
    [InlineData("Hallo\tda\u0001du\u007fund\rich\u0000ja", "Hallo da du und ich ja")]
    [InlineData("  Hallo  ", "Hallo")]
    [InlineData("\nHallo\n", "Hallo")]
    [InlineData("<b>Tom & \"Jerry\"</b>", "<b>Tom & \"Jerry\"</b>")]
    public async Task ATranslationIsSentAsPlainText(string answer, string sent) =>
        Assert.Equal([sent], await TranslationsOfAsync(answer));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t\u007f")]
    public async Task AnEmptyTranslationSendsNothing(string answer) =>
        Assert.Empty(await TranslationsOfAsync(answer));

    [Fact]
    public async Task ALongTranslationIsCutTo1000CharactersWithoutSplittingACodePoint()
    {
        var a = (int count) => new string('a', count);

        Assert.Equal([a(1000)], await TranslationsOfAsync(a(1000)));
        Assert.Equal([a(1000)], await TranslationsOfAsync(a(1500)));
        Assert.Equal([a(999)], await TranslationsOfAsync(a(999) + "😀b"));
        Assert.Equal([a(998) + "😀"], await TranslationsOfAsync(a(998) + "😀bb"));
    }

    [Fact]
    public async Task TheWordFilterOfTheHotelAppliesToATranslation()
    {
        await using var azure = new FakeAzure();
        azure.Translate("You are silly", "de", "Du bist doof");
        await using var hotel = await Hotels.StartAsync(azure);
        hotel.AddFilteredWord("doof", "***");
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "You are silly");
        await hotel.WhisperAsync(frank, hans, "You are silly");
        await hotel.SettleAsync();

        Assert.Equal(["Du bist ***", "Du bist ***"], hans.Translated());
        Assert.Equal("You are silly", hans.Lines()[0].Text);
    }

    [Fact]
    public async Task TheWordFilterOfTheRoomAppliesToTalkAndShoutButNotToAWhisper()
    {
        await using var azure = new FakeAzure();
        azure.Translate("I want cheese", "de", "Ich will Kaese");
        await using var hotel = await Hotels.StartAsync(azure);
        hotel.Rooms.AddRoom(Hotels.Lobby).FilteredWords.Add("Kaese");
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "I want cheese");
        await hotel.ChatAsync(frank, "I want cheese", ChatKind.Shout);
        await hotel.WhisperAsync(frank, hans, "I want cheese");
        await hotel.SettleAsync();

        Assert.Equal(["Ich will Bobba", "Ich will Bobba", "Ich will Kaese"], hans.Translated());
    }

    [Fact]
    public async Task ATranslationWithABannedWordIsNotSent()
    {
        await using var azure = new FakeAzure();
        azure.Translate("Come along", "de", "Komm ins bad hotel");
        await using var hotel = await Hotels.StartAsync(azure);
        hotel.AddBannedWord("badhotel");
        var (frank, hans) = await TalkersAsync(hotel);
        var luca = await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Come along");

        Assert.Empty(hans.Lines());
        Assert.Equal(["[it] Come along"], luca.Translated());
    }

    [Fact]
    public async Task AWordAddedToTheFilterLaterAppliesToACachedTranslation()
    {
        await using var azure = new FakeAzure();
        azure.Translate("You are silly", "de", "Du bist doof");
        await using var hotel = await Hotels.StartAsync(azure);
        var room = hotel.Rooms.AddRoom(Hotels.Lobby);
        room.FilteredWords.Add("bist");
        var (frank, hans) = await TalkersAsync(hotel);
        await hotel.ChatAsync(frank, "You are silly");

        room.FilteredWords.Clear();
        hotel.AddFilteredWord("doof", "***");
        await hotel.ChatAsync(frank, "You are silly");
        hotel.AddBannedWord("dubist");
        await hotel.ChatAsync(frank, "You are silly");

        Assert.Equal(["Du Bobba doof", "Du bist ***"], hans.Translated());
        Assert.Single(azure.TranslateCalls);
    }

    [Theory]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("en\nbadhotel\u202E")]
    [InlineData("en\n")]
    [InlineData("badhotel")]
    [InlineData("english")]
    [InlineData("e")]
    [InlineData("")]
    [InlineData("en-")]
    [InlineData("en_US")]
    [InlineData("zh-Hans-CN-TW")]
    [InlineData("60000")]
    [InlineData("70000")]
    public async Task ADetectedLanguageThatIsNotALanguageCodeFailsTheCall(string detected)
    {
        await using var azure = new FakeAzure { DetectedLanguage = int.TryParse(detected, out var length) ? new string('x', length) : detected };
        await using var hotel = await Hotels.StartRecordingFailuresAsync<TranslatorPlugin>(azure);
        hotel.AddBannedWord("badhotel");
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);

        azure.DetectedLanguage = "en";
        await hotel.ChatAsync(frank, "Hello");
        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(2, azure.TranslateCalls.Count);
    }

    [Fact]
    public async Task FiveAnswersWithABadDetectedLanguagePauseTheCalls()
    {
        await using var azure = new FakeAzure { DetectedLanguage = "<b>" };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, _) = await TalkersAsync(hotel);

        for (var i = 0; i < 6; i++) {
            await hotel.ChatAsync(frank, $"Line {i}");
        }

        Assert.Equal(5, azure.TranslateCalls.Count);
    }

    [Theory]
    [InlineData("fil")]
    [InlineData("ZH-hant")]
    [InlineData("zh-Hans")]
    [InlineData("sr-Latn-RS")]
    [InlineData("es-419")]
    public async Task ADetectedLanguageCodeIsPassedOn(string detected)
    {
        await using var azure = new FakeAzure { DetectedLanguage = detected };
        await using var hotel = await Hotels.StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var luca = await hotel.JoinAsync("Luca", "it");

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(detected, Assert.Single(luca.Lines()).From);
    }

    private static async Task<(FakePlayer Frank, FakePlayer Hans, FakePlayer Luca)> ThreeAsync(FakeHotel hotel) =>
        (await hotel.JoinAsync("Frank", "en"), await hotel.JoinAsync("Hans", "de"), await hotel.JoinAsync("Luca", "it"));

    [Fact]
    public async Task AnAnswerInAnotherOrderStillGivesEachReaderTheirLanguage()
    {
        await using var azure = new FakeAzure { ReverseOrder = true };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans, luca) = await ThreeAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(["[it] Hello"], luca.Translated());
    }

    [Fact]
    public async Task TheLanguageOfATranslationIsReadIgnoringCase()
    {
        await using var azure = new FakeAzure { ReverseOrder = true, AnswerTo = { ["de"] = "DE", ["it"] = "IT" } };
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans, luca) = await ThreeAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(["[it] Hello"], luca.Translated());
    }

    [Theory]
    [InlineData("not asked")]
    [InlineData("missing")]
    public async Task AReaderWhoseLanguageIsNotInTheAnswerGetsNoLineAndItIsNotRemembered(string wrong)
    {
        await using var azure = new FakeAzure();

        if (wrong == "missing") {
            azure.Omit.Add("de");
        }
        else {
            azure.AnswerTo["de"] = "fr";
        }

        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans, luca) = await ThreeAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Empty(hans.Lines());
        Assert.Equal(["[it] Hello"], luca.Translated());
        Assert.Empty(hotel.Failures);

        azure.Omit.Clear();
        azure.AnswerTo.Clear();
        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(["de"], azure.TranslateCalls[^1].To);
        Assert.Equal(2, azure.TranslateCalls.Count);
        Assert.Equal(["[de] Hello"], hans.Translated());
        Assert.Equal(["[it] Hello", "[it] Hello"], luca.Translated());
    }

    [Theory]
    [InlineData("\u202Agnp\u202B\u202C\u202D\u202E Hallo", "gnp Hallo")]
    [InlineData("\u2066Ha\u2067l\u2068lo\u2069", "Hallo")]
    [InlineData("\u200EHal\u200Flo\u061C", "Hallo")]
    [InlineData("\u200BHal\u2060lo\uFEFF", "Hallo")]
    [InlineData("\u200B Hallo \u202E", "Hallo")]
    public async Task ATranslationLosesTheCharactersThatHideOrReorderText(string answer, string sent) =>
        Assert.Equal([sent], await TranslationsOfAsync(answer));

    [Fact]
    public async Task ATranslationKeepsTheJoinersThatScriptsAndEmojiNeed()
    {
        const string answer = "می\u200Cخواهم 👩\u200D💻";

        Assert.Equal([answer], await TranslationsOfAsync(answer));
    }

    [Theory]
    [InlineData("\u200B")]
    [InlineData("\u2066\u2069")]
    [InlineData("\u202E \u200F\uFEFF")]
    public async Task ATranslationWithOnlyInvisibleCharactersSendsNothing(string answer) =>
        Assert.Empty(await TranslationsOfAsync(answer));

    [Theory]
    [InlineData("\u200C\u200D")]
    [InlineData("\u00AD")]
    [InlineData("\u3164")]
    [InlineData("\u2800")]
    [InlineData("\u115F\u1160\uFFA0")]
    [InlineData("\U000E0067\U000E0062\U000E007F")]
    [InlineData("\u034F\uFE0F")]
    [InlineData("\u200C \u00AD\u3164 \u2800 \U000E0020\u200D")]
    public async Task ATranslationWithoutAVisibleCharacterSendsNothingAndIsNotAskedAgain(string answer)
    {
        await using var azure = new FakeAzure();
        azure.Translate("Hello", "de", answer);
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");
        await hotel.ChatAsync(frank, "Hello");

        Assert.Empty(hans.Lines());
        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("😀")]
    [InlineData("?")]
    [InlineData("7")]
    [InlineData("Hal\u200Clo")]
    [InlineData("Hal\u200Dlo")]
    [InlineData("\U0001F3F4\U000E0067\U000E0062\U000E0073\U000E0063\U000E0074\U000E007F")]
    public async Task ATranslationWithAVisibleCharacterIsSentUnchanged(string answer) =>
        Assert.Equal([answer], await TranslationsOfAsync(answer));

    [Fact]
    public async Task ATranslationThatTheWordFilterLeavesWithoutAVisibleCharacterIsNotSent()
    {
        await using var azure = new FakeAzure();
        azure.Translate("You are silly", "de", "doof");
        await using var hotel = await Hotels.StartAsync(azure);
        hotel.AddFilteredWord("doof", "\u3164");
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "You are silly");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
    }

    [Fact]
    public async Task AnInvisibleCharacterDoesNotHideABannedWord()
    {
        await using var azure = new FakeAzure();
        azure.Translate("Come along", "de", "Komm ins bad\u200Bhotel");
        await using var hotel = await Hotels.StartAsync(azure);
        hotel.AddBannedWord("badhotel");
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Come along");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
    }

    [Theory]
    [InlineData("https://evil.invalid\uFF0F.microsofttranslator.com")]
    [InlineData("https://evil.invalid\u2044.microsofttranslator.com")]
    [InlineData("https://evil.invalid\uFF03.microsofttranslator.com")]
    [InlineData("https://evil.invalid\uFF1F.microsofttranslator.com")]
    [InlineData("https://evil.invalid\uFF20api.microsofttranslator.com")]
    [InlineData("https://\uFF41pi.cognitive.microsofttranslator.com")]
    [InlineData("https://\u0430pi.cognitive.microsofttranslator.com")]
    [InlineData("https://plush\u00F6tel.cognitiveservices.azure.com")]
    public async Task AHostWithACharacterOutsideAsciiIsRefused(string endpoint)
    {
        await using var azure = new FakeAzure();
        // Mode Off keeps the test from calling the address.
        await using var hotel = await Hotels.StartAsync(azure, ("azure_endpoint", endpoint), ("mode", "Off"));
        var staff = await hotel.StaffAsync();

        var status = await hotel.StatusAsync(staff);

        Assert.Contains("refused", status, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TheProxyOfTheMachineIsNotUsed()
    {
        await using var azure = new FakeAzure();
        using var proxy = new ProxyTrap(new Uri(azure.Url).Port);
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.ChatAsync(frank, "Hello");

        Assert.Equal(0, proxy.Connections);
        Assert.Equal(["[de] Hello"], hans.Translated());
    }

    [Theory]
    [InlineData("azure_key", "abc\r\nX-Evil: 1")]
    [InlineData("azure_key", "abc\ndef")]
    [InlineData("azure_key", "abc\u00E9def")]
    [InlineData("azure_region", "west\r\neurope")]
    [InlineData("azure_region", "west\neurope")]
    [InlineData("azure_region", "w\u00E9steurope")]
    public async Task AKeyOrRegionThatCannotBeAHeaderIsRefusedAndNeverSent(string setting, string value)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure, (setting, value));
        var (frank, hans) = await TalkersAsync(hotel);
        var staff = await hotel.StaffAsync();

        await hotel.ChatAsync(frank, "Hello");

        Assert.Contains("character", await hotel.StatusAsync(staff), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(azure.Calls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }
}
