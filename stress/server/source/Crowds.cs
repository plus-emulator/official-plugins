using Plus.Plugin;

namespace Stress;

/// <summary>The stress avatars of each room. Everything runs on the plugin's queue, so nothing needs a lock.</summary>
public sealed class Crowds
{
    public const int MostPerRoom = 2000;

    private readonly Dictionary<RoomId, Crowd> _rooms = [];
    private int _named;

    /// <summary>When each player last asked for new stress avatars.</summary>
    public Dictionary<PlayerId, DateTimeOffset> LastSpawn { get; } = [];

    /// <summary>A new number for the name of the next avatar.</summary>
    public int NextNumber() => ++_named;

    public Crowd? Find(RoomId roomId) => _rooms.GetValueOrDefault(roomId);

    public Crowd For(RoomId roomId)
    {
        if (!_rooms.TryGetValue(roomId, out var crowd)) {
            _rooms[roomId] = crowd = new();
        }

        return crowd;
    }

    public void Forget(RoomId roomId) => _rooms.Remove(roomId);

    public IReadOnlyList<(RoomId Room, Crowd Crowd)> All => [.. _rooms.Select(pair => (pair.Key, pair.Value))];
}

public sealed class Crowd
{
    /// <summary>Players who walk around, with the time of their next walk.</summary>
    public Dictionary<AvatarId, DateTimeOffset> Walkers { get; } = [];

    /// <summary>Players who ride a horse on a roller. Each one counts twice: the player and the horse.</summary>
    public HashSet<AvatarId> Riders { get; } = [];

    public HashSet<AvatarId> Bots { get; } = [];

    /// <summary>The players who made avatars here. When one of them leaves the room, all stress avatars leave.</summary>
    public HashSet<PlayerId> Spawners { get; } = [];

    public IReadOnlyList<Tile> Walkable { get; set; } = [];

    public int Players => Walkers.Count + Riders.Count;

    public int Entities => Walkers.Count + Riders.Count * 2 + Bots.Count;

    public bool IsEmpty => Entities == 0;
}
