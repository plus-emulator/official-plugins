using Plus.Plugin;

namespace DeleteItem;

public sealed class DeleteItemPlugin : PluginBase;

/// <summary>Deletes furni from the inventory of the player.</summary>
/// <param name="Furni">The ids of the furni, 1 to <see cref="Requests.MostFurni"/> different ones.</param>
[Message("deleteitem.delete")]
public sealed record DeleteRequest(IReadOnlyList<FurniId> Furni) : IRequest<DeleteAnswer>;

/// <param name="Error">Empty, <c>invalid</c> for a list that is empty, too long or has an id twice, or <c>refused</c> when the hotel deleted nothing.</param>
public sealed record DeleteAnswer(bool Ok, string Error, int Deleted);

public sealed class Requests(IPlayers players) : IRequestHandler<DeleteRequest, DeleteAnswer>
{
    /// <summary>The most furni that the hotel deletes in one call.</summary>
    public const int MostFurni = 500;

    public async ValueTask<DeleteAnswer> HandleAsync(DeleteRequest request, MessageContext context)
    {
        if (request.Furni.Count is 0 or > MostFurni || request.Furni.Distinct().Count() != request.Furni.Count) {
            return new(false, "invalid", 0);
        }

        // The hotel checks that every furni is in the player's own inventory and that the player does not trade.
        return await players.Actions.DeleteFurniAsync(context.Player.Id, request.Furni)
            ? new(true, "", request.Furni.Count)
            : new(false, "refused", 0);
    }
}
