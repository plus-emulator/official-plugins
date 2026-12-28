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
public sealed record LineMessage(PlayerId Sender, string Text, string Translation, string From);

public sealed class Picks : IMessageHandler<PickMessage>
{
    public ValueTask HandleAsync(PickMessage message, MessageContext context) => ValueTask.CompletedTask;
}
