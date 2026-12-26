using Plus.Plugin;

namespace LampGlow;

/// <summary>Asks which furni in the room of the player are lamps, and how their light looks.</summary>
[Message("lampglow.lamps")]
public sealed record LampsRequest : IRequest<LampsAnswer>;

/// <param name="Lamps">The lamps in the room of the player. Empty when the player is not in a room.</param>
/// <param name="ReversedLamps">The lamps in that room that shine in state 0.</param>
/// <param name="Brightness">In percent.</param>
/// <param name="Reach">In tiles.</param>
/// <param name="RoomDim">In percent.</param>
public sealed record LampsAnswer(IReadOnlyList<FurniId> Lamps, IReadOnlyList<FurniId> ReversedLamps, int Brightness, int Reach, int RoomDim);

public sealed class LampRequests(IRooms rooms, ISettings<LampGlowSettings> settings) : IRequestHandler<LampsRequest, LampsAnswer>
{
    public async ValueTask<LampsAnswer> HandleAsync(LampsRequest request, MessageContext context)
    {
        var room = context.Player.RoomId is { } roomId ? await rooms.SnapshotAsync(roomId) : null;
        var light = settings.Value;

        return new(With(Lamp.Name), With(ReversedLamp.Name), Math.Clamp(light.Brightness, 10, 300), Math.Clamp(light.Reach, 2, 12), Math.Clamp(light.RoomDim, 0, 80));

        List<FurniId> With(string interaction) => room?.Furni.Where(furni => furni.InteractionName == interaction).Select(furni => furni.Id).ToList() ?? [];
    }
}
