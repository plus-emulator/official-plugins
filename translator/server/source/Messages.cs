using Plus.Plugin;

namespace Translator;

/// <param name="Languages">The languages that a player can pick.</param>
/// <param name="Chat">The player gets translations of chat lines.</param>
[Message("translator.state")]
public sealed record StateMessage(TranslatorMode Mode, IReadOnlyList<string> Languages, string Language, bool Chat);

[Message("translator.pick")]
public sealed record PickMessage(string Language, bool Chat);

/// <param name="Text">The line as the room saw it.</param>
/// <param name="From">The language that the service detected.</param>
[Message("translator.line")]
public sealed record LineMessage(PlayerId Sender, RoomId Room, string Text, string Translation, string From);

/// <summary>Keeps the language that each player picked, and tells the client parts what they can pick.</summary>
public sealed class Picks(CurrentConfig config, IClientMessages client, IPlayers players) : IEventHandler<ClientPartReady>, IMessageHandler<PickMessage>
{
    private (TranslatorMode Mode, string Languages, string HotelLanguage)? _announced;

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

    /// <summary>Sends the state to every ready client part when the mode or the languages changed since the last time.</summary>
    public async ValueTask AnnounceAsync()
    {
        var now = config.Value;
        var offer = (now.Mode, string.Join(',', now.Languages), now.HotelLanguage);

        if (_announced == offer) {
            return;
        }

        _announced = offer;

        foreach (var player in players.Online.Where(client.IsReady)) {
            await SendStateAsync(player);
        }
    }

    private ValueTask SendStateAsync(IPlayer player) =>
        client.SendAsync(player, new StateMessage(config.Value.Mode, config.Value.Languages, config.Value.LanguageOf(player), player.Data<Choice>().Chat));
}
