using Plus.Plugin;

namespace BuildTool;

/// <param name="State">A number state. Empty keeps the state that the furni has.</param>
public readonly record struct Spot(Tile Tile, int Rotation, double Height, string State = "")
{
    public static Spot Of(FurniInfo furni) => new(furni.Tile, furni.Rotation, furni.Height);
}

/// <summary>A furni that an action moved, turned, raised or gave a state.</summary>
public sealed record Change(FurniId Id, Spot From, Spot To)
{
    public Change Reversed => new(Id, To, From);
}

/// <summary>A furni that an action placed or picked up, with what is needed to place it again.</summary>
public sealed record Piece(FurniId Id, int DefinitionId, Spot Spot, PlayerId Owner)
{
    public static Piece Of(FurniInfo furni) => new(furni.Id, furni.DefinitionId, Spot.Of(furni) with { State = furni.State }, furni.OwnerId);
}

/// <summary>One step of the history. Undo and redo both revert a step, and the revert is the step that goes to the other list.</summary>
public abstract record Step
{
    public abstract Step Remap(IReadOnlyDictionary<FurniId, FurniId> ids);
}

public sealed record Changes(IReadOnlyList<Change> Furni) : Step
{
    public override Step Remap(IReadOnlyDictionary<FurniId, FurniId> ids) =>
        new Changes([.. Furni.Select(change => ids.TryGetValue(change.Id, out var id) ? change with { Id = id } : change)]);
}

/// <param name="InRoom">True when the furni are in the room now, so a revert picks them up. False when they were picked up, so a revert places them.</param>
public sealed record Presence(IReadOnlyList<Piece> Furni, bool InRoom) : Step
{
    public override Step Remap(IReadOnlyDictionary<FurniId, FurniId> ids) =>
        new Presence([.. Furni.Select(piece => ids.TryGetValue(piece.Id, out var id) ? piece with { Id = id } : piece)], InRoom);
}

/// <summary>What one player builds in one room: the selection and the history. It ends when the player leaves the room.</summary>
public sealed class Session(RoomId room)
{
    public const int MostSteps = 20;

    public RoomId Room { get; } = room;
    public HashSet<FurniId> Selected { get; } = [];
    public List<Step> Undo { get; } = [];
    public List<Step> Redo { get; } = [];
    public DateTimeOffset ReadyAt { get; set; }

    public void Push(List<Step> list, Step step)
    {
        list.Add(step);

        if (list.Count > MostSteps) {
            list.RemoveAt(0);
        }
    }

    /// <summary>A placed furni gets a new id, so the steps that name its old id must name the new one.</summary>
    public void Remap(IReadOnlyDictionary<FurniId, FurniId> ids)
    {
        if (ids.Count == 0) {
            return;
        }

        foreach (var list in new[] { Undo, Redo }) {
            for (var index = 0; index < list.Count; index++) {
                list[index] = list[index].Remap(ids);
            }
        }
    }
}
