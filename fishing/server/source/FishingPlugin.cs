using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace Fishing;

public sealed class FishingPlugin : PluginBase
{
    private Anglers? _anglers;

    public override void Configure(IPluginBuilder builder)
    {
        builder.Services.AddSingleton<FishCatalog>();
        builder.Services.AddSingleton<ExampleFish>();
        builder.Services.AddSingleton<Waters>();
        builder.Services.AddSingleton<Bucket>();
        builder.Services.AddSingleton<Anglers>();
    }

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        await context.Services.GetRequiredService<ExampleFish>().FillWhenEmptyAsync();
        await context.Services.GetRequiredService<FishCatalog>().LoadAsync();

        // A new list of water furni or a new reach changes where players can fish.
        var waters = context.Services.GetRequiredService<Waters>();
        context.Services.GetRequiredService<ISettings<FishingSettings>>().Changed += waters.ForgetAll;
        _anglers = context.Services.GetRequiredService<Anglers>();
    }

    public override async ValueTask StopAsync(CancellationToken cancellation)
    {
        if (_anglers != null) {
            await _anglers.PutAllAwayAsync();
        }
    }
}

[Settings]
public sealed class FishingSettings
{
    /// <summary>The item names of the furni that count as deep water, split by commas.</summary>
    public string WaterFurni { get; set; } = "bw_water_2";

    /// <summary>How many tiles away from the water a player can fish: 1 to 3.</summary>
    public int Reach { get; set; } = 1;

    /// <summary>The effect that the avatar shows while it holds the rod. 0 shows no effect.</summary>
    public int RodEffect { get; set; } = 158;

    public int ShortestWaitSeconds { get; set; } = 4;
    public int LongestWaitSeconds { get; set; } = 14;

    /// <summary>The time to strike after a bite.</summary>
    public int StrikeMilliseconds { get; set; } = 1600;

    /// <summary>Fills the example fish when the table has no fish at all.</summary>
    public bool ExampleFish { get; set; } = true;
}

/// <summary>Telling a player is never a reason to stop the work for other players.</summary>
public static class Tell
{
    /// <summary>A player in the list may have left. A call for that player throws, and the other players still get their turn.</summary>
    public static async ValueTask EachAsync(IEnumerable<IPlayer> players, IPluginLog log, Func<IPlayer, ValueTask> work)
    {
        foreach (var player in players.Where(player => player.IsOnline).ToList()) {
            try {
                await work(player);
            }
            catch (PluginCallException e) {
                log.Debug($"Skipped {player.Name}: {e.Message}");
            }
        }
    }
}
