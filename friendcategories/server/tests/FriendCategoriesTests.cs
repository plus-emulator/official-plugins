using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace FriendCategoryPlugin.Tests;

public sealed class FriendCategoriesTests
{
    [Fact]
    public async Task AnAddedCategoryShowsInTheFriendListWithTheFriendInIt()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);

        var answer = await hotel.RequestFromClientAsync(frank, new AddRequest("School", ann.Id));

        Assert.Equal("", answer.Error);
        Assert.Equal([new CategoryView(1, "School")], answer.Categories);
        Assert.Equal(1, answer.FriendCategoryId);
        Assert.Equal([new FriendCategory(1, "School")], frank.ShownFriendCategories.Categories);
        Assert.Equal(new Dictionary<PlayerId, int> { [ann.Id] = 1 }, frank.ShownFriendCategories.Friends);
        Assert.Empty(ann.ShownFriendCategories.Categories);
    }

    [Fact]
    public async Task ACategoryWithoutAFriendStartsEmpty()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, _) = await FriendsAsync(hotel);

        var answer = await hotel.RequestFromClientAsync(frank, new AddRequest("  Work  ", default));

        Assert.Equal([new CategoryView(1, "Work")], answer.Categories);
        Assert.Empty(frank.ShownFriendCategories.Friends);
    }

    [Fact]
    public async Task RenameChangesTheNameAndKeepsTheFriends()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", ann.Id));

        var answer = await hotel.RequestFromClientAsync(frank, new RenameRequest(1, "College", default));

        Assert.Equal([new CategoryView(1, "College")], answer.Categories);
        Assert.Equal([new FriendCategory(1, "College")], frank.ShownFriendCategories.Categories);
        Assert.Equal(1, frank.ShownFriendCategories.Friends[ann.Id]);
    }

    [Fact]
    public async Task RemovingACategoryPutsItsFriendsBackInNoCategory()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", ann.Id));
        await hotel.RequestFromClientAsync(frank, new AddRequest("Work", default));

        var answer = await hotel.RequestFromClientAsync(frank, new RemoveRequest(1, default));

        Assert.Equal([new CategoryView(2, "Work")], answer.Categories);
        Assert.Equal([new FriendCategory(2, "Work")], frank.ShownFriendCategories.Categories);
        Assert.Empty(frank.ShownFriendCategories.Friends);
        Assert.Equal(0, (await hotel.RequestFromClientAsync(frank, new ListRequest(ann.Id))).FriendCategoryId);
    }

    [Fact]
    public async Task EveryAnswerTellsTheCategoryOfTheNamedFriend()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", default));
        await hotel.RequestFromClientAsync(frank, new AddRequest("Work", ann.Id));

        Assert.Equal(2, (await hotel.RequestFromClientAsync(frank, new RenameRequest(1, "College", ann.Id))).FriendCategoryId);
        Assert.Equal(2, (await hotel.RequestFromClientAsync(frank, new RemoveRequest(1, ann.Id))).FriendCategoryId);
        Assert.Equal(2, (await hotel.RequestFromClientAsync(frank, new RemoveRequest(9, ann.Id))).FriendCategoryId);
    }

    [Fact]
    public async Task AFriendMovesBetweenCategoriesAndOutOfThem()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", default));
        await hotel.RequestFromClientAsync(frank, new AddRequest("Work", default));

        Assert.Equal(2, (await hotel.RequestFromClientAsync(frank, new MoveRequest(ann.Id, 2))).FriendCategoryId);
        Assert.Equal(2, frank.ShownFriendCategories.Friends[ann.Id]);

        Assert.Equal(0, (await hotel.RequestFromClientAsync(frank, new MoveRequest(ann.Id, 0))).FriendCategoryId);
        Assert.Empty(frank.ShownFriendCategories.Friends);
    }

    [Fact]
    public async Task OnlyAFriendCanBeMoved()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, _) = await FriendsAsync(hotel);
        var bob = await hotel.LoginAsync("Bob");
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", default));

        Assert.Equal("not_friend", (await hotel.RequestFromClientAsync(frank, new MoveRequest(bob.Id, 1))).Error);
        Assert.Equal("not_friend", (await hotel.RequestFromClientAsync(frank, new AddRequest("Work", bob.Id))).Error);
        Assert.Equal([new FriendCategory(1, "School")], frank.ShownFriendCategories.Categories);
    }

    [Fact]
    public async Task APlayerCannotChangeACategoryThatIsNotTheirs()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(ann, new AddRequest("Family", default));

        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new RenameRequest(1, "Mine", default))).Error);
        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new RemoveRequest(1, default))).Error);
        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new MoveRequest(ann.Id, 1))).Error);
        Assert.Equal([new CategoryView(1, "Family")], (await hotel.RequestFromClientAsync(ann, new ListRequest(default))).Categories);
    }

    [Theory]
    [InlineData("", "name_empty")]
    [InlineData("   ", "name_empty")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAA", "name_too_long")]
    [InlineData("school", "name_taken")]
    public async Task ANameThatBreaksARuleIsRefused(string name, string error)
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, _) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", default));
        await hotel.RequestFromClientAsync(frank, new AddRequest("Work", default));

        Assert.Equal(error, (await hotel.RequestFromClientAsync(frank, new AddRequest(name, default))).Error);
        Assert.Equal(error, (await hotel.RequestFromClientAsync(frank, new RenameRequest(2, name, default))).Error);
        Assert.Equal(["School", "Work"], frank.ShownFriendCategories.Categories.Select(category => category.Name));
    }

    [Fact]
    public async Task ACategoryKeepsItsOwnNameWhenRenamedToItInAnotherCase()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, _) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", default));

        Assert.Equal([new CategoryView(1, "SCHOOL")], (await hotel.RequestFromClientAsync(frank, new RenameRequest(1, "SCHOOL", default))).Categories);
    }

    [Fact]
    public async Task APlayerHasAtMostTheCategoriesThatTheOwnerAllows()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>(options => options.Settings["most_categories"] = "2");
        var (frank, _) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("One", default));
        await hotel.RequestFromClientAsync(frank, new AddRequest("Two", default));

        var answer = await hotel.RequestFromClientAsync(frank, new AddRequest("Three", default));

        Assert.Equal("too_many", answer.Error);
        Assert.Equal(2, answer.MostCategories);
        Assert.Equal(2, frank.ShownFriendCategories.Categories.Count);
    }

    [Fact]
    public async Task APlayerPutsAtMostOneThousandFriendsInCategories()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        var bob = await hotel.LoginAsync("Bob");
        frank.Befriend(bob);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", default));
        var storage = (IStorage)hotel.Services.GetService(typeof(IStorage))!;

        for (var friend = 1000; friend < 1000 + Categories.MostPlacedFriends - 1; friend++) {
            await storage.Table<Placement>().UpsertAsync(new Placement { PlayerId = frank.Id, FriendId = new(friend), CategoryId = 1 });
        }

        Assert.Equal("", (await hotel.RequestFromClientAsync(frank, new MoveRequest(ann.Id, 1))).Error);
        Assert.Equal("too_many_friends", (await hotel.RequestFromClientAsync(frank, new MoveRequest(bob.Id, 1))).Error);
        Assert.Equal("", (await hotel.RequestFromClientAsync(frank, new MoveRequest(ann.Id, 0))).Error);
        Assert.Equal("", (await hotel.RequestFromClientAsync(frank, new MoveRequest(bob.Id, 1))).Error);
    }

    [Fact]
    public async Task TheCategoriesShowAgainAfterTheNextLogin()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", ann.Id));
        await hotel.LogoutAsync(frank);
        Assert.Empty(frank.ShownFriendCategories.Categories);

        await hotel.LoginAsync(frank);
        await hotel.ClientReadyAsync(frank);

        Assert.Equal([new FriendCategory(1, "School")], frank.ShownFriendCategories.Categories);
        Assert.Equal(new Dictionary<PlayerId, int> { [ann.Id] = 1 }, frank.ShownFriendCategories.Friends);
    }

    [Fact]
    public async Task AClientWithoutTheClientPartNeverGetsCategories()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.RequestFromClientAsync(frank, new AddRequest("School", ann.Id));
        await hotel.LogoutAsync(frank);

        await hotel.LoginAsync(frank);

        Assert.Empty(frank.ShownFriendCategories.Categories);
        Assert.Empty(frank.ShownFriendCategories.Friends);
    }

    [Fact]
    public async Task APlayerWithoutCategoriesGetsNoneWhenTheClientPartIsReady()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();

        var frank = await hotel.LoginAsync("Frank");
        await hotel.ClientReadyAsync(frank);

        Assert.Empty(frank.ShownFriendCategories.Categories);
    }

    [Fact]
    public async Task TypingReachesTheClientPartOfTheFriend()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, ann) = await FriendsAsync(hotel);
        await hotel.ClientReadyAsync(ann);

        await hotel.SendFromClientAsync(frank, new TypeMessage(ann.Id, true));
        await hotel.SendFromClientAsync(frank, new TypeMessage(ann.Id, false));

        Assert.Equal([new TypingMessage(frank.Id, "Frank", true), new TypingMessage(frank.Id, "Frank", false)], ann.Messages.OfType<TypingMessage>());
    }

    [Fact]
    public async Task TypingToAPlayerWhoIsNoFriendReachesNobody()
    {
        await using var hotel = await FakeHotel.StartAsync<FriendCategoriesPlugin>();
        var (frank, _) = await FriendsAsync(hotel);
        var bob = await hotel.LoginAsync("Bob");
        await hotel.ClientReadyAsync(bob);

        await hotel.SendFromClientAsync(frank, new TypeMessage(bob.Id, true));

        Assert.Empty(bob.Messages.OfType<TypingMessage>());
    }

    private static async Task<(FakePlayer Frank, FakePlayer Ann)> FriendsAsync(FakeHotel hotel)
    {
        var frank = await hotel.LoginAsync("Frank");
        var ann = await hotel.LoginAsync("Ann");
        frank.Befriend(ann);
        await hotel.ClientReadyAsync(frank);

        return (frank, ann);
    }
}
