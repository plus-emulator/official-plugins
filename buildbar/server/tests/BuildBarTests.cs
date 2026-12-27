using BuildBar;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace BuildBar.Tests;

public sealed class BuildBarTests
{
    private static readonly RoomInfo Lobby = new(new(1), "Lobby", new(1), "Frank");
    private static readonly FurniDefinition Rock = new(30, "rock", "Rock", FurniKind.Floor, 3030, "default", 1, 1, 1, true, false, false);
    private static readonly FurniDefinition Grass = new(31, "grass", "Grass", FurniKind.Floor, 3031, "default", 2, 2, 0.1, true, true, false);
    private static readonly FurniDefinition Poster = new(32, "poster", "Poster", FurniKind.Wall, 3030, "default", 1, 1, 0, false, false, false);

    private static SlotView Furni(int slot, int type = 3030) => new(slot, 700 + slot, type, false, "", 2, 1);

    [Fact]
    public async Task TheFirstOpenMakesAProfileAndLaterOpensKeepIt()
    {
        await using var hotel = await FakeHotel.StartAsync<BuildBarPlugin>();
        var frank = await hotel.LoginAsync("Frank");

        var first = await hotel.RequestFromClientAsync(frank, new OpenRequest("My build"));
        var second = await hotel.RequestFromClientAsync(frank, new OpenRequest("Other"));

        Assert.Equal("", first.Error);
        Assert.Equal("My build", Assert.Single(first.Profiles).Name);
        Assert.Empty(first.Profiles[0].Slots);
        Assert.Equal(first.Profiles[0].Id, first.Active);
        Assert.Equal("My build", Assert.Single(second.Profiles).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a first name that is much longer than a profile name may be")]
    public async Task AFirstNameThatDoesNotFitStillMakesAProfile(string name)
    {
        await using var hotel = await FakeHotel.StartAsync<BuildBarPlugin>();
        var frank = await hotel.LoginAsync("Frank");

        var answer = await hotel.RequestFromClientAsync(frank, new OpenRequest(name));

        Assert.InRange(Assert.Single(answer.Profiles).Name.Length, 1, answer.LongestName);
    }

    [Fact]
    public async Task ANewProfileIsEmptyAndShownAtOnce()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;
        await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, Furni(0)));

        var answer = await hotel.RequestFromClientAsync(frank, new AddRequest("  Nature "));

