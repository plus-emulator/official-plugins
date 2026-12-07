using Plus.Plugin;

namespace Fishing;

/// <summary>The fish that the players have, and their sale. It runs on the plugin's queue only.</summary>
public sealed class Bucket(IStorage storage, FishCatalog catalog, IPlayers players, IClientMessages client, TimeProvider clock, IPluginLog log)
{
    private const int MostRows = FishCatalog.MostFish;

    public async ValueTask<CatchView> AddAsync(IPlayer player, Fish fish, int grams)
    {
        var row = await storage.Table<Catch>().GetAsync(player.Id, fish.Id)
                  ?? new Catch { PlayerId = player.Id, FishId = fish.Id, FirstCaughtAt = clock.GetUtcNow().UtcDateTime };
        var newSpecies = row.Caught == 0;
        var record = !newSpecies && grams > row.BestGrams;

        row.Count = row.Count < int.MaxValue ? row.Count + 1 : row.Count;
        row.Caught++;
        row.BestGrams = Math.Max(row.BestGrams, grams);
        await storage.Table<Catch>().UpsertAsync(row);
        await SendAsync(player);

        return new CatchView(fish.Id, grams, newSpecies, record);
    }

    public async ValueTask<BucketMessage> MessageAsync(PlayerId playerId) =>
        new((await RowsAsync(playerId)).Select(row => new BucketRow(row.FishId, row.Count, row.BestGrams, row.Caught)).ToList());

    public async ValueTask SendAsync(IPlayer player)
    {
        if (client.IsReady(player)) {
            await client.SendAsync(player, await MessageAsync(player.Id));
        }
    }

    /// <summary>Sells every fish of one kind, or of every kind for 0. A fish without a price stays in the bucket.</summary>
    public async ValueTask<SellAnswer> SellAsync(IPlayer player, int fishId)
    {
        var rows = (await RowsAsync(player.Id)).Where(row => fishId == 0 || row.FishId == fishId).ToList();
        var paid = new Dictionary<int, long>();
        var sold = 0;
        var failed = false;

        foreach (var row in rows) {
            if (catalog.Find(row.FishId) is not { Price: > 0 } fish || (row.Count == 0 && row.Selling == 0)) {
                continue;
            }

            try {
                // A sale that was stopped is paid with its own key first, so it is never paid twice.
                if (row.Selling > 0) {
                    Count(fish, await FinishAsync(player, fish, row));
                }

                var count = (int)Math.Min(row.Count, int.MaxValue / fish.Price);

                if (count == 0) {
                    continue;
                }

                row.Selling = count;
                await storage.Table<Catch>().UpsertAsync(row);
                Count(fish, await FinishAsync(player, fish, row));
            }
            catch (PluginCallException e) {
                failed = true;
                log.Warning($"{player.Name} could not sell {fish.Name}: {e.Message}");
            }
        }

        void Count(Fish fish, int count)
        {
            sold += count;
            paid[fish.Currency] = paid.GetValueOrDefault(fish.Currency) + (long)count * fish.Price;
        }

        if (sold > 0 || failed) {
            await SendAsync(player);
        }

        var prices = paid.Select(pair => new Price(pair.Key, (int)Math.Min(pair.Value, int.MaxValue))).OrderBy(price => price.Currency).ToList();

        return failed && sold == 0 ? new SellAnswer(false, "sale_failed", 0, []) : sold == 0 ? new SellAnswer(false, "nothing_to_sell", 0, []) : new SellAnswer(true, failed ? "sale_failed" : "", sold, prices);
    }

    /// <summary>
    /// Pays a sale. When the hotel refuses it, nothing was paid and the fish stay. When the answer is lost, the payment
    /// may be made, so the sale stays open and the next sale finishes it with the same key.
    /// </summary>
    private async ValueTask<int> FinishAsync(IPlayer player, Fish fish, Catch row)
    {
        var count = row.Selling;

        try {
            await players.Actions.GiveCurrencyAsync(player.Id, new Currency(fish.Currency), (int)Math.Min((long)count * fish.Price, int.MaxValue), OnceKey.Forever($"fishing:sale:{player.Id}:{fish.Id}:{row.Sold}"));
        }
        catch (PluginCallException e) when (e.Error is not (CallError.Unavailable or CallError.Failed)) {
            row.Selling = 0;
            await storage.Table<Catch>().UpsertAsync(row);
            throw;
        }

        row.Count -= Math.Min(row.Count, count);
        row.Sold += count;
        row.Selling = 0;
        await storage.Table<Catch>().UpsertAsync(row);

        return count;
    }

    private async ValueTask<IReadOnlyList<Catch>> RowsAsync(PlayerId playerId) => await storage.Table<Catch>().WhereAsync(row => row.PlayerId, playerId, MostRows);
}

public sealed class SellRequests(Bucket bucket) : IRequestHandler<SellRequest, SellAnswer>
{
    public ValueTask<SellAnswer> HandleAsync(SellRequest request, MessageContext context) => bucket.SellAsync(context.Player, request.FishId);
}
