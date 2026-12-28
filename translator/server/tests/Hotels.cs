using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

internal static class Hotels
{
    public const string StatusKey = "translator.status";

    public static readonly RoomInfo Lobby = new(new(1), "Lobby", new(99), "Owner");
    public static readonly RoomInfo Garden = new(new(2), "Garden", new(99), "Owner");

    public static readonly string[] DefaultLanguages = ["en", "de", "es", "fi", "fr", "it", "nl", "pt", "tr"];

    /// <summary>A hotel with a key and the fake Azure as its endpoint. The long timeout keeps a busy machine from failing a call.</summary>
    public static Task<FakeHotel> StartAsync(FakeAzure azure, params (string Name, string Value)[] settings) => StartAsync(azure, null, settings);

    public static async Task<FakeHotel> StartAsync(FakeAzure azure, DateTimeOffset? startsAt, params (string Name, string Value)[] settings)
    {
        var hotel = await FakeHotel.StartAsync<TranslatorPlugin>(options =>
        {
            options.StartsAt = startsAt ?? options.StartsAt;
            Set(options, azure, settings);
        });
        await hotel.SettleAsync();

        return hotel;
    }

    /// <summary>A hotel that runs a plugin class of a test, which replaces a part of the hotel or adds rows before the start.</summary>
    public static Task<FakeHotel> StartAsync<TPlugin>(FakeAzure azure, params (string Name, string Value)[] settings) where TPlugin : TranslatorPlugin, new() =>
        StartAsync<TPlugin>(azure, null, true, settings);

    public static Task<FakeHotel> StartAsync<TPlugin>(FakeAzure azure, DateTimeOffset startsAt, params (string Name, string Value)[] settings) where TPlugin : TranslatorPlugin, new() =>
        StartAsync<TPlugin>(azure, startsAt, true, settings);

    /// <summary>A failure of plugin code is only listed in <see cref="FakeHotel.Failures"/>, so a test can assert on what still happened.</summary>
    public static Task<FakeHotel> StartRecordingFailuresAsync<TPlugin>(FakeAzure azure, params (string Name, string Value)[] settings) where TPlugin : TranslatorPlugin, new() =>
        StartAsync<TPlugin>(azure, null, false, settings);

    private static async Task<FakeHotel> StartAsync<TPlugin>(FakeAzure azure, DateTimeOffset? startsAt, bool throwFailures, (string Name, string Value)[] settings) where TPlugin : TranslatorPlugin, new()
    {
        var hotel = await FakeHotel.StartAsync<TPlugin>(options =>
        {
            options.PluginId = "translator";
            options.Classes = typeof(TranslatorPlugin).Assembly.GetTypes().Where(type => type != typeof(TranslatorPlugin)).ToList();
            options.ThrowFailures = throwFailures;
            options.StartsAt = startsAt ?? options.StartsAt;
            Set(options, azure, settings);
        });
        await hotel.SettleAsync();

        return hotel;
    }

    public static void Set(FakeHotelOptions options, FakeAzure azure, params (string Name, string Value)[] settings)
    {
        options.Settings["azure_key"] = FakeAzure.Key;
        options.Settings["azure_endpoint"] = azure.Url;
        options.Settings["timeout_ms"] = "5000";

        foreach (var (name, value) in settings) {
            options.Settings[name] = value;
        }
    }

    /// <summary>Waits for the calls beside the plugin's queue, then lets the queue run what they handed to it.</summary>
    public static async Task SettleAsync(this FakeHotel hotel)
    {
        var translations = hotel.Services.GetRequiredService<Translations>();

        for (var pass = 0; pass < 2; pass++) {
            await translations.IdleAsync().WaitAsync(TimeSpan.FromSeconds(30));

            // The plugin ignores this event. Publishing it runs the work that waits in the queue.
            await hotel.PublishAsync(new RoomLoaded(Garden));
        }
    }

    public static async Task<FakePlayer> JoinAsync(this FakeHotel hotel, string name, string? language = null, bool chat = true, bool ready = true, RoomInfo? room = null)
    {
        var player = await hotel.LoginAsync(name);
        await hotel.EnterRoomAsync(player, room ?? Lobby);

        if (ready) {
            await hotel.ClientReadyAsync(player);
        }

        if (language != null) {
            await hotel.SendFromClientAsync(player, new PickMessage(language, chat));
        }

        return player;
    }

    public static async Task ChatAsync(this FakeHotel hotel, FakePlayer player, string text, ChatKind kind = ChatKind.Talk)
    {
        await hotel.SayAsync(player, text, kind);
        await hotel.SettleAsync();
    }

    public static async Task ChangeAsync(this FakeHotel hotel, string name, string value)
    {
        await hotel.ChangeSettingAsync(name, value);
        await hotel.SettleAsync();
    }

    /// <summary>A player with the key of <c>:translator</c>, in another room, so that they are never a listener.</summary>
    public static async Task<FakePlayer> StaffAsync(this FakeHotel hotel) => (await hotel.JoinAsync("Staff", room: Garden)).Grant(StatusKey);

    public static async Task<string> StatusAsync(this FakeHotel hotel, FakePlayer staff)
    {
        var before = staff.Whispers.Count;
        await hotel.SayAsync(staff, ":translator");
        var answer = string.Join('\n', staff.Whispers.Skip(before));
        Assert.NotEmpty(answer);

        return answer;
    }

    public static List<LineMessage> Lines(this FakePlayer player) => player.Messages.OfType<LineMessage>().ToList();

    public static List<string> Translated(this FakePlayer player) => player.Lines().Select(line => line.Translation).ToList();

    public static StateMessage State(this FakePlayer player)
    {
        var state = player.Messages.OfType<StateMessage>().LastOrDefault();
        Assert.NotNull(state);

        return state;
    }

    public static async Task<(long Characters, long Calls)> UsageAsync(this FakeHotel hotel, string month = "2026-12")
    {
        var row = await hotel.Storage.Table<UsageRow>().GetAsync(month);
        Assert.NotNull(row);

        return (row.Characters, row.Calls);
    }
}
