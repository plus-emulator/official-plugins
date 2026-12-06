using Plus.Plugin;

namespace BuildTool;

/// <param name="Limit">The most furni that a selection can have.</param>
/// <param name="Furni">The selected furni, so the client part can mark them in the room.</param>
[Message("buildtool.selection")]
public sealed record SelectionMessage(int Count, int Limit, bool CanUndo, bool CanRedo, IReadOnlyList<FurniId> Furni);

/// <summary>Adds a furni to the selection, or takes it out when it is in the selection.</summary>
[Message("buildtool.select")]
public sealed record SelectRequest(FurniId Furni) : IRequest<BuildResult>;

[Message("buildtool.grow")]
public sealed record GrowRequest(Grow How) : IRequest<BuildResult>;

/// <summary>Adds the floor furni that stand fully inside a rectangle of tiles, which the builder drags with Shift.</summary>
[Message("buildtool.select_area")]
public sealed record SelectAreaRequest(int X, int Y, int Width, int Length) : IRequest<BuildResult>;

[Message("buildtool.clear")]
public sealed record ClearRequest : IRequest<BuildResult>;

[Message("buildtool.move")]
public sealed record MoveRequest(Direction Direction) : IRequest<BuildResult>;

/// <summary>Places a copy next to the selection, from the inventory of the player.</summary>
[Message("buildtool.copy")]
public sealed record CopyRequest(Direction Direction) : IRequest<BuildResult>;

[Message("buildtool.height")]
public sealed record HeightRequest(double Height) : IRequest<BuildResult>;

/// <param name="By">Below 0 lowers the selection.</param>
[Message("buildtool.raise")]
public sealed record RaiseRequest(double By) : IRequest<BuildResult>;

[Message("buildtool.state")]
public sealed record StateRequest(int State) : IRequest<BuildResult>;

[Message("buildtool.rotate")]
public sealed record RotateRequest(int Rotation) : IRequest<BuildResult>;

[Message("buildtool.pick_up")]
public sealed record PickUpRequest : IRequest<BuildResult>;

[Message("buildtool.undo")]
public sealed record UndoRequest : IRequest<BuildResult>;

[Message("buildtool.redo")]
public sealed record RedoRequest : IRequest<BuildResult>;

/// <param name="Error">A short code such as <c>no_selection</c>, when nothing was done. The client part turns it into a text.</param>
/// <param name="Done">The furni that the action changed.</param>
/// <param name="Failed">The furni that the hotel refused, for example without rights or without the furni in the inventory.</param>
public sealed record BuildResult(bool Ok, string Error = "", int Done = 0, int Failed = 0)
{
    public static BuildResult Refused(string error) => new(false, error);
}

public enum Grow
{
    /// <summary>Every floor furni in the rectangle around the selection.</summary>
    Area,

    /// <summary>Every floor furni in the room of a kind that is in the selection.</summary>
    SameKind,
}

/// <summary>A direction on the floor of the room. North lowers Y, east raises X.</summary>
public enum Direction
{
    North,
    East,
    South,
    West,
}

/// <summary>A call that the hotel refuses as a whole, for example because the player left the room, answers <c>failed</c>.</summary>
public sealed class Requests(Builders builders, IPluginLog log, ISettings<BuildToolSettings> settings) :
    IRequestHandler<SelectRequest, BuildResult>, IRequestHandler<SelectAreaRequest, BuildResult>, IRequestHandler<GrowRequest, BuildResult>, IRequestHandler<ClearRequest, BuildResult>,
    IRequestHandler<MoveRequest, BuildResult>, IRequestHandler<CopyRequest, BuildResult>, IRequestHandler<HeightRequest, BuildResult>,
    IRequestHandler<RaiseRequest, BuildResult>, IRequestHandler<StateRequest, BuildResult>, IRequestHandler<RotateRequest, BuildResult>,
    IRequestHandler<PickUpRequest, BuildResult>, IRequestHandler<UndoRequest, BuildResult>, IRequestHandler<RedoRequest, BuildResult>
{
    public ValueTask<BuildResult> HandleAsync(SelectRequest request, MessageContext context) => TryAsync(context.Player, () => builders.SelectAsync(context.Player, request.Furni));

    public ValueTask<BuildResult> HandleAsync(SelectAreaRequest request, MessageContext context) =>
        TryAsync(context.Player, () => builders.SelectAreaAsync(context.Player, request.X, request.Y, request.Width, request.Length));

    public ValueTask<BuildResult> HandleAsync(GrowRequest request, MessageContext context) => TryAsync(context.Player, () => builders.GrowAsync(context.Player, request.How));

    public ValueTask<BuildResult> HandleAsync(ClearRequest request, MessageContext context) => TryAsync(context.Player, () => builders.ClearAsync(context.Player));

    public ValueTask<BuildResult> HandleAsync(MoveRequest request, MessageContext context) => TryAsync(context.Player, () => builders.MoveAsync(context.Player, request.Direction));

    public ValueTask<BuildResult> HandleAsync(CopyRequest request, MessageContext context) => TryAsync(context.Player, () => builders.CopyAsync(context.Player, request.Direction));

    public ValueTask<BuildResult> HandleAsync(HeightRequest request, MessageContext context) => TryAsync(context.Player, () => builders.SetHeightAsync(context.Player, request.Height));

    public ValueTask<BuildResult> HandleAsync(RaiseRequest request, MessageContext context) => TryAsync(context.Player, () => builders.RaiseAsync(context.Player, request.By));

    public ValueTask<BuildResult> HandleAsync(StateRequest request, MessageContext context) => TryAsync(context.Player, () => builders.SetStateAsync(context.Player, request.State));

    public ValueTask<BuildResult> HandleAsync(RotateRequest request, MessageContext context) => TryAsync(context.Player, () => builders.RotateAsync(context.Player, request.Rotation));

    public ValueTask<BuildResult> HandleAsync(PickUpRequest request, MessageContext context) => TryAsync(context.Player, () => builders.PickUpAsync(context.Player));

    public ValueTask<BuildResult> HandleAsync(UndoRequest request, MessageContext context) => TryAsync(context.Player, () => builders.UndoAsync(context.Player));

    public ValueTask<BuildResult> HandleAsync(RedoRequest request, MessageContext context) => TryAsync(context.Player, () => builders.RedoAsync(context.Player));

    private async ValueTask<BuildResult> TryAsync(IPlayer player, Func<ValueTask<BuildResult>> action)
    {
        if (!settings.Value.AllPlayers && !player.Has(BuildToolPlugin.Use)) {
            return BuildResult.Refused("no_permission");
        }

        try {
            return await action();
        }
        catch (PluginCallException e) {
            log.Debug($"A build action failed: {e.Message}");

            return BuildResult.Refused("failed");
        }
    }
}

public sealed class Lifetime(Builders builders) : IEventHandler<ClientPartReady>, IEventHandler<PlayerLeftRoom>, IEventHandler<PlayerLoggedOut>
{
    public ValueTask HandleAsync(ClientPartReady e, EventContext context) => builders.SendSelectionAsync(e.Player);

    public ValueTask HandleAsync(PlayerLeftRoom e, EventContext context)
    {
        builders.Forget(e.Player.Id);

        return builders.SendSelectionAsync(e.Player);
    }

    public ValueTask HandleAsync(PlayerLoggedOut e, EventContext context)
    {
        builders.Forget(e.Player.Id);

        return ValueTask.CompletedTask;
    }
}
