using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

/// <summary>A translation never shows a word that its reader hides with their own word filter.</summary>
public sealed class ReaderFilterTests
{
    private static FailingWordFilter FilterOf(FakeHotel hotel) => (FailingWordFilter)hotel.Services.GetRequiredService<IWordFilter>();

    private static List<string> Warnings(FakeHotel hotel) =>
        hotel.Log.Where(line => line.Level == PluginLogLevel.Warning).Select(line => line.Message).ToList();

    private static List<(string Text, string Translation)> Seen(FakePlayer player) => player.Lines().Select(line => (line.Text, line.Translation)).ToList();

    private static FakeAzure Pumpkins()
    {
        var azure = new FakeAzure();
        azure.Translate("A pumpkin", "de", "Ein Kürbis");
        azure.Translate("A pumpkin", "it", "Una zucca");

        return azure;
    }

    private static Task<FakeHotel> StartAsync(FakeAzure azure) => Hotels.StartAsync<PluginWithFailingWordFilter>(azure);

    [Fact]
    public async Task AReaderWhoHidesAWordOfTheTranslationGetsItWithTheWordHidden()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var bob = await hotel.JoinAsync("Bob", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        bob.HideWords("kürbis");

        await hotel.ChatAsync(frank, "A pumpkin", ChatKind.Shout);

        Assert.Equal([new LineMessage(frank.Id, Hotels.Lobby.Id, ChatKind.Shout, "A pumpkin", "Ein Bobba", "en")], bob.Lines());
        Assert.Equal([new LineMessage(frank.Id, Hotels.Lobby.Id, ChatKind.Shout, "A pumpkin", "Ein Kürbis", "en")], greta.Lines());
    }

    [Fact]
    public async Task AReaderWhoHidesAWordOfTheLineGetsTheLineAsTheySeeItAndNoTranslation()
    {
        // The translation has the hidden word too: such a reader still gets no translation.
        await using var azure = new FakeAzure();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var bob = await hotel.JoinAsync("Bob", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        bob.HideWords("pumpkin");

        await hotel.ChatAsync(frank, "A    pumpkin", ChatKind.Shout);

        var line = Assert.Single(bob.Lines());
        Assert.Equal((frank.Id, Hotels.Lobby.Id, ChatKind.Shout, "A    Bobba", ""), (line.Sender, line.Room, line.Kind, line.Text, line.Translation));
        Assert.Equal([("A    pumpkin", "[de] A pumpkin")], Seen(greta));
    }

    [Fact]
    public async Task ALineFromMemoryIsHiddenForTheReadersWhoGetItThen()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var greta = await hotel.JoinAsync("Greta", "de");
        await hotel.ChatAsync(frank, "A pumpkin");
        var bob = await hotel.JoinAsync("Bob", "de");
        var paul = await hotel.JoinAsync("Paul", "de");
        bob.HideWords("Kürbis");
        paul.HideWords("pumpkin");

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal([("A pumpkin", "Ein Bobba")], Seen(bob));
        Assert.Equal([("A Bobba", "")], Seen(paul));
        Assert.Equal([("A pumpkin", "Ein Kürbis"), ("A pumpkin", "Ein Kürbis")], Seen(greta));
        Assert.Single(azure.TranslateCalls);
    }

    [Theory]
    [InlineData("Kürbis", "A pumpkin", "Ein Bobba")]
    [InlineData("pumpkin", "A Bobba", "")]
    public async Task AWhisperIsHiddenForItsTargetAndGoesToNobodyElse(string hidden, string text, string translation)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var bob = await hotel.JoinAsync("Bob", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        bob.HideWords(hidden);
        greta.HideWords(hidden);

        await hotel.WhisperAsync(frank, bob, "A pumpkin");
        await hotel.SettleAsync();

        var line = Assert.Single(bob.Lines());
        Assert.Equal((ChatKind.Whisper, text, translation), (line.Kind, line.Text, line.Translation));
        Assert.Empty(greta.Lines());
        Assert.NotEmpty(FilterOf(hotel).Hides);
        Assert.All(FilterOf(hotel).Hides, asked => Assert.Equal([bob.Id], asked.Readers));
    }

