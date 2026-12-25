using Plus.Plugin;

namespace LampGlow;

public sealed class LampGlowPlugin : PluginBase;

[Settings]
public sealed class LampGlowSettings
{
    /// <summary>How strong the light of a lamp is, in percent: 10 to 300.</summary>
    public int Brightness { get; set; } = 100;

    /// <summary>How many tiles away from the lamp the light ends: 2 to 12.</summary>
    public int Reach { get; set; } = 6;

    /// <summary>How much darker the rest of the room gets while a lamp is on, in percent: 0 to 80.</summary>
    public int RoomDim { get; set; } = 35;

    /// <summary>Furni and avatars throw a shadow.</summary>
    public bool Shadows { get; set; } = true;
}
