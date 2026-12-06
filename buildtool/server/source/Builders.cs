using System.Globalization;
using Plus.Plugin;

namespace BuildTool;

/// <summary>
/// The selection and the history of each builder, and the actions on them. It runs on the plugin's queue only, so one call at a time changes the memory.
/// </summary>
public sealed class Builders(RoomWork work, FloorKinds floors, IClientMessages messages, ISettings<BuildToolSettings> settings, TimeProvider clock)
{
    /// <summary>After an action, the builder waits this long for each furni that changed, so one builder cannot flood the room.</summary>
    public static readonly TimeSpan WaitPerFurni = TimeSpan.FromMilliseconds(10);

    private readonly Dictionary<PlayerId, Session> _sessions = [];

    public int Limit => Math.Clamp(settings.Value.MaxFurni, 1, 1000);

    public async ValueTask<BuildResult> SelectAsync(IPlayer player, FurniId furni)
    {
        if (SessionOf(player) is not { } session) {
            return BuildResult.Refused("no_room");
        }

        if (!session.Selected.Remove(furni)) {
            if (session.Selected.Count >= Limit) {
                return BuildResult.Refused("limit");
            }

            session.Selected.Add(furni);
        }

        await SendSelectionAsync(player);

        return new(true);
    }

    public async ValueTask<BuildResult> GrowAsync(IPlayer player, Grow how)
    {
        if (SessionOf(player) is not { } session) {
            return BuildResult.Refused("no_room");
        }

        var snapshot = await work.SnapshotAsync(session.Room);
        var selected = await SelectedFloorFurniAsync(session, snapshot);

        if (selected.Count == 0) {
            return BuildResult.Refused("no_selection");
        }

        var kinds = selected.Select(furni => furni.DefinitionId).ToHashSet();
        var (left, top, right, bottom) = Bounds(selected);
        var added = how == Grow.SameKind
            ? await AddAsync(session, snapshot, furni => kinds.Contains(furni.DefinitionId))
            : await AddInsideAsync(session, snapshot, left, top, right, bottom);

        await SendSelectionAsync(player);

        return new(true, Done: added);
    }

    public async ValueTask<BuildResult> SelectAreaAsync(IPlayer player, int x, int y, int width, int length)
    {
        if (width < 1 || length < 1) {
            return BuildResult.Refused("bad_value");
        }

        if (SessionOf(player) is not { } session) {
            return BuildResult.Refused("no_room");
        }

        var added = await AddInsideAsync(session, await work.SnapshotAsync(session.Room), x, y, x + width - 1, y + length - 1);
        await SendSelectionAsync(player);

        return new(true, Done: added);
    }

    private ValueTask<int> AddInsideAsync(Session session, RoomSnapshot snapshot, int left, int top, int right, int bottom) =>
        AddAsync(session, snapshot, furni => furni.Tile.X >= left && furni.Tile.Y >= top && furni.Tile.X + furni.Width - 1 <= right && furni.Tile.Y + furni.Length - 1 <= bottom);

    /// <summary>Adds the floor furni that match, up to the limit, and says how many it added.</summary>
    private async ValueTask<int> AddAsync(Session session, RoomSnapshot snapshot, Func<FurniInfo, bool> matches)
    {
        var added = 0;

        foreach (var furni in snapshot.Furni) {
            if (session.Selected.Count >= Limit) {
                break;
            }

            if (matches(furni) && !session.Selected.Contains(furni.Id) && await floors.IsFloorAsync(furni.DefinitionId)) {
                session.Selected.Add(furni.Id);
                added++;
            }
        }

        return added;
    }

    public async ValueTask<BuildResult> ClearAsync(IPlayer player)
    {
        SessionOf(player)?.Selected.Clear();
        await SendSelectionAsync(player);

        return new(true);
    }