    [Fact]
    public async Task AReaderHidesAWordInTheTranslationAfterTheFilterOfTheHotel()
    {
        await using var azure = new FakeAzure();
        azure.Translate("This pumpkin", "de", "Dieser Kürbis ist Mist");
        await using var hotel = await StartAsync(azure);
        hotel.AddFilteredWord("Mist", "***");
        var frank = await hotel.JoinAsync("Frank", "en");
        var bob = await hotel.JoinAsync("Bob", "de");
        bob.HideWords("Kürbis");

        await hotel.ChatAsync(frank, "This pumpkin");

        Assert.Equal(["Dieser Bobba ist ***"], bob.Translated());
    }

    [Fact]
    public async Task EachLanguageIsHiddenForItsOwnReaders()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var bob = await hotel.JoinAsync("Bob", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        bob.HideWords("Kürbis", "zucca");
        luca.HideWords("pumpkin");

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal([("A pumpkin", "Ein Bobba")], Seen(bob));
        Assert.Equal([("A pumpkin", "Ein Kürbis")], Seen(greta));
        Assert.Equal([("A Bobba", "")], Seen(luca));
        var asked = FilterOf(hotel).Hides.ToList();
        Assert.Equal(new[] { bob.Id, greta.Id }.ToHashSet(), Assert.Single(asked, ask => ask.Text == "Ein Kürbis").Readers.ToHashSet());
        Assert.Equal(new[] { bob.Id, greta.Id, luca.Id }.ToHashSet(), asked.Where(ask => ask.Text == "A pumpkin").SelectMany(ask => ask.Readers).ToHashSet());
    }

    [Fact]
    public async Task OneCallForATextCarriesAllTheReadersWhoWouldGetIt()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var readers = new List<FakePlayer>();

        for (var number = 1; number <= 5; number++) {
            readers.Add(await hotel.JoinAsync($"Reader{number}", "de"));
        }

