using System.Globalization;
using Plus.Plugin;

namespace Stress;

[Command("stress", Description = "Creates temporary bots or players for room stress testing. Heavy players ride horses on one roller.", Permission = Permissions.Spawn)]
public sealed class StressCommand(IRooms rooms, Crowds crowds, TimeProvider clock) : ICommand
{
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    private const int Batch = 100;
    private const string Usage = "Usage: :stress bots <1-2000>, :stress bots clear, :stress players <1-2000> [heavy] or :stress players clear.";

    private enum Kind
    {
        Bots,
        Players,
    }

    private sealed record Request(Kind Kind, int Amount, bool Heavy)
    {
        public bool Clear => Amount == 0;
        public int Entities => Amount * (Heavy ? 2 : 1);
    }

    public async ValueTask ExecuteAsync(CommandContext context)
    {
        if (Parse(context.Arguments) is not { } request) {
            context.Reply(Usage);

            return;
        }

        if (context.Player.RoomId is not { } roomId) {
            context.Reply("Go into a room first.");

            return;
        }

        try {
            if (request.Clear) {
                await ClearAsync(context, roomId, request.Kind);
            }
            else if (await RefuseAsync(context.Player, roomId, request) is { } refusal) {
                context.Reply(refusal);
            }
            else {
                await SpawnAsync(context, roomId, request);
            }
        }
        catch (PluginCallException e) when (e.Error == CallError.NotFound) {
            crowds.Forget(roomId);
            context.Reply("The room is not loaded any more.");
        }
    }

