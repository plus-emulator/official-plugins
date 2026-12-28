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
    public async Task TheOnlyMessageFromAClientIsAPickAndItTranslatesNothing()
    {
        var received = typeof(TranslatorPlugin).Assembly.GetTypes()
            .SelectMany(type => type.GetInterfaces())
            .Where(contract => contract.IsGenericType
                && (contract.GetGenericTypeDefinition() == typeof(IMessageHandler<>) || contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)))
            .Select(contract => contract.GetGenericArguments()[0]);
        Assert.Equal([typeof(PickMessage)], received);

        await using var azure = new FakeAzure();
        await using var hotel = await Hotels.StartAsync(azure);
        var (frank, hans) = await TalkersAsync(hotel);

        await hotel.SendFromClientAsync(frank, new PickMessage("Translate this for me", true));
        await hotel.SettleAsync();
        Assert.Empty(azure.TranslateCalls);

        await hotel.ChatAsync(frank, "Hello");
        Assert.Single(azure.TranslateCalls);
        Assert.Equal(["[de] Hello"], hans.Translated());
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
}
