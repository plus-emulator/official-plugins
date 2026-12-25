using Plus.Plugin;

namespace LampGlow;

/// <summary>Asks which furni in the room of the player are lamps, and how their light looks.</summary>
[Message("lampglow.lamps")]
public sealed record LampsRequest : IRequest<LampsAnswer>;

/// <param name="Furni">The lamps in the room of the player. Empty when the player is not in a room.</param>
/// <param name="Brightness">In percent.</param>
/// <param name="Reach">In tiles.</param>
/// <param name="RoomDim">In percent.</param>
public sealed record LampsAnswer(IReadOnlyList<FurniId> Furni, int Brightness, int Reach, int RoomDim, bool Shadows);

public sealed class LampRequests : IRequestHandler<LampsRequest, LampsAnswer>
{
    public ValueTask<LampsAnswer> HandleAsync(LampsRequest request, MessageContext context) => throw new NotImplementedException();
}
