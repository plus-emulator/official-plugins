using Plus.Plugin;

namespace Translator;

/// <summary>Translates the texts of the hotel for players who read another language than the hotel has.</summary>
public sealed class HotelTexts(KnownTexts known) : IMessageHandler<TextsAskMessage>
{
    /// <summary>Ends when the downloads and calls that run beside the plugin's queue are done and have handed their results to it.</summary>
    public Task IdleAsync() => known.IdleAsync();

    public ValueTask HandleAsync(TextsAskMessage message, MessageContext context) => ValueTask.CompletedTask;
}
