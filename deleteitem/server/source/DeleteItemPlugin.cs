using Plus.Plugin;

namespace DeleteItem;

public sealed class DeleteItemPlugin : PluginBase;

public static class Permissions
{
    /// <summary>The key of the chat command <c>:emptyitems</c>. A rank without it cannot delete furni in any way.</summary>
    [PermissionKey(Description = "Deletes furni from the own inventory")]
    public const string Delete = "command.emptyitems";
}

/// <summary>Deletes furni from the inventory of the player.</summary>
/// <param name="Furni">The ids of the furni, 1 to <see cref="Requests.MostFurni"/> different ones.</param>
[Message("deleteitem.delete")]
public sealed record DeleteRequest(IReadOnlyList<FurniId> Furni) : IRequest<DeleteAnswer>;

/// <param name="Error">
/// Empty, <c>not_allowed</c> for a rank without the permission key, <c>invalid</c> for a list that is empty, too long or has an id twice,
/// or <c>refused</c> when the hotel deleted nothing.
/// </param>
public sealed record DeleteAnswer(bool Ok, string Error, int Deleted);

/// <summary>Tells the client part whether the player may delete furni, so it shows the button only then.</summary>
[Message("deleteitem.access")]
public sealed record AccessMessage(bool Allowed);

public sealed class Access(IClientMessages client) : IEventHandler<ClientPartReady>
{
    public ValueTask HandleAsync(ClientPartReady e, EventContext context) =>
        client.SendAsync(e.Player, new AccessMessage(e.Player.Has(Permissions.Delete)));
}

public sealed class Requests(IPlayers players) : IRequestHandler<DeleteRequest, DeleteAnswer>
{
    /// <summary>The most furni that the hotel deletes in one call.</summary>
    public const int MostFurni = 500;

    public async ValueTask<DeleteAnswer> HandleAsync(DeleteRequest request, MessageContext context)
    {
        if (!context.Player.Has(Permissions.Delete)) {
            return new(false, "not_allowed", 0);
        }

        if (request.Furni.Count is 0 or > MostFurni || request.Furni.Distinct().Count() != request.Furni.Count) {
            return new(false, "invalid", 0);
        }

        // The hotel checks that every furni is in the player's own inventory and that the player does not trade.
        return await players.Actions.DeleteFurniAsync(context.Player.Id, request.Furni)
            ? new(true, "", request.Furni.Count)
            : new(false, "refused", 0);
    }
}