    private static Request? Parse(IReadOnlyList<string> words)
    {
        if (words.Count is < 2 or > 3) {
            return null;
        }

        var kind = words[0].ToLowerInvariant() switch
        {
            "bots" => Kind.Bots,
            "players" => Kind.Players,
            _ => (Kind?)null,
        };
        var heavy = words.Count == 3;

        if (kind == null || heavy && (kind == Kind.Bots || !words[2].Equals("heavy", StringComparison.OrdinalIgnoreCase))) {
            return null;
        }

        if (words[1].Equals("clear", StringComparison.OrdinalIgnoreCase)) {
            return heavy ? null : new(kind.Value, 0, false);
        }

        return int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var amount) && amount is > 0 and <= Crowds.MostPerRoom
            ? new(kind.Value, amount, heavy)
            : null;
    }

    private async ValueTask<string?> RefuseAsync(IPlayer player, RoomId roomId, Request request)
    {
        if (await rooms.FindAsync(roomId) is not { } room || room.OwnerId.Value <= 0) {
            return "Stress spawning is not allowed in public rooms.";
        }

        if (room.OwnerId != player.Id && !player.Has(Permissions.AnyRoom)) {
            return "Stress spawning is only allowed in your own rooms.";
        }

        var now = clock.GetUtcNow();

        if (crowds.LastSpawn.TryGetValue(player.Id, out var last) && now - last < Cooldown) {
            return $"Wait {Cooldown.TotalSeconds:0} seconds between stress requests.";
        }

        var held = crowds.Find(roomId)?.Entities ?? 0;

        if (held + request.Entities > Crowds.MostPerRoom) {
            return $"This room has {held} stress avatars and horses. The limit is {Crowds.MostPerRoom}. Use :stress players clear or :stress bots clear first.";
        }

        crowds.LastSpawn[player.Id] = now;

        return null;
    }

    private async ValueTask SpawnAsync(CommandContext context, RoomId roomId, Request request)
    {
        if (await rooms.SnapshotAsync(roomId) is not { } snapshot) {
            throw new PluginCallException(CallError.NotFound, "The room is not loaded.");
        }

        Tile? tile = null;
        var rotation = 0;

        if (request.Heavy) {
            if (Roller(snapshot, context.Player.Id) is not { } roller) {
                context.Reply("Heavy mode needs a roller in the room. Stand on one or place one first.");

                return;
            }

            (tile, rotation) = (roller.Tile, roller.Rotation);
        }

        var crowd = crowds.For(roomId);
        crowd.Walkable = [.. snapshot.Tiles.Where(candidate => candidate.Walkable).Select(candidate => candidate.Tile)];
        crowd.Spawners.Add(context.Player.Id);
        var made = 0;
        string? stopped = null;

        while (made < request.Amount) {
            var count = Math.Min(Batch, request.Amount - made);

            try {
                var ids = await rooms.AddTemporaryAvatarsAsync(roomId, [.. Enumerable.Range(0, count).Select(_ => Avatar(request))], tile, rotation);
                Remember(crowd, request, ids);
                made += ids.Count;
            }
            catch (PluginCallException e) when (e.Error == CallError.Invalid) {
                stopped = e.Message;

                break;
            }
        }

        context.Reply(Report(request, made, stopped, crowd, tile));
    }

    private void Remember(Crowd crowd, Request request, IReadOnlyList<AvatarId> ids)
    {
        var now = clock.GetUtcNow();

        foreach (var id in ids) {
            if (request.Kind == Kind.Bots) {
                crowd.Bots.Add(id);
            }
            else if (request.Heavy) {
                crowd.Riders.Add(id);
            }
            else {
                crowd.Walkers[id] = now;
            }
        }
    }

    private static string Report(Request request, int made, string? stopped, Crowd crowd, Tile? roller)
    {
        var noun = request.Kind == Kind.Bots ? "temporary stress bots" : "stress players";

        if (stopped != null) {
            return $"Created {made} of {request.Amount} {noun}. {stopped}";
        }

        if (request.Kind == Kind.Bots) {
            return $"Created {made} temporary stress bots ({crowd.Bots.Count}/{Crowds.MostPerRoom}). Use :stress bots clear to remove them.";
        }

        return roller is { } at
            ? $"Created {made} stress players riding horses on the roller at {at.X},{at.Y} ({crowd.Players} players). Use :stress players clear to remove them."
            : $"Created {made} roaming stress players ({crowd.Players} players). Use :stress players clear to remove them.";
    }

    private TemporaryAvatar Avatar(Request request)
    {
        var n = crowds.NextNumber();
        var gender = Random.Shared.Next(2) == 0 ? "M" : "F";

        return request.Kind == Kind.Bots
            ? new($"Stress {n}", "", gender) { Kind = TemporaryAvatarKind.Bot }
            : new($"Player{n}", "", gender) { OnHorse = request.Heavy };
    }

    private async ValueTask ClearAsync(CommandContext context, RoomId roomId, Kind kind)
    {
        var crowd = crowds.Find(roomId);
        List<AvatarId> ids = crowd == null ? [] : kind == Kind.Bots ? [.. crowd.Bots] : [.. crowd.Walkers.Keys, .. crowd.Riders];
        var removed = ids.Count == 0 ? 0 : await rooms.RemoveTemporaryAvatarsAsync(roomId, ids);

        if (crowd != null) {
            if (kind == Kind.Bots) {
                crowd.Bots.Clear();
            }
            else {
                crowd.Walkers.Clear();
                crowd.Riders.Clear();
            }

            if (crowd.IsEmpty) {
                crowds.Forget(roomId);
            }
        }

        context.Reply(kind == Kind.Bots ? $"Cleared {removed} temporary stress bots." : $"Cleared {removed} stress players.");
    }

    /// <summary>The roller under the caller, else the first roller of the room.</summary>
    private static FurniInfo? Roller(RoomSnapshot snapshot, PlayerId caller)
    {
        var rollers = snapshot.Furni.Where(furni => furni.InteractionName == "roller").OrderBy(furni => furni.Id.Value).ToList();
        var at = snapshot.Avatars.FirstOrDefault(avatar => avatar.PlayerId == caller)?.Tile;

        return rollers.FirstOrDefault(furni => furni.Tile == at) ?? rollers.FirstOrDefault();
    }
}
