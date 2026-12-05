using System.Globalization;
using Plus.Plugin;

namespace BuildTool;

/// <summary>
/// Changes furni through the rooms API. The API applies the rules of the player to each furni: rights, the inventory and what fits.
/// So a furni that the player may not touch fails here, and the plugin never checks rights itself.
/// </summary>
public sealed class RoomWork(IRooms rooms)
{
    /// <summary>The most furni of one call of the rooms API.</summary>
    public const int Batch = 100;

    public const double HighestHeight = 40;
    private const int HighestTile = 1023;

    /// <summary>Moves each furni to its <see cref="Change.To"/>. Returns the changes that worked.</summary>
    public async ValueTask<(List<Change> Done, int Failed)> ApplyAsync(RoomId room, PlayerId player, IReadOnlyList<Change> changes)
    {
        var valid = changes.Where(change => IsValid(change.To)).ToList();
        var done = await RunAsync(InMoveOrder(valid), chunk => rooms.MoveAsync(room, player,
            [.. chunk.Select(change => new FurniToMove(change.Id, change.To.Tile, change.To.Rotation) { Height = change.To.Height, State = change.To.State })]));

        return (done, changes.Count - done.Count);
    }

    /// <summary>Places each piece from the inventory of the player. Each piece that worked comes back with the new furni.</summary>
    public async ValueTask<(List<(Piece Asked, Piece Placed)> Done, int Failed)> PlaceAsync(RoomId room, PlayerId player, IReadOnlyList<Piece> pieces)
    {
        var before = await FurniIdsAsync(room);
        var valid = pieces.Where(piece => IsValid(piece.Spot)).OrderBy(piece => piece.Spot.Height).ToList();
        var placed = await RunAsync(valid, chunk => rooms.PlaceAsync(room, player,
            [.. chunk.Select(piece => new FurniToPlace(piece.DefinitionId, piece.Spot.Tile, piece.Spot.Rotation, NumberState(piece.Spot.State), piece.Spot.Height))]));

        // The rooms API does not name the new furni, so they are found as the furni of the player that the room did not have before.
        var snapshot = await rooms.SnapshotAsync(room);
        var fresh = snapshot?.Furni.Where(furni => !before.Contains(furni.Id) && furni.OwnerId == player).ToList() ?? [];
        var done = new List<(Piece, Piece)>();

        foreach (var piece in placed) {
            var match = fresh.FirstOrDefault(furni => furni.DefinitionId == piece.DefinitionId && furni.Tile == piece.Spot.Tile && furni.Rotation == piece.Spot.Rotation);

            if (match != null) {
                fresh.Remove(match);
                done.Add((piece, Piece.Of(match)));
            }
        }

        return (done, pieces.Count - done.Count);
    }

    /// <summary>Picks each piece up. A furni goes to the inventory of its owner.</summary>
    public async ValueTask<(List<Piece> Done, int Failed)> PickUpAsync(RoomId room, PlayerId player, IReadOnlyList<Piece> pieces)
    {
        var done = await RunAsync([.. pieces.OrderByDescending(piece => piece.Spot.Height)], chunk => rooms.PickUpAsync(room, player, [.. chunk.Select(piece => piece.Id)]));

        return (done, pieces.Count - done.Count);
    }

    public async ValueTask<RoomSnapshot> SnapshotAsync(RoomId room) =>
        await rooms.SnapshotAsync(room) ?? throw new PluginCallException(CallError.NotFound, "The room is not loaded.");

    /// <summary>
    /// A furni is moved before the furni that it moves onto: the one furthest in the direction of the move goes first.
    /// Lower furni go first, so a stack is built again from the bottom.
    /// </summary>
    private static List<Change> InMoveOrder(IEnumerable<Change> changes) => changes
        .OrderByDescending(change => (change.To.Tile.X - change.From.Tile.X) * change.From.Tile.X + (change.To.Tile.Y - change.From.Tile.Y) * change.From.Tile.Y)
        .ThenBy(change => change.To.Height)
        .ToList();

    /// <summary>A value that the rooms API refuses would refuse the whole batch, so it fails here alone.</summary>
    private static bool IsValid(Spot spot) => spot.Tile.X is >= 0 and <= HighestTile && spot.Tile.Y is >= 0 and <= HighestTile && spot.Rotation is >= 0 and <= 7
                                              && double.IsFinite(spot.Height) && spot.Height is >= 0 and <= HighestHeight;

    private static string NumberState(string state) => int.TryParse(state, NumberStyles.None, CultureInfo.InvariantCulture, out _) ? state : "";

    private async ValueTask<HashSet<FurniId>> FurniIdsAsync(RoomId room) => [.. (await SnapshotAsync(room)).Furni.Select(furni => furni.Id)];

    /// <summary>Runs the list in batches and returns the items that worked. A failure names its place in the batch, as <c>index: reason</c>.</summary>
    private static async ValueTask<List<T>> RunAsync<T>(List<T> items, Func<List<T>, ValueTask<BatchResult>> call)
    {
        var done = new List<T>();

        foreach (var chunk in items.Chunk(Batch)) {
            var result = await call([.. chunk]);
            var failed = result.Failures.Select(FailedIndex).ToHashSet();
            done.AddRange(chunk.Where((_, index) => !failed.Contains(index)));
        }

        return done;
    }

    private static int FailedIndex(string failure) =>
        int.TryParse(failure.AsSpan(0, Math.Max(0, failure.IndexOf(':'))), NumberStyles.None, CultureInfo.InvariantCulture, out var index) ? index : -1;
}