    public ValueTask<BuildResult> MoveAsync(IPlayer player, Direction direction)
    {
        var (x, y) = Offset(direction, 1, 1);

        return ChangeAsync(player, (furni, spot) => spot with { Tile = new(spot.Tile.X + x, spot.Tile.Y + y) }, shift: _ => (x, y));
    }

    public ValueTask<BuildResult> SetHeightAsync(IPlayer player, double height) =>
        double.IsFinite(height) && height is >= 0 and <= RoomWork.HighestHeight
            ? ChangeAsync(player, (furni, spot) => spot with { Height = height })
            : ValueTask.FromResult(BuildResult.Refused("bad_value"));

    public ValueTask<BuildResult> RaiseAsync(IPlayer player, double by) =>
        double.IsFinite(by) && by != 0 && Math.Abs(by) <= RoomWork.HighestHeight
            ? ChangeAsync(player, (furni, spot) => spot with { Height = Math.Clamp(Math.Round(spot.Height + by, 2), 0, RoomWork.HighestHeight) })
            : ValueTask.FromResult(BuildResult.Refused("bad_value"));

    /// <summary>The state of each furni is kept in the step, so an undo gives each one its own state back. An empty state counts as 0.</summary>
    public ValueTask<BuildResult> SetStateAsync(IPlayer player, int state) =>
        state >= 0
            ? ChangeAsync(player, (furni, spot) => spot with { State = state.ToString(CultureInfo.InvariantCulture) }, furni => furni.State.Length == 0 ? "0" : furni.State)
            : ValueTask.FromResult(BuildResult.Refused("bad_value"));

    public ValueTask<BuildResult> RotateAsync(IPlayer player, int rotation) =>
        rotation is >= 0 and <= 7
            ? ChangeAsync(player, (furni, spot) => spot with { Rotation = rotation })
            : ValueTask.FromResult(BuildResult.Refused("bad_value"));

    /// <summary>Places a copy of the selection next to it, from the inventory of the player. The copy becomes the selection, so a second copy goes next to the first.</summary>
    public ValueTask<BuildResult> CopyAsync(IPlayer player, Direction direction) => ActAsync(player, ShiftOf(direction), async (session, selected) =>
    {
        var (x, y) = ShiftOf(direction)(selected);
        var pieces = selected.Select(Piece.Of).Select(piece => piece with { Spot = piece.Spot with { Tile = new(piece.Spot.Tile.X + x, piece.Spot.Tile.Y + y) } }).ToList();
        var (done, failed) = await work.PlaceAsync(session.Room, player.Id, pieces);

        return (new Presence([.. done.Select(pair => pair.Placed)], InRoom: true), done.Count, failed);
    });

    public ValueTask<BuildResult> PickUpAsync(IPlayer player) => ActAsync(player, null, async (session, selected) =>
    {
        var (done, failed) = await work.PickUpAsync(session.Room, player.Id, [.. selected.Select(Piece.Of)]);

        return (new Presence(done, InRoom: false), done.Count, failed);
    });

    public ValueTask<BuildResult> UndoAsync(IPlayer player) => RevertAsync(player, redo: false);

    public ValueTask<BuildResult> RedoAsync(IPlayer player) => RevertAsync(player, redo: true);

    public async ValueTask SendSelectionAsync(IPlayer player)
    {
        var session = SessionOf(player);

        await messages.SendAsync(player, new SelectionMessage(session?.Selected.Count ?? 0, Limit, session?.Undo.Count > 0, session?.Redo.Count > 0, [.. session?.Selected ?? []]));
    }

    public void Forget(PlayerId player) => _sessions.Remove(player);

    /// <summary>The session of the room that the player is in now. A new room starts a new session.</summary>
    private Session? SessionOf(IPlayer player)
    {
        if (player.RoomId is not { } room) {
            _sessions.Remove(player.Id);

            return null;
        }

        if (!_sessions.TryGetValue(player.Id, out var session) || session.Room != room) {
            _sessions[player.Id] = session = new Session(room);
        }

        return session;
    }