        await hotel.JoinAsync("Anna", "en");
        await hotel.JoinAsync("Carl", "de", chat: false);
        await hotel.JoinAsync("Dora", "de", room: Hotels.Garden);
        frank.HideWords("pumpkin");
        readers[0].HideWords("zebra");

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.All(readers, reader => Assert.Equal([("A pumpkin", "Ein Kürbis")], Seen(reader)));
        Assert.Empty(frank.Lines());
        var asked = FilterOf(hotel).Hides.ToList();
        Assert.Equal(["A pumpkin", "Ein Kürbis"], asked.Select(ask => ask.Text).Order());
        Assert.All(asked, ask => Assert.Equal(readers.Select(reader => reader.Id).OrderBy(id => id.Value), ask.Readers.OrderBy(id => id.Value)));
    }

    // Two lines can look the same to a reader. The client gives a translation to the oldest of them that still waits, so the
    // message that ends the wait of the first line comes before the translation of the second.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheLineWithoutTranslationComesBeforeTheTranslationOfALaterLineThatLooksTheSame(bool laterLineFromMemory)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Greta", "de");

        if (laterLineFromMemory) {
            await hotel.ChatAsync(frank, "A Bobba");
        }

        var bob = await hotel.JoinAsync("Bob", "de");
        bob.HideWords("pumpkin");

        if (laterLineFromMemory) {
            azure.Hold();
            await hotel.SayAsync(frank, "A pumpkin");
            await hotel.SayAsync(frank, "A Bobba");
            azure.Release();
            await hotel.SettleAsync();
        }
        else {
            await hotel.ChatAsync(frank, "A pumpkin");
            await hotel.ChatAsync(frank, "A Bobba");
        }

        Assert.Equal([("A Bobba", ""), ("A Bobba", "[de] A Bobba")], Seen(bob));
    }

    /// <summary>502 readers of German. The first and the last hide a word of the translation, the one before the last a word of the line.</summary>
    private static async Task<List<FakePlayer>> MoreReadersThanOneCallTakesAsync(FakeHotel hotel)
    {
        var readers = new List<FakePlayer>();

        for (var number = 1; number <= 502; number++) {
            readers.Add(await hotel.JoinAsync($"Reader{number}", "de"));
        }

        readers[0].HideWords("Kürbis");
        readers[500].HideWords("pumpkin");
        readers[501].HideWords("Kürbis");

        return readers;
    }

    [Fact]
    public async Task MoreThan500ReadersAreAskedAboutInGroupsAndEveryReaderGetsTheirOwnLine()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var readers = await MoreReadersThanOneCallTakesAsync(hotel);

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.All(readers, (reader, index) => Assert.Equal(
            [index switch { 0 or 501 => ("A pumpkin", "Ein Bobba"), 500 => ("A Bobba", ""), _ => ("A pumpkin", "Ein Kürbis") }],
            Seen(reader)));
        var asked = FilterOf(hotel).Hides.ToList();
        Assert.All(asked, ask => Assert.InRange(ask.Readers.Length, 1, 500));
        Assert.Equal(
            readers.Select(reader => reader.Id.Value).Order(),
            asked.Where(ask => ask.Text == "A pumpkin").SelectMany(ask => ask.Readers).Select(id => id.Value).Order());
        Assert.Equal(
            readers.Where((_, index) => index != 500).Select(reader => reader.Id.Value).Order(),
            asked.Where(ask => ask.Text == "Ein Kürbis").SelectMany(ask => ask.Readers).Select(id => id.Value).Order());
    }

    [Theory]
    [InlineData("A pumpkin")]
    [InlineData("Ein Kürbis")]
    public async Task WhenTheCallForOneGroupOfReadersFailsNobodyGetsTheTranslation(string failingText)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var readers = await MoreReadersThanOneCallTakesAsync(hotel);
        var calls = 0;
        // The second call for the text is the one for the readers after the first 500.
        FilterOf(hotel).DuringHide = asked => asked == failingText && ++calls == 2
            ? throw new PluginCallException(CallError.RateLimited, "The word filter is busy.")
            : Task.CompletedTask;

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal(2, calls);
        Assert.All(readers, reader => Assert.All(reader.Lines(), line => Assert.Empty(line.Translation)));
        Assert.Single(Warnings(hotel));
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task ALanguageWhoseReadersAllHideAWordOfTheLineIsNotAskedFor()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        var paolo = await hotel.JoinAsync("Paolo", "it");
        luca.HideWords("pumpkin");
        paolo.HideWords("pump");

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal(["de"], Assert.Single(azure.TranslateCalls).To);
        Assert.Equal([("A pumpkin", "Ein Kürbis")], Seen(hans));
        Assert.Equal([("A Bobba", "")], Seen(luca));
        Assert.Equal([("A Bobbakin", "")], Seen(paolo));
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        Assert.Equal((9, 1), await hotel.UsageAsync());
    }

    [Fact]
    public async Task ATranslationThatIsLongerAfterAWordIsHiddenIsCutToTheLongestTranslation()
    {
        // 250 words of 3 letters are 999 characters. With "Bobba" for each of them they are 1,499.
        var translation = string.Join(' ', Enumerable.Repeat("abc", 250));
        await using var azure = new FakeAzure();
        azure.Translate("A long line", "de", translation);
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var bob = await hotel.JoinAsync("Bob", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        bob.HideWords("abc");

        await hotel.ChatAsync(frank, "A long line");

        var hidden = Assert.Single(bob.Translated());
        Assert.Equal(1000, hidden.Length);
        Assert.Equal(string.Join(' ', Enumerable.Repeat("Bobba", 250))[..1000], hidden);
        Assert.Equal([translation], greta.Translated());
    }

    [Fact]
    public async Task ATranslationThatTheReaderFiltersCannotRunOnGoesToNobodyAndTheOtherLanguagesStillGo()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        FilterOf(hotel).FailingHide.Add("[de]");

        await hotel.ChatAsync(frank, "Purple giraffe");
        await hotel.ChatAsync(frank, "Purple giraffe");

        Assert.Empty(hans.Lines());
        Assert.Empty(greta.Lines());
        Assert.Equal(["[it] Purple giraffe", "[it] Purple giraffe"], luca.Translated());
        Assert.DoesNotContain("giraffe", Assert.Single(Warnings(hotel)), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(hotel.Failures);

        FilterOf(hotel).FailingHide.Clear();
        await hotel.ChatAsync(frank, "Purple giraffe");
        Assert.Equal(["[de] Purple giraffe"], hans.Translated());
    }

    [Fact]
    public async Task ALineThatTheReaderFiltersCannotRunOnGetsNoTranslationAtAll()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        FilterOf(hotel).FailingHide.Add("pumpkin");

        await hotel.ChatAsync(frank, "A pumpkin");
        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Empty(hans.Lines());
        Assert.Empty(luca.Lines());
        Assert.Single(Warnings(hotel));
        Assert.Empty(hotel.Failures);

        FilterOf(hotel).FailingHide.Clear();
        await hotel.ChatAsync(frank, "A pumpkin");
        Assert.Equal(["Ein Kürbis"], hans.Translated());
        Assert.Equal(["Una zucca"], luca.Translated());
    }

    [Fact]
    public async Task TheHotelFilterAndTheReaderFiltersShareOneWarningAMinute()
    {
        await using var azure = new FakeAzure();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        await hotel.JoinAsync("Luca", "it");
        FilterOf(hotel).Failing.Add("[it]");
        FilterOf(hotel).FailingHide.Add("[de]");

        await hotel.ChatAsync(frank, "Hello");

        Assert.Single(Warnings(hotel));
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("mode", "Off")]
    [InlineData("mode", "Ui")]
    [InlineData("azure_key", "0123456789abcdef0123456789abcdef")]
    [InlineData("azure_region", "westeurope")]
    [InlineData("azure_endpoint", "another")]
    public async Task ASettingThatStopsTheLineWhileTheFiltersRunSendsNothingToAzure(string setting, string value)
    {
        await using var azure = Pumpkins();
        await using var other = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        While(hotel, "the filters for the line", () => hotel.ChangeSettingAsync(setting, value == "another" ? other.Url : value));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(other.TranslateCalls);
        Assert.All(hans.Lines(), line => Assert.Empty(line.Translation));
        var month = hotel.Services.GetRequiredService<Budget>().Month;
        Assert.Equal((0, 0), (month.Characters, month.Calls));
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task WhisperTranslationTurnedOffWhileTheFiltersRunSendsNothingToAzure()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        While(hotel, "the filters for the line", () => hotel.ChangeSettingAsync("translate_whispers", "false"));

        await hotel.WhisperAsync(frank, hans, "A pumpkin");
        await hotel.SettleAsync();

        Assert.Empty(azure.TranslateCalls);
        Assert.All(hans.Lines(), line => Assert.Empty(line.Translation));
    }

    [Theory]
    [InlineData("mode", "Off")]
    [InlineData("azure_key", "0123456789abcdef0123456789abcdef")]
    public async Task ASettingThatStopsTheLineWhileTheFiltersRunAlsoStopsATranslationFromMemory(string setting, string value)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        await hotel.ChatAsync(frank, "A pumpkin");
        While(hotel, "the filters for the line", () => hotel.ChangeSettingAsync(setting, value));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal(["Ein Kürbis"], hans.Translated().Where(translation => translation != ""));
        Assert.Single(azure.TranslateCalls);
    }

    [Theory]
    [InlineData("the check", "Off")]
    [InlineData("the check", "Ui")]
    [InlineData("the filters for the translation", "Off")]
    [InlineData("the filters for the translation", "Ui")]
    public async Task AFinishedTranslationDoesNotGoOutWhenChatIsTurnedOffWhileItIsChecked(string call, string mode)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        While(hotel, call, () => hotel.ChangeSettingAsync("mode", mode));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("leaves")]
    [InlineData("turns the chat off")]
    public async Task ALineThatNobodyReadsAnyMoreWhenTheFiltersAreDoneSendsNothingToAzure(string change)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var hans = await hotel.JoinAsync("Hans", "de");
        While(hotel, "the filters for the line", () => ChangeAsync(hotel, hans, change));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    public static TheoryData<string, string> Changes()
    {
        var data = new TheoryData<string, string>();

        foreach (var call in new[] { "the check", "the filters for the line", "the filters for the translation" }) {
            foreach (var change in new[] { "leaves", "moves", "logs out", "turns the chat off", "picks another language", "goes idle" }) {
                data.Add(call, change);
            }
        }

        return data;
    }

    private static async Task ChangeAsync(FakeHotel hotel, FakePlayer player, string change)
    {
        switch (change) {
            case "leaves":
                await hotel.LeaveRoomAsync(player);
                break;
            case "moves":
                await hotel.EnterRoomAsync(player, Hotels.Garden);
                break;
            case "logs out":
                await hotel.LogoutAsync(player);
                break;
            case "turns the chat off":
                player.Data<Choice>().Chat = false;
                break;
            case "picks another language":
                player.Data<Choice>().Language = "it";
                break;
            case "picks the speaker's language":
                player.Data<Choice>().Language = "en";
                break;
            case "turns the chat on":
                player.Data<Choice>().Chat = true;
                break;
            default:
                player.IsIdle = true;
                break;
        }
    }

    /// <summary>Makes the change once, while the named call runs for the line "A pumpkin" or for its translation.</summary>
    private static void While(FakeHotel hotel, string call, Func<Task> change)
    {
        var done = false;
        Func<string, Task> Once(string text) => async asked =>
        {
            if (!done && asked == text) {
                done = true;
                await change();
            }
        };

        if (call == "the check") {
            FilterOf(hotel).DuringCheck = Once("Ein Kürbis");
        }
        else {
            FilterOf(hotel).DuringHide = Once(call == "the filters for the line" ? "A pumpkin" : "Ein Kürbis");
        }
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task APlayerWhoNoLongerReadsAfterTheLastCallGetsNothing(string call, string change)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        var stays = await hotel.JoinAsync("Hans", "de");
        var changes = await hotel.JoinAsync("Bob", "de");
        changes.HideWords("Kürbis");
        While(hotel, call, () => ChangeAsync(hotel, changes, change));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal(["Ein Kürbis"], stays.Translated());
        Assert.Empty(changes.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("leaves")]
    [InlineData("turns the chat off")]
    public async Task APlayerWhoNoLongerReadsGetsNoLineWithoutTranslationEither(string change)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");
        var changes = await hotel.JoinAsync("Bob", "de");
        changes.HideWords("pumpkin");
        While(hotel, "the filters for the line", () => ChangeAsync(hotel, changes, change));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Empty(changes.Lines());
        Assert.Empty(hotel.Failures);
    }

    // The plugin process changes a player only on the plugin's queue, so a change that happens during a call is there only after
    // the item of the queue that waits for the call. The fake hotel changes a player at once, so these tests queue the change.
    private static Func<Task> Queued(FakeHotel hotel, Func<Task> change) => () =>
    {
        hotel.Services.GetRequiredService<IPluginQueue>().Post(_ => new ValueTask(change()));

        return Task.CompletedTask;
    };

    private static Func<Task> Queued(FakeHotel hotel, FakePlayer player, string change) => Queued(hotel, () => ChangeAsync(hotel, player, change));

    private static (long Characters, long Calls) Counted(FakeHotel hotel)
    {
        var month = hotel.Services.GetRequiredService<Budget>().Month;

        return (month.Characters, month.Calls);
    }

    public static TheoryData<string> PlayerChanges() => ["turns the chat off", "goes idle", "leaves", "moves", "logs out", "picks the speaker's language"];

    [Theory]
    [MemberData(nameof(PlayerChanges))]
    public async Task WhenTheOnlyReaderChangesWhileTheFirstFilterCallRunsNothingGoesToAzure(string change)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        While(hotel, "the filters for the line", Queued(hotel, hans, change));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Empty(azure.TranslateCalls);
        Assert.Equal((0, 0), Counted(hotel));
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [MemberData(nameof(PlayerChanges))]
    public async Task AReaderWhoChangesWhileTheFirstFilterCallRunsCostsNothingAndTheOtherReaderGetsTheLine(string change)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var greta = await hotel.JoinAsync("Greta", "de");
        var luca = await hotel.JoinAsync("Luca", "it");
        While(hotel, "the filters for the line", Queued(hotel, luca, change));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal(["de"], Assert.Single(azure.TranslateCalls).To);
        Assert.Equal(("A pumpkin".Length, 1), Counted(hotel));
        Assert.Equal(["Ein Kürbis"], greta.Translated());
        Assert.Empty(luca.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task ASpeakerWhoSharesTheReadersLanguageAfterTheFirstFilterCallCostsNothing()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        // Frank picked no language, so he has that of the hotel.
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");
        While(hotel, "the filters for the line", () => hotel.ChangeSettingAsync("hotel_language", "de"));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Empty(azure.TranslateCalls);
        Assert.Equal((0, 0), Counted(hotel));
        Assert.Empty(hans.Lines());
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("turns the chat off")]
    [InlineData("goes idle")]
    [InlineData("leaves")]
    [InlineData("moves")]
    [InlineData("logs out")]
    public async Task AReaderWhoHidesAWordOfTheLineAndNoLongerReadsAfterTheFirstFilterCallGetsNothing(string change)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var bob = await hotel.JoinAsync("Bob", "de");
        bob.HideWords("pumpkin");
        While(hotel, "the filters for the line", Queued(hotel, bob, change));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Empty(bob.Lines());
        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hotel.Failures);
    }

    [Fact]
    public async Task AReaderWhoStartsToReadWhileTheFirstFilterCallRunsGetsNothing()
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var greta = await hotel.JoinAsync("Greta", "de");
        var late = await hotel.JoinAsync("Late", "de", chat: false);
        While(hotel, "the filters for the line", Queued(hotel, late, "turns the chat on"));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal(["Ein Kürbis"], greta.Translated());
        Assert.Empty(late.Lines());
    }

    public static TheoryData<string, bool> LastCallPlayerChanges()
    {
        var data = new TheoryData<string, bool>();

        foreach (var change in new[] { "turns the chat off", "goes idle", "leaves", "moves", "logs out", "picks the speaker's language" }) {
            data.Add(change, false);
            data.Add(change, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LastCallPlayerChanges))]
    public async Task AReaderWhoChangesWhileTheLastFilterCallRunsGetsNothing(string change, bool fromMemory)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var greta = await hotel.JoinAsync("Greta", "de");
        var hans = await hotel.JoinAsync("Hans", "de");

        if (fromMemory) {
            await hotel.ChatAsync(frank, "A pumpkin");
        }

        var (before, beforeOfHans) = (greta.Lines().Count, hans.Lines().Count);
        While(hotel, "the filters for the translation", Queued(hotel, hans, change));

        await hotel.ChatAsync(frank, "A pumpkin");

        Assert.Equal(before + 1, greta.Lines().Count);
        Assert.Equal(beforeOfHans, hans.Lines().Count);
        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("translate_whispers", "false", false)]
    [InlineData("translate_whispers", "false", true)]
    [InlineData("azure_region", "westeurope", false)]
    [InlineData("azure_region", "westeurope", true)]
    [InlineData("azure_key", "0123456789abcdef0123456789abcdef", false)]
    [InlineData("azure_key", "0123456789abcdef0123456789abcdef", true)]
    [InlineData("mode", "Off", false)]
    [InlineData("mode", "Off", true)]
    public async Task ASettingThatChangesWhileTheLastFilterCallRunsStopsTheTranslation(string setting, string value, bool fromMemory)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");

        async Task SayAsync()
        {
            if (setting == "translate_whispers") {
                await hotel.WhisperAsync(frank, hans, "A pumpkin");
                await hotel.SettleAsync();
            }
            else {
                await hotel.ChatAsync(frank, "A pumpkin");
            }
        }

        if (fromMemory) {
            await SayAsync();
        }

        var before = hans.Lines().Count;
        While(hotel, "the filters for the translation", () => hotel.ChangeSettingAsync(setting, value));

        await SayAsync();

        Assert.Equal(before, hans.Lines().Count);
        Assert.Single(azure.TranslateCalls);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheOrderOfTwoLinesThatLookTheSameStaysWhenTheFirstFilterCallIsSlow(bool laterLineFromMemory)
    {
        await using var azure = new FakeAzure();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        await hotel.JoinAsync("Greta", "de");

        if (laterLineFromMemory) {
            await hotel.ChatAsync(frank, "A Bobba");
        }

        var bob = await hotel.JoinAsync("Bob", "de");
        bob.HideWords("pumpkin");
        var slow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        FilterOf(hotel).DuringHide = asked => asked == "A pumpkin" ? slow.Task : Task.CompletedTask;

        // The second line waits in the queue while the first one waits for the filters.
        var first = hotel.SayAsync(frank, "A pumpkin");
        await hotel.SayAsync(frank, "A Bobba");
        slow.SetResult();
        await first.WaitAsync(TimeSpan.FromSeconds(30));
        await hotel.SettleAsync();

        Assert.Equal([("A Bobba", ""), ("A Bobba", "[de] A Bobba")], Seen(bob));
    }

    [Theory]
    [InlineData("A pumpkin", false)]
    [InlineData("Ein Kürbis", false)]
    [InlineData("Ein Kürbis", true)]
    public async Task AStopWhileALineWaitsForTheFiltersEndsAndLeavesNoCallUncounted(string waitingFor, bool fromMemory)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        await hotel.JoinAsync("Hans", "de");

        if (fromMemory) {
            await hotel.ChatAsync(frank, "A pumpkin");
        }

        var translations = hotel.Services.GetRequiredService<Translations>();
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waits = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        FilterOf(hotel).DuringHide = asked =>
        {
            if (asked != waitingFor) {
                return Task.CompletedTask;
            }

            waits.TrySetResult();

            return held.Task;
        };

        // The line, or the answer of Azure for it, waits in the queue of the plugin for the filters.
        var said = hotel.SayAsync(frank, "A pumpkin");
        Task driven = said;
        var clock = Stopwatch.StartNew();

        while (!waits.Task.IsCompleted) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "The plugin did not ask the filters.");

            if (driven.IsCompleted) {
                driven = hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            }

            await Task.Delay(1);
        }

        await hotel.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));
        held.SetResult();
        await driven.WaitAsync(TimeSpan.FromSeconds(30));
        await translations.IdleAsync().WaitAsync(TimeSpan.FromSeconds(30));

        var saved = await hotel.Storage.Table<UsageRow>().GetAsync("2026-12");
        Assert.InRange(azure.TranslateCalls.Count, 0, saved?.Calls ?? 0);
        Assert.Empty(hotel.Failures);
    }

    [Theory]
    [InlineData("the filters for the line", false)]
    [InlineData("the check", false)]
    [InlineData("the filters for the translation", false)]
    [InlineData("the filters for the line", true)]
    [InlineData("the check", true)]
    [InlineData("the filters for the translation", true)]
    public async Task IdleAsyncIsNotDoneWhileAFilterCallOfALineIsHeld(string call, bool fromMemory)
    {
        await using var azure = Pumpkins();
        await using var hotel = await StartAsync(azure);
        var frank = await hotel.JoinAsync("Frank");
        var hans = await hotel.JoinAsync("Hans", "de");

        if (fromMemory) {
            await hotel.ChatAsync(frank, "A pumpkin");
        }

        var translations = hotel.Services.GetRequiredService<Translations>();
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waits = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        While(hotel, call, () =>
        {
            waits.TrySetResult();

            return held.Task;
        });

        Task driven = hotel.SayAsync(frank, "A pumpkin");
        var clock = Stopwatch.StartNew();

        while (!waits.Task.IsCompleted) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), "The plugin did not ask the filters.");

            if (driven.IsCompleted) {
                driven = hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            }

            await Task.Delay(1);
        }

        // A call beside the queue can still be on its way to its end here, so IdleAsync gets a moment.
        var idle = translations.IdleAsync();
        await Task.Delay(200);
        Assert.False(idle.IsCompleted);

        held.SetResult();
        await driven.WaitAsync(TimeSpan.FromSeconds(30));
        await hotel.SettleAsync();

        Assert.True(translations.IdleAsync().IsCompletedSuccessfully);
        Assert.Equal(fromMemory ? ["Ein Kürbis", "Ein Kürbis"] : ["Ein Kürbis"], hans.Translated());
        Assert.Empty(hotel.Failures);
    }
}
