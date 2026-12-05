using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace BuildTool;

public sealed class BuildToolPlugin : PluginBase
{
    [PermissionKey]
    public const string Use = "buildtool.use";

    public override void Configure(IPluginBuilder builder)
    {
        builder.Services.AddSingleton<Builders>();
        builder.Services.AddSingleton<RoomWork>();
        builder.Services.AddSingleton<FloorKinds>();
    }
}

[Settings]
public sealed class BuildToolSettings
{
    /// <summary>The most furni in a selection, and so in one action. From 1 to 1000.</summary>
    public int MaxFurni { get; set; } = 200;

    /// <summary>True lets every player use the tool. False lets only ranks with the key <c>buildtool.use</c> use it.</summary>
    public bool AllPlayers { get; set; } = true;
}
