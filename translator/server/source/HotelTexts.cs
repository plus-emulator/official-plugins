using Plus.Plugin;

namespace Translator;

/// <summary>Translates the texts of the hotel for players who read another language than the hotel has.</summary>
public sealed class HotelTexts : IMessageHandler<TextsAskMessage>
{
    public ValueTask HandleAsync(TextsAskMessage message, MessageContext context) => ValueTask.CompletedTask;
}
