using Plus.Plugin;

namespace LampGlow;

/// <summary>Asks which furni types in the room of the player are lamps, and how their light looks.</summary>
[Message("lampglow.lamps")]
public sealed record LampsRequest : IRequest<LampsAnswer>;

/// <param name="Room">The room of the player, or 0 when the player is not in a room.</param>
/// <param name="Lamps">The lamps in that room, by the id that the client uses for the furni type. Furni of the Builders Club have another furni id in the client than here.</param>
/// <param name="ReversedLamps">The lamps in that room that shine in state 0.</param>
/// <param name="Brightness">In percent.</param>
/// <param name="Reach">In tiles.</param>
/// <param name="RoomDim">In percent.</param>
public sealed record LampsAnswer(int Room, IReadOnlyList<int> Lamps, IReadOnlyList<int> ReversedLamps, int Brightness, int Reach, int RoomDim);

public sealed class LampRequests(IRooms rooms, IFurniDirectory furniture, ISettings<LampGlowSettings> settings) : IRequestHandler<LampsRequest, LampsAnswer>
{
    public async ValueTask<LampsAnswer> HandleAsync(LampsRequest request, MessageContext context)
    {
        var room = context.Player.RoomId is { } roomId ? await rooms.SnapshotAsync(roomId) : null;
        var light = settings.Value;

        return new(room?.Room.Id.Value ?? 0, await TypesAsync(room, Lamp.Name), await TypesAsync(room, ReversedLamp.Name),
            Math.Clamp(light.Brightness, 10, 300), Math.Clamp(light.Reach, 2, 12), Math.Clamp(light.RoomDim, 0, 80));
    }

    private async ValueTask<List<int>> TypesAsync(RoomSnapshot? room, string interaction)
    {
        var types = new List<int>();

        foreach (var definitionId in room?.Furni.Where(furni => furni.InteractionName == interaction).Select(furni => furni.DefinitionId).Distinct() ?? []) {
            if (await furniture.FindAsync(definitionId) is { Kind: FurniKind.Floor } definition) {
                types.Add(definition.ClientId);
            }
        }

        return types;
    }
}