    /// <summary>Moves, turns, raises or sets the state of each selected furni. <paramref name="from"/> gives the state to keep for an undo.</summary>
    private ValueTask<BuildResult> ChangeAsync(IPlayer player, Func<FurniInfo, Spot, Spot> to, Func<FurniInfo, string>? from = null,
        Func<List<FurniInfo>, (int X, int Y)>? shift = null) => ActAsync(player, shift, async (session, selected) =>
    {
        var changes = selected.Select(furni =>
        {
            var spot = Spot.Of(furni) with { State = from?.Invoke(furni) ?? "" };

            return new Change(furni.Id, spot, to(furni, spot));
        }).ToList();
        var (done, failed) = await work.ApplyAsync(session.Room, player.Id, changes);

        return (new Changes(done), done.Count, failed);
    });

    /// <summary>The frame of every action that changes the room: the checks, the wait, the selected furni as they are now, and the history.</summary>
    /// <param name="shift">How far the furni go, so a step that would put one on a tile without floor does nothing at all.</param>
    private async ValueTask<BuildResult> ActAsync(IPlayer player, Func<List<FurniInfo>, (int X, int Y)>? shift,
        Func<Session, List<FurniInfo>, ValueTask<(Step Step, int Done, int Failed)>> action)
    {
        if (SessionOf(player) is not { } session) {
            return BuildResult.Refused("no_room");
        }

        if (clock.GetUtcNow() < session.ReadyAt) {
            return BuildResult.Refused("busy");
        }

        var snapshot = await work.SnapshotAsync(session.Room);
        var selected = await SelectedFloorFurniAsync(session, snapshot);

        if (selected.Count == 0) {
            await SendSelectionAsync(player);

            return BuildResult.Refused("no_selection");
        }

        if (shift?.Invoke(selected) is var (x, y) && !LandsOnFloor(snapshot, selected, x, y)) {
            return BuildResult.Refused("bad_tile");
        }

        var (step, done, failed) = await action(session, selected);

        return await RecordAsync(player, session, step, done, failed, session.Undo, clearRedo: true);
    }

    private async ValueTask<BuildResult> RevertAsync(IPlayer player, bool redo)
    {
        if (SessionOf(player) is not { } session) {
            return BuildResult.Refused("no_room");
        }

        var (from, to) = redo ? (session.Redo, session.Undo) : (session.Undo, session.Redo);

        if (from.Count == 0) {
            return BuildResult.Refused(redo ? "nothing_to_redo" : "nothing_to_undo");
        }

        if (clock.GetUtcNow() < session.ReadyAt) {
            return BuildResult.Refused("busy");
        }

        var step = from[^1];
        from.RemoveAt(from.Count - 1);

        var (reverted, done, failed) = step switch
        {
            Changes changes => await RevertAsync(session, player, changes),
            Presence presence => await RevertAsync(session, player, presence),
            _ => throw new InvalidOperationException($"Unknown step {step}."),
        };

        return await RecordAsync(player, session, reverted, done, failed, to, clearRedo: false);
    }

    private async ValueTask<(Step, int, int)> RevertAsync(Session session, IPlayer player, Changes step)
    {
        var (done, failed) = await work.ApplyAsync(session.Room, player.Id, [.. step.Furni.Select(change => change.Reversed)]);

        return (new Changes(done), done.Count, failed);
    }

    /// <summary>
    /// Picks the furni up again, or places them again. Only furni of the player go back into the room: they come from the inventory of the player,
    /// and the furni of another player went back to that player.
    /// </summary>
    private async ValueTask<(Step, int, int)> RevertAsync(Session session, IPlayer player, Presence step)
    {
        if (step.InRoom) {
            var (picked, notPicked) = await work.PickUpAsync(session.Room, player.Id, step.Furni);

            return (new Presence(picked, InRoom: false), picked.Count, notPicked);
        }

        var own = step.Furni.Where(piece => piece.Owner == player.Id).ToList();
        var (placed, notPlaced) = await work.PlaceAsync(session.Room, player.Id, own);
        session.Remap(placed.ToDictionary(pair => pair.Asked.Id, pair => pair.Placed.Id));

        return (new Presence([.. placed.Select(pair => pair.Placed)], InRoom: true), placed.Count, notPlaced + step.Furni.Count - own.Count);
    }