        Assert.Equal("", answer.Error);
        Assert.Equal(["My build", "Nature"], answer.Profiles.Select(profile => profile.Name));
        Assert.Empty(answer.Profiles[1].Slots);
        Assert.Equal(answer.Profiles[1].Id, answer.Active);
    }

    [Fact]
    public async Task EachProfileHasItsOwnFurniAndASwapShowsThem()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;
        await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, Furni(0)));
        var second = (await hotel.RequestFromClientAsync(frank, new AddRequest("Nature"))).Active;
        await hotel.RequestFromClientAsync(frank, new SetSlotRequest(second, Furni(8, 3031)));

        var answer = await hotel.RequestFromClientAsync(frank, new SelectRequest(first));

        Assert.Equal(first, answer.Active);
        Assert.Equal([Furni(0)], answer.Profiles[0].Slots);
        Assert.Equal([Furni(8, 3031)], answer.Profiles[1].Slots);
    }

    [Fact]
    public async Task TheProfilesAndThePickStayAfterALogout()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;
        await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, Furni(3)));
        await hotel.RequestFromClientAsync(frank, new AddRequest("Nature"));
        await hotel.RequestFromClientAsync(frank, new SelectRequest(first));
        await hotel.LogoutAsync(frank);
        await hotel.LoginAsync(frank);

        var answer = await hotel.RequestFromClientAsync(frank, new OpenRequest("x"));

        Assert.Equal(first, answer.Active);
        Assert.Equal(2, answer.Profiles.Count);
        Assert.Equal([Furni(3)], answer.Profiles[0].Slots);
    }

    [Fact]
    public async Task ASlotTakesANewFurniAndCanBeEmptied()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;
        await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, Furni(4)));

        var changed = await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, Furni(4, 3031)));
        var cleared = await hotel.RequestFromClientAsync(frank, new ClearSlotRequest(first, 4));

        Assert.Equal([Furni(4, 3031)], changed.Profiles[0].Slots);
        Assert.Empty(cleared.Profiles[0].Slots);
    }

    [Theory]
    [InlineData(-1, 700, 3030, 2, 0)]
    [InlineData(9, 700, 3030, 2, 0)]
    [InlineData(0, 0, 3030, 2, 0)]
    [InlineData(0, 700, 0, 2, 0)]
    [InlineData(0, 700, 3030, 8, 0)]
    [InlineData(0, 700, 3030, -2, 0)]
    [InlineData(0, 700, 3030, 2, -1)]
    public async Task ASlotRefusesABadValue(int slot, int offer, int type, int direction, int state)
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;

        var answer = await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, new(slot, offer, type, false, "", direction, state)));

        Assert.Equal("bad_value", answer.Error);
        Assert.Empty(answer.Profiles[0].Slots);
    }

    [Fact]
    public async Task ASlotRefusesAParamThatIsTooLong()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;

        var answer = await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, Furni(0) with { Param = new string('a', 101) }));

        Assert.Equal("bad_value", answer.Error);
    }

    [Fact]
    public async Task ARenameKeepsTheFurni()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;
        await hotel.RequestFromClientAsync(frank, new SetSlotRequest(first, Furni(0)));

        var answer = await hotel.RequestFromClientAsync(frank, new RenameRequest(first, "Castle"));

        Assert.Equal("Castle", answer.Profiles[0].Name);
        Assert.Equal([Furni(0)], answer.Profiles[0].Slots);
    }

    [Theory]
    [InlineData("   ", "name_empty")]
    [InlineData("a name of more than 25 letters", "name_too_long")]
    [InlineData("NATURE", "name_taken")]
    public async Task ABadNameIsRefused(string name, string error)
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;
        await hotel.RequestFromClientAsync(frank, new AddRequest("Nature"));

        Assert.Equal(error, (await hotel.RequestFromClientAsync(frank, new AddRequest(name))).Error);
        var answer = await hotel.RequestFromClientAsync(frank, new RenameRequest(first, name));

        Assert.Equal(error, answer.Error);
        Assert.Equal(["My build", "Nature"], answer.Profiles.Select(profile => profile.Name));
    }

    [Fact]
    public async Task TheOwnerLimitsTheNumberOfProfiles()
    {
        await using var hotel = await FakeHotel.StartAsync<BuildBarPlugin>(options => options.Settings["most_profiles"] = "2");
        var frank = await hotel.LoginAsync("Frank");
        await hotel.RequestFromClientAsync(frank, new OpenRequest("One"));
        await hotel.RequestFromClientAsync(frank, new AddRequest("Two"));

        var answer = await hotel.RequestFromClientAsync(frank, new AddRequest("Three"));

        Assert.Equal("too_many", answer.Error);
        Assert.Equal(2, answer.Profiles.Count);
        Assert.Equal(2, answer.MostProfiles);
    }

    [Fact]
    public async Task ARemovedProfileTakesItsFurniWithItAndAnotherProfileShows()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;
        var second = (await hotel.RequestFromClientAsync(frank, new AddRequest("Nature"))).Active;
        await hotel.RequestFromClientAsync(frank, new SetSlotRequest(second, Furni(0)));

        var answer = await hotel.RequestFromClientAsync(frank, new RemoveRequest(second));
        var again = await hotel.RequestFromClientAsync(frank, new AddRequest("New"));

        Assert.Equal(first, answer.Active);
        Assert.Equal("My build", Assert.Single(answer.Profiles).Name);
        Assert.Empty(again.Profiles[1].Slots);
    }

    [Fact]
    public async Task TheLastProfileStays()
    {
        var (hotel, frank, first) = await OpenAsync();
        await using var _ = hotel;

        var answer = await hotel.RequestFromClientAsync(frank, new RemoveRequest(first));

        Assert.Equal("last_profile", answer.Error);
        Assert.Single(answer.Profiles);
    }

    [Fact]
    public async Task AProfileThatThePlayerDoesNotHaveIsNotFound()
    {
        var (hotel, frank, _) = await OpenAsync();
        await using var __ = hotel;
        var ann = await hotel.LoginAsync("Ann");
        await hotel.RequestFromClientAsync(ann, new OpenRequest("Ann"));
        var other = (await hotel.RequestFromClientAsync(ann, new AddRequest("Only Ann"))).Active;

        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new SelectRequest(other))).Error);
        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new RenameRequest(other, "Mine"))).Error);
        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new RemoveRequest(other))).Error);
        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new SetSlotRequest(other, Furni(0)))).Error);
        Assert.Equal("not_found", (await hotel.RequestFromClientAsync(frank, new ClearSlotRequest(other, 0))).Error);
        Assert.Equal("Only Ann", (await hotel.RequestFromClientAsync(ann, new OpenRequest("x"))).Profiles[1].Name);
    }

    [Fact]
    public async Task APlacedFurniGoesToTheHeightAndStateOfTheBar()
    {
        var (hotel, frank, room) = await BuildAsync();
        await using var _ = hotel;
        await hotel.SendFromClientAsync(frank, new UseMessage(3030, true, 3.5, 2));

        await PlaceAsync(hotel, frank, room, 50, Rock);

        var placed = Assert.Single(room.Furni);
        Assert.Equal(3.5, placed.Height);
        Assert.Equal("2", placed.State);
        Assert.Equal(new Tile(4, 5), placed.Tile);
        Assert.Equal(2, placed.Rotation);
    }

    [Fact]
    public async Task WithoutAHeightTheFurniKeepsTheHeightThatItGot()
    {
        var (hotel, frank, room) = await BuildAsync();
        await using var _ = hotel;
        await hotel.SendFromClientAsync(frank, new UseMessage(3030, false, 9, 1));

        await PlaceAsync(hotel, frank, room, 50, Rock, height: 1.2);

        Assert.Equal(1.2, room.Furni[0].Height);
        Assert.Equal("1", room.Furni[0].State);
    }

    [Fact]
    public async Task AFurniThatTakesNoStateStillGetsItsHeight()
    {
        var (hotel, frank, room) = await BuildAsync();
        await using var _ = hotel;
        await hotel.SendFromClientAsync(frank, new UseMessage(3030, true, 3, 2));

        await PlaceAsync(hotel, frank, room, 50, Rock, state: "open");

        Assert.Equal(3, room.Furni[0].Height);
        Assert.Equal("open", room.Furni[0].State);
    }

    [Fact]
    public async Task OtherFurniAndFurniAfterTheStopStayAsTheyAre()
    {
        var (hotel, frank, room) = await BuildAsync();
        await using var _ = hotel;
        await hotel.SendFromClientAsync(frank, new UseMessage(3030, true, 3, 2));
        await PlaceAsync(hotel, frank, room, 50, Grass);
        await PlaceAsync(hotel, frank, room, 51, Poster);
        await hotel.SendFromClientAsync(frank, new UseMessage(0, false, 0, 0));
        await PlaceAsync(hotel, frank, room, 52, Rock);

        Assert.All(room.Furni, furni => Assert.Equal((0, ""), (furni.Height, furni.State)));
    }

    [Fact]
    public async Task TheUseEndsWhenThePlayerLeavesTheRoom()
    {
        var (hotel, frank, room) = await BuildAsync();
        await using var _ = hotel;
        await hotel.SendFromClientAsync(frank, new UseMessage(3030, true, 3, 2));
        await hotel.LeaveRoomAsync(frank);
        await hotel.EnterRoomAsync(frank, Lobby);

        await PlaceAsync(hotel, frank, room, 50, Rock);

        Assert.Equal(0, room.Furni[0].Height);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(41, 40)]
    public async Task AHeightOutsideTheRulesOfTheHotelGoesToTheNearestOne(double asked, double height)
    {
        var (hotel, frank, room) = await BuildAsync();
        await using var _ = hotel;
        await hotel.SendFromClientAsync(frank, new UseMessage(3030, true, asked, 0));

        await PlaceAsync(hotel, frank, room, 50, Rock, height: 5);

        Assert.Equal(height, room.Furni[0].Height);
    }

    private static async Task<(FakeHotel Hotel, FakePlayer Frank, int First)> OpenAsync()
    {
        var hotel = await FakeHotel.StartAsync<BuildBarPlugin>();
        var frank = await hotel.LoginAsync("Frank");

        return (hotel, frank, (await hotel.RequestFromClientAsync(frank, new OpenRequest("My build"))).Active);
    }

    private static async Task<(FakeHotel Hotel, FakePlayer Frank, FakeRoom Room)> BuildAsync()
    {
        var hotel = await FakeHotel.StartAsync<BuildBarPlugin>();
        var room = hotel.Rooms.AddRoom(Lobby);

        foreach (var definition in new[] { Rock, Grass, Poster }) {
            hotel.Rooms.AddDefinition(definition);
        }

        var frank = hotel.AddPlayer("Frank", 1);
        await hotel.LoginAsync(frank);
        await hotel.EnterRoomAsync(frank, Lobby);

        return (hotel, frank, room);
    }

    /// <summary>The hotel placed a Builders Club furni for the player and tells the plugin.</summary>
    private static async Task PlaceAsync(FakeHotel hotel, FakePlayer player, FakeRoom room, int id, FurniDefinition definition, double height = 0, string state = "")
    {
        var furni = new FurniInfo(new(id), definition.Id, definition.ItemName, definition.InteractionName, new(4, 5), definition.Width, definition.Length, height, 2, state, player.Id);
        room.Furni.Add(furni);
        await hotel.PublishAsync(new FurniPlaced(player, Lobby.Id, furni));
    }
}
