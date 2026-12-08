using Plus.Plugin;

namespace Fishing;

/// <param name="Tile">The water tile closest to the avatar.</param>
public sealed record Water(string ItemName, Tile Tile);

/// <summary>The deep water furni of each room. It runs on the plugin's queue only.</summary>
public sealed class Waters(IRooms rooms, ISettings<FishingSettings> settings, TimeProvider clock)
{
    /// <summary>Wired and other code can move furni without an event, so a map is read again after this time.</summary>
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(30);

    private readonly Dictionary<RoomId, (DateTimeOffset ReadAt, IReadOnlyList<FurniInfo> Water)> _rooms = [];

    public void Forget(RoomId roomId) => _rooms.Remove(roomId);

    public void ForgetAll() => _rooms.Clear();

    /// <summary>The deep water next to this tile, or null.</summary>
    public async ValueTask<Water?> NearAsync(RoomId roomId, Tile tile) => Near(await WaterAsync(roomId), tile, Math.Clamp(settings.Value.Reach, 1, 3));

    public static Water? Near(IReadOnlyList<FurniInfo> water, Tile tile, int reach) => water
        .Where(furni => tile.X >= furni.Tile.X - reach && tile.X < furni.Tile.X + furni.Width + reach
                        && tile.Y >= furni.Tile.Y - reach && tile.Y < furni.Tile.Y + furni.Length + reach)
        .Select(furni => new Water(furni.ItemName, new Tile(Math.Clamp(tile.X, furni.Tile.X, furni.Tile.X + furni.Width - 1), Math.Clamp(tile.Y, furni.Tile.Y, furni.Tile.Y + furni.Length - 1))))
        .FirstOrDefault();

    private async ValueTask<IReadOnlyList<FurniInfo>> WaterAsync(RoomId roomId)
    {
        var now = clock.GetUtcNow();

        if (_rooms.TryGetValue(roomId, out var known) && now - known.ReadAt < Fresh) {
            return known.Water;
        }

        var names = settings.Value.WaterFurni.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var room = await rooms.SnapshotAsync(roomId);
        IReadOnlyList<FurniInfo> water = room?.Furni.Where(furni => names.Contains(furni.ItemName)).ToList() ?? [];
        _rooms[roomId] = (now, water);

        return water;
    }
}

/// <summary>A changed furni can be water, so the map of its room is read again.</summary>
public sealed class WaterWatch(Waters waters)
    : IEventHandler<FurniPlaced>, IEventHandler<FurniMoved>, IEventHandler<FurniRotated>, IEventHandler<FurniPickedUp>, IEventHandler<RoomLoaded>
{
    public ValueTask HandleAsync(FurniPlaced e, EventContext context) => Forget(e.RoomId);

    public ValueTask HandleAsync(FurniMoved e, EventContext context) => Forget(e.RoomId);

    public ValueTask HandleAsync(FurniRotated e, EventContext context) => Forget(e.RoomId);

    public ValueTask HandleAsync(FurniPickedUp e, EventContext context) => Forget(e.RoomId);

    public ValueTask HandleAsync(RoomLoaded e, EventContext context) => Forget(e.Room.Id);

    private ValueTask Forget(RoomId roomId)
    {
        waters.Forget(roomId);

        return ValueTask.CompletedTask;
    }
}
