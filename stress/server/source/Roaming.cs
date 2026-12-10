using Plus.Plugin;

namespace Stress;

/// <summary>Walking players pick a new tile every few seconds, and stress avatars talk now and then. Walks and chats per run are capped.</summary>
[Schedule("00:00:00.500")]
public sealed class Roaming(IRooms rooms, Crowds crowds, TimeProvider clock) : IScheduledJob
{
    public const int MostWalksPerRun = 50;
    public const int MostChatsPerRun = 5;

    private static readonly string[] Lines =
    [
        "Hello everyone!", "Anyone want to trade?", "This room is so busy!", "Follow me!", "Who wants to play a game?",
        "Nice room!", "Where is the party?", "I love this hotel", "Can I have rights?", "brb", "lol", "hi :)",
        "Look at my outfit!", "Wait for me!", "Race you to the door!", "Is anyone here?", "So many people!", "Hotel full?"
    ];

    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        foreach (var (roomId, crowd) in crowds.All) {
            try {
                await RoamAsync(roomId, crowd);
            }
            catch (PluginCallException e) when (e.Error == CallError.NotFound) {
                crowds.Forget(roomId);
            }
        }
    }

    private async ValueTask RoamAsync(RoomId roomId, Crowd crowd)
    {
        var now = clock.GetUtcNow();
        var orders = new List<TemporaryAvatarOrder>();

        if (crowd.Walkable.Count > 0) {
            foreach (var (avatar, _) in crowd.Walkers.Where(walker => walker.Value <= now).OrderBy(walker => walker.Value).Take(MostWalksPerRun).ToList()) {
                orders.Add(new(avatar) { WalkTo = crowd.Walkable[Random.Shared.Next(crowd.Walkable.Count)] });
                crowd.Walkers[avatar] = now + TimeSpan.FromMilliseconds(Random.Shared.Next(3000, 8000));
            }
        }

        // Each avatar talks in 1 of 40 runs.
        var talkers = crowd.Walkers.Keys.Concat(crowd.Riders).Concat(crowd.Bots).Where(_ => Random.Shared.Next(40) == 0).Take(MostChatsPerRun);

        foreach (var talker in talkers) {
            var line = Lines[Random.Shared.Next(Lines.Length)];
            var at = orders.FindIndex(order => order.Avatar == talker);

            if (at >= 0) {
                orders[at] = orders[at] with { Say = line };
            }
            else {
                orders.Add(new(talker) { Say = line });
            }
        }

        if (orders.Count > 0) {
            await rooms.OrderTemporaryAvatarsAsync(roomId, orders);
        }
    }
}
