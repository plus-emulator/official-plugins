using Plus.Plugin;

namespace BuildBar;

/// <summary>Gives a furni that the player placed from the bar the height and the state of the bar.</summary>
public sealed class Placements(IRooms rooms, IFurniDirectory furniture) : IMessageHandler<UseMessage>, IEventHandler<FurniPlaced>
{
    public ValueTask HandleAsync(UseMessage message, MessageContext context) => throw new NotImplementedException($"{rooms} {furniture}");

    public ValueTask HandleAsync(FurniPlaced e, EventContext context) => ValueTask.CompletedTask;
}
