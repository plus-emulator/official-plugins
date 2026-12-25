using Plus.Plugin;

namespace LampGlow;

/// <summary>
/// A lamp that lights the room around it. The hotel switches its state as it does for a plain furni, and the client part draws the light
/// from that state.
/// </summary>
[FurniInteraction(Name)]
public sealed class Lamp : IFurniInteraction
{
    public const string Name = "lampglow_lamp";

    public void OnPlace(FurniPlacement placement, RoomActions actions) => actions.SetState(placement.Furni.Id, "1");
}
