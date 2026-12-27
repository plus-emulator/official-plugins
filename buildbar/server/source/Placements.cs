using System.Globalization;
using Plus.Plugin;

namespace BuildBar;

/// <summary>
/// Gives a furni that the player placed from the bar the height and the state of the bar. The rooms API applies the rights of the player.
/// It runs on the plugin's queue only, so one call at a time changes the memory.
/// </summary>
public sealed class Placements(IRooms rooms, IFurniDirectory furniture, IPluginLog log)
    : IMessageHandler<UseMessage>, IEventHandler<FurniPlaced>, IEventHandler<PlayerLeftRoom>, IEventHandler<PlayerLoggedOut>
{
    private const double HighestHeight = 40;
    private const int HighestState = 999;

    private readonly Dictionary<PlayerId, UseMessage> _uses = [];

    public ValueTask HandleAsync(UseMessage message, MessageContext context)
    {
        if (message.TypeId <= 0 || !double.IsFinite(message.Height)) {
            _uses.Remove(context.Player.Id);
        }
        else {
            _uses[context.Player.Id] = message with { Height = Math.Clamp(message.Height, 0, HighestHeight), State = Math.Clamp(message.State, 0, HighestState) };
        }

        return ValueTask.CompletedTask;
    }

    public async ValueTask HandleAsync(FurniPlaced e, EventContext context)
    {
        if (!_uses.TryGetValue(e.Player.Id, out var use) || use is { HasHeight: false, State: 0 }
            || await furniture.FindAsync(e.Furni.DefinitionId) is not { Kind: FurniKind.Floor } definition || definition.ClientId != use.TypeId) {
            return;
        }

        var height = use.HasHeight ? use.Height : e.Furni.Height;

        try {
            // A furni without number states refuses the state and the height with it, so the height then goes alone.
            if (use.State > 0 && await MoveAsync(e, height, use.State.ToString(CultureInfo.InvariantCulture)) || !use.HasHeight) {
                return;
            }

            await MoveAsync(e, height, "");
        }
        catch (PluginCallException exception) {
            log.Debug($"A placed furni kept its height and state: {exception.Message}");
        }
    }

    public ValueTask HandleAsync(PlayerLeftRoom e, EventContext context) => Forget(e.Player.Id);

    public ValueTask HandleAsync(PlayerLoggedOut e, EventContext context) => Forget(e.Player.Id);

    private async ValueTask<bool> MoveAsync(FurniPlaced e, double height, string state) =>
        (await rooms.MoveAsync(e.RoomId, e.Player.Id, [new FurniToMove(e.Furni.Id, e.Furni.Tile, e.Furni.Rotation) { Height = height, State = state }])).Done == 1;

    private ValueTask Forget(PlayerId player)
    {
        _uses.Remove(player);

        return ValueTask.CompletedTask;
    }
}
