using Plus.Plugin;

namespace Translator;

/// <param name="Languages">The languages that a player can pick.</param>
/// <param name="Chat">The player gets translations of chat lines.</param>
/// <param name="HotelLanguage">The language of the hotel texts. A player with this language needs no translation of them.</param>
/// <param name="Picked">The player picked a language before.</param>
/// <param name="TextsPerMinute">The hashes that the player can ask for in a minute. 0 means no limit.</param>
[Message("translator.state")]
public sealed record StateMessage(TranslatorMode Mode, IReadOnlyList<string> Languages, string Language, bool Chat)
{
    public string HotelLanguage { get; init; } = "";
    public bool Picked { get; init; }
    public int TextsPerMinute { get; init; }
}

[Message("translator.pick")]
public sealed record PickMessage(string Language, bool Chat);

/// <param name="Kind">The kind of the line, because a player can whisper the words of an earlier line.</param>
/// <param name="Text">The line as the room saw it, or as the player sees it when the player hides a word of it.</param>
/// <param name="Translation">Empty when the player hides a word of the line, so that the client waits no longer for a translation of it.</param>
/// <param name="From">The language that the service detected.</param>
[Message("translator.line")]
public sealed record LineMessage(PlayerId Sender, RoomId Room, ChatKind Kind, string Text, string Translation, string From);

/// <summary>Asks for the translations of hotel texts. The client never sends a text, only the hash of a text that the hotel has.</summary>
/// <param name="Hashes">At most 300 hashes, as <see cref="TextHash.Of"/> writes them.</param>
[Message("translator.texts.ask")]
public sealed record TextsAskMessage(IReadOnlyList<string> Hashes);

/// <param name="Text">The translation. Empty when this text has no translation, so the client does not ask again.</param>
public sealed record TextAnswer(string Hash, string Text)
{
    // A record writes all its values, and a hotel text must not reach a log line.
    public override string ToString() => Hash;
}

/// <param name="HotelLanguage">The language that the texts are translated from.</param>
/// <param name="Language">The language of the translations.</param>
[Message("translator.texts")]
public sealed record TextsMessage(string HotelLanguage, string Language, IReadOnlyList<TextAnswer> Texts);

public sealed class ClientSender(IClientMessages client, TimeProvider clock, IPluginLog log)
{
    private readonly RareWarning _warning = new(clock, log);
    private volatile bool _isStopped;

    /// <summary>The queue still runs after the stop of the plugin, but no client gets a message then. Any thread may read it.</summary>
    public bool IsStopped => _isStopped;

    public void Stop() => _isStopped = true;

    /// <summary>Sends a message and says whether it went out, so that one player who cannot be reached does not stop the others.</summary>
    public async ValueTask<bool> TrySendAsync(IPlayer player, object message)
    {
        if (IsStopped) {
            return false;
        }

        try {
            await client.SendAsync(player, message);

            return true;
        }
        catch (PluginCallException) {
            _warning.Write($"A message did not reach the client of player {player.Id}. The log shows this at most once a minute, for all players together.");

            return false;
        }
    }
}

/// <summary>Keeps the language that each player picked, and tells the client parts what they can pick.</summary>
public sealed class Picks(CurrentConfig config, IClientMessages client, ClientSender sender, IPlayers players) : IEventHandler<ClientPartReady>, IMessageHandler<PickMessage>
{
    private readonly HashSet<PlayerId> _missed = [];
    private (TranslatorMode Mode, string Languages, string HotelLanguage, int TextsPerMinute)? _announced;

    public ValueTask HandleAsync(ClientPartReady e, EventContext context) => SendStateAsync(e.Player);

    public async ValueTask HandleAsync(PickMessage message, MessageContext context)
    {
        if (config.Value.Offered(message.Language) is not { } language) {
            return;
        }

        var choice = context.Player.Data<Choice>();
        choice.Language = language;
        choice.Chat = message.Chat;
        await SendStateAsync(context.Player);
    }

    /// <summary>
    /// Sends the state to every ready client part when the mode, the languages or the texts for each minute changed since the last time.
    /// Without a change, only the players whom the last state did not reach get it.
    /// </summary>
    public async ValueTask AnnounceAsync()
    {
        var now = config.Value;
        var offer = (now.Mode, string.Join(',', now.Languages), now.HotelLanguage, now.PlayerTextsPerMinute);

        var changed = _announced != offer;
        _announced = offer;

        foreach (var player in players.Online.Where(player => client.IsReady(player) && (changed || _missed.Contains(player.Id)))) {
            await SendStateAsync(player);
        }
    }

    private async ValueTask SendStateAsync(IPlayer player)
    {
        var (now, choice) = (config.Value, player.Data<Choice>());
        var state = new StateMessage(now.Mode, now.Languages, now.LanguageOf(player), choice.Chat)
        {
            HotelLanguage = now.HotelLanguage,
            Picked = choice.Language != "",
            TextsPerMinute = now.PlayerTextsPerMinute,
        };

        if (await sender.TrySendAsync(player, state)) {
            _missed.Remove(player.Id);
        }
        else {
            _missed.Add(player.Id);
        }
    }
}
