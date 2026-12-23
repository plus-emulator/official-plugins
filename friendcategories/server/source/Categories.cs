using Plus.Plugin;

namespace FriendCategoryPlugin;

/// <summary>
/// Keeps the friend categories of each player and shows them in the friend list of the hotel.
/// The hotel sends them with Habbo's own friend list messages, so the client part only edits them.
/// A client without the client part never gets them.
/// </summary>
public sealed class Categories(IStorage storage, ISettings<CategorySettings> settings)
    : IEventHandler<ClientPartReady>,
        IRequestHandler<ListRequest, CategoriesAnswer>,
        IRequestHandler<AddRequest, CategoriesAnswer>,
        IRequestHandler<RenameRequest, CategoriesAnswer>,
        IRequestHandler<RemoveRequest, CategoriesAnswer>,
        IRequestHandler<MoveRequest, CategoriesAnswer>
{
    /// <summary>The most friends a player can put in categories. It is the largest read of the storage.</summary>
    public const int MostPlacedFriends = 1000;

    private int MostCategories => Math.Clamp(settings.Value.MostCategories, 1, FriendCategories.MostCategories);

    private int LongestName => Math.Clamp(settings.Value.LongestName, 1, FriendCategories.LongestName);

    public async ValueTask HandleAsync(ClientPartReady e, EventContext context)
    {
        if ((await CategoriesOf(e.Player.Id)).Count > 0) {
            await ShowAsync(e.Player);
        }
    }

    public async ValueTask<CategoriesAnswer> HandleAsync(ListRequest request, MessageContext context) =>
        await AnswerAsync(context.Player, request.Friend);

    public async ValueTask<CategoriesAnswer> HandleAsync(AddRequest request, MessageContext context)
    {
        var player = context.Player;
        var categories = await CategoriesOf(player.Id);
        var name = (request.Name ?? "").Trim();

        if (NameError(name, categories, 0) is { } error) {
            return await AnswerAsync(player, request.Friend, error);
        }

        if (categories.Count >= MostCategories) {
            return await AnswerAsync(player, request.Friend, "too_many");
        }

        if (request.Friend.Value != 0 && !await player.IsFriendAsync(request.Friend)) {
            return await AnswerAsync(player, request.Friend, "not_friend");
        }

        if (request.Friend.Value != 0 && !await CanPlaceAsync(player.Id, request.Friend)) {
            return await AnswerAsync(player, request.Friend, "too_many_friends");
        }

        var id = categories.Count == 0 ? 1 : categories.Max(category => category.CategoryId) + 1;

        await storage.TransactionAsync(async tables =>
        {
            await tables.Table<Category>().UpsertAsync(new Category { PlayerId = player.Id, CategoryId = id, Name = name });

            if (request.Friend.Value != 0) {
                await tables.Table<Placement>().UpsertAsync(new Placement { PlayerId = player.Id, FriendId = request.Friend, CategoryId = id });
            }
        });

        await ShowAsync(player);

        return await AnswerAsync(player, request.Friend);
    }

    public async ValueTask<CategoriesAnswer> HandleAsync(RenameRequest request, MessageContext context)
    {
        var player = context.Player;
        var categories = await CategoriesOf(player.Id);
        var name = (request.Name ?? "").Trim();

        if (categories.FirstOrDefault(category => category.CategoryId == request.CategoryId) is not { } category) {
            return await AnswerAsync(player, request.Friend, "not_found");
        }

        if (NameError(name, categories, category.CategoryId) is { } error) {
            return await AnswerAsync(player, request.Friend, error);
        }

        category.Name = name;
        await storage.Table<Category>().UpsertAsync(category);
        await ShowAsync(player);

        return await AnswerAsync(player, request.Friend);
    }

    public async ValueTask<CategoriesAnswer> HandleAsync(RemoveRequest request, MessageContext context)
    {
        var player = context.Player;

        if ((await CategoriesOf(player.Id)).All(category => category.CategoryId != request.CategoryId)) {
            return await AnswerAsync(player, request.Friend, "not_found");
        }

        var placements = await PlacementsOf(player.Id);

        await storage.TransactionAsync(async tables =>
        {
            await tables.Table<Category>().DeleteAsync(player.Id, request.CategoryId);

            foreach (var placement in placements.Where(placement => placement.CategoryId == request.CategoryId)) {
                await tables.Table<Placement>().DeleteAsync(player.Id, placement.FriendId);
            }
        });

        await ShowAsync(player);

        return await AnswerAsync(player, request.Friend);
    }

    public async ValueTask<CategoriesAnswer> HandleAsync(MoveRequest request, MessageContext context)
    {
        var player = context.Player;

        if (request.CategoryId != 0 && (await CategoriesOf(player.Id)).All(category => category.CategoryId != request.CategoryId)) {
            return await AnswerAsync(player, request.Friend, "not_found");
        }

        if (!await player.IsFriendAsync(request.Friend)) {
            return await AnswerAsync(player, request.Friend, "not_friend");
        }

        if (request.CategoryId != 0 && !await CanPlaceAsync(player.Id, request.Friend)) {
            return await AnswerAsync(player, request.Friend, "too_many_friends");
        }

        if (request.CategoryId == 0) {
            await storage.Table<Placement>().DeleteAsync(player.Id, request.Friend);
        }
        else {
            await storage.Table<Placement>().UpsertAsync(new Placement { PlayerId = player.Id, FriendId = request.Friend, CategoryId = request.CategoryId });
        }

        await ShowAsync(player);

        return await AnswerAsync(player, request.Friend);
    }

    private async Task<bool> CanPlaceAsync(PlayerId player, PlayerId friend)
    {
        var placements = await PlacementsOf(player);

        return placements.Count < MostPlacedFriends || placements.Any(placement => placement.FriendId == friend);
    }

    private string? NameError(string name, IReadOnlyList<Category> categories, int ownId)
    {
        if (name.Length == 0) {
            return "name_empty";
        }

        if (name.Length > LongestName) {
            return "name_too_long";
        }

        return categories.Any(category => category.CategoryId != ownId && string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase)) ? "name_taken" : null;
    }

    private async Task ShowAsync(IPlayer player)
    {
        var categories = await CategoriesOf(player.Id);
        var ids = categories.Select(category => category.CategoryId).ToHashSet();
        var friends = (await PlacementsOf(player.Id)).Where(placement => ids.Contains(placement.CategoryId)).ToDictionary(placement => placement.FriendId, placement => placement.CategoryId);

        await player.ShowFriendCategoriesAsync(new([.. categories.Select(category => new FriendCategory(category.CategoryId, category.Name))], friends));
    }

    private async Task<CategoriesAnswer> AnswerAsync(IPlayer player, PlayerId friend, string error = "")
    {
        var categories = await CategoriesOf(player.Id);
        var placement = friend.Value == 0 ? null : await storage.Table<Placement>().GetAsync(player.Id, friend);

        return new(error, [.. categories.Select(category => new CategoryView(category.CategoryId, category.Name))], placement?.CategoryId ?? 0, MostCategories, LongestName);
    }

    private async Task<IReadOnlyList<Category>> CategoriesOf(PlayerId player) =>
        [.. (await storage.Table<Category>().WhereAsync(category => category.PlayerId, player, FriendCategories.MostCategories)).OrderBy(category => category.CategoryId)];

    private async Task<IReadOnlyList<Placement>> PlacementsOf(PlayerId player) =>
        await storage.Table<Placement>().WhereAsync(placement => placement.PlayerId, player, MostPlacedFriends);
}

/// <summary>Passes a typing notice to the friend, so the chat window of the friend can show it.</summary>
public sealed class Typing(IPlayers players, IClientMessages client) : IMessageHandler<TypeMessage>
{
    public async ValueTask HandleAsync(TypeMessage message, MessageContext context)
    {
        if (players.Find(message.Friend) is not { } friend || !client.IsReady(friend) || !await context.Player.IsFriendAsync(message.Friend)) {
            return;
        }

        await client.SendAsync(friend, new TypingMessage(context.Player.Id, context.Player.Name, message.Typing));
    }
}
