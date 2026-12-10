using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace Stress;

/// <summary>Fills a room with players and bots without an account, to see how the room and the hotel run with many avatars.</summary>
public sealed class StressPlugin : PluginBase
{
    public override void Configure(IPluginBuilder builder) => builder.Services.AddSingleton<Crowds>();
}

public static class Permissions
{
    /// <summary>The command names this key, which declares it.</summary>
    public const string Spawn = "stress.spawn";

    [PermissionKey(Description = "Uses :stress in any private room, not only in rooms of their own")]
    public const string AnyRoom = "stress.any_room";
}
