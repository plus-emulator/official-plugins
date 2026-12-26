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

/// <summary>A lamp whose pictures are the other way around: state 0 is the lit one.</summary>
[FurniInteraction(Name)]
public sealed class ReversedLamp : IFurniInteraction
{
    public const string Name = "lampglow_lamp_reversed";

    public void OnPlace(FurniPlacement placement, RoomActions actions) => actions.SetState(placement.Furni.Id, "0");
}