    /// <summary>Keeps a step that changed something, makes the builder wait, and makes the selection follow furni that came or went.</summary>
    private async ValueTask<BuildResult> RecordAsync(IPlayer player, Session session, Step step, int done, int failed, List<Step> history, bool clearRedo)
    {
        if (done > 0) {
            session.Push(history, step);

            if (clearRedo) {
                session.Redo.Clear();
            }
        }

        if (step is Presence { InRoom: true } placed && done > 0) {
            session.Selected.Clear();
            session.Selected.UnionWith(placed.Furni.Select(piece => piece.Id).Take(Limit));
        }
        else if (step is Presence { InRoom: false } picked) {
            session.Selected.ExceptWith(picked.Furni.Select(piece => piece.Id));
        }

        session.ReadyAt = clock.GetUtcNow() + WaitPerFurni * (done + failed);
        await SendSelectionAsync(player);

        return new(true, Done: done, Failed: failed);
    }

    /// <summary>The selected furni that are still floor furni in the room. The others leave the selection.</summary>
    private async ValueTask<List<FurniInfo>> SelectedFloorFurniAsync(Session session, RoomSnapshot snapshot)
    {
        var selected = new List<FurniInfo>();

        foreach (var furni in snapshot.Furni.Where(furni => session.Selected.Contains(furni.Id))) {
            if (await floors.IsFloorAsync(furni.DefinitionId)) {
                selected.Add(furni);
            }
        }

        session.Selected.IntersectWith(selected.Select(furni => furni.Id));

        return selected;
    }

    private static bool LandsOnFloor(RoomSnapshot snapshot, List<FurniInfo> furni, int x, int y)
    {
        var floor = snapshot.Tiles.Select(tile => tile.Tile).ToHashSet();

        return furni.All(item => Enumerable.Range(item.Tile.X + x, item.Width)
            .All(tileX => Enumerable.Range(item.Tile.Y + y, item.Length).All(tileY => floor.Contains(new(tileX, tileY)))));
    }

    /// <summary>A copy goes right next to the selection, so it moves by the size of the selection.</summary>
    private static Func<List<FurniInfo>, (int X, int Y)> ShiftOf(Direction direction) => selected =>
    {
        var (left, top, right, bottom) = Bounds(selected);

        return Offset(direction, right - left + 1, bottom - top + 1);
    };

    private static (int Left, int Top, int Right, int Bottom) Bounds(IReadOnlyCollection<FurniInfo> furni) =>
        (furni.Min(item => item.Tile.X), furni.Min(item => item.Tile.Y), furni.Max(item => item.Tile.X + item.Width - 1), furni.Max(item => item.Tile.Y + item.Length - 1));

    private static (int X, int Y) Offset(Direction direction, int width, int length) => direction switch
    {
        Direction.North => (0, -length),
        Direction.East => (width, 0),
        Direction.South => (0, length),
        Direction.West => (-width, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(direction)),
    };
}

/// <summary>Knows which furniture definitions are floor furni. The rooms API cannot move a wall furni, so the tool works on floor furni only.</summary>
public sealed class FloorKinds(IFurniDirectory directory)
{
    private readonly Dictionary<int, bool> _floor = [];

    public async ValueTask<bool> IsFloorAsync(int definitionId)
    {
        if (!_floor.TryGetValue(definitionId, out var floor)) {
            _floor[definitionId] = floor = (await directory.FindAsync(definitionId))?.Kind == FurniKind.Floor;
        }

        return floor;
    }
}
