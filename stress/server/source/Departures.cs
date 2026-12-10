using Plus.Plugin;

namespace Stress;

/// <summary>When a player who made stress avatars leaves the room, all stress avatars of the room leave. A room that loads again starts empty.</summary>
public sealed class Departures(IRooms rooms, Crowds crowds) : IEventHandler<PlayerLeftRoom>, IEventHandler<RoomLoaded>
{
    public async ValueTask HandleAsync(PlayerLeftRoom e, EventContext context)
    {
        if (crowds.Find(e.RoomId) is not { } crowd || !crowd.Spawners.Contains(e.Player.Id)) {
            return;
        }

        crowds.Forget(e.RoomId);

        try {
            await rooms.RemoveTemporaryAvatarsAsync(e.RoomId);
        }
        catch (PluginCallException error) when (error.Error == CallError.NotFound) {
        }
    }

    public ValueTask HandleAsync(RoomLoaded e, EventContext context)
    {
        crowds.Forget(e.Room.Id);

        return ValueTask.CompletedTask;
    }
}
