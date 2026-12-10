using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Stress.Tests;

public sealed class StressTests
{
    private static readonly RoomInfo Home = new(new(1), "Home", new(10), "Owner");
    private static readonly RoomInfo Other = new(new(2), "Other", new(20), "Someone");
    private static readonly RoomInfo Public = new(new(3), "Lobby", new(0), "");

    [Fact]
    public async Task PlayersComeInAtTheDoorInBatchesAndClearAgain()
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;

        await hotel.SayAsync(owner, ":stress players 250");

        Assert.Equal(250, room.TemporaryAvatars.Count);
        Assert.All(room.TemporaryAvatars, avatar =>
        {
            Assert.Equal(TemporaryAvatarKind.Player, avatar.Avatar.Kind);
            Assert.False(avatar.Avatar.OnHorse);
            Assert.Equal("", avatar.Avatar.Look);
            Assert.Contains(avatar.Avatar.Gender, new[] { "M", "F" });
        });
        Assert.Equal("Created 250 roaming stress players (250 players). Use :stress players clear to remove them.", owner.Whispers[^1]);

        await hotel.SayAsync(owner, ":stress players clear");

        Assert.Empty(room.TemporaryAvatars);
        Assert.Equal("Cleared 250 stress players.", owner.Whispers[^1]);
    }

    [Fact]
    public async Task BotsAreTemporaryBotsAndTheirClearLeavesThePlayers()
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;

        await hotel.SayAsync(owner, ":stress bots 30");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(11));
        await hotel.SayAsync(owner, ":stress players 5");

        Assert.Equal(30, room.TemporaryAvatars.Count(avatar => avatar.Avatar.Kind == TemporaryAvatarKind.Bot));
        Assert.Contains("Created 30 temporary stress bots (30/2000)", owner.Whispers[^2]);

        await hotel.SayAsync(owner, ":stress bots clear");

        Assert.Equal("Cleared 30 temporary stress bots.", owner.Whispers[^1]);
        Assert.Equal(5, room.TemporaryAvatars.Count);
        Assert.All(room.TemporaryAvatars, avatar => Assert.Equal(TemporaryAvatarKind.Player, avatar.Avatar.Kind));
    }

    [Fact]
    public async Task RoamingPlayersWalkToWalkableTilesAndTalkNowAndThen()
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;
        await hotel.SayAsync(owner, ":stress players 40");
        var door = room.TemporaryAvatars.Select(avatar => avatar.Tile).Distinct().Single();

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(30));

        Assert.True(room.TemporaryAvatars.Count(avatar => avatar.Tile != door) >= 30);
        Assert.All(room.TemporaryAvatars, avatar => Assert.True(avatar.Tile.X < room.Width && avatar.Tile.Y < room.Length));
        Assert.NotEmpty(room.TemporaryAvatars.SelectMany(avatar => avatar.Said));
    }

    [Fact]
    public async Task HeavyPlayersRideHorsesOnTheRollerUnderTheCallerAndStayThere()
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;
        room.Furni.Add(new(new(7), 50, "roller", "roller", new(2, 3), 1, 1, 0.3, 4, "0", new(10)));
        room.Furni.Add(new(new(8), 50, "roller", "roller", new(5, 5), 1, 1, 0.3, 2, "0", new(10)));
        room.Avatars.Add(new(new(1), owner.Id, "Owner", new(5, 5), 0, 2, GameTeam.None, 0, 0, false));

        await hotel.SayAsync(owner, ":stress players 20 heavy");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(20, room.TemporaryAvatars.Count);
        Assert.All(room.TemporaryAvatars, avatar =>
        {
            Assert.True(avatar.Avatar.OnHorse);
            Assert.Equal(new Tile(5, 5), avatar.Tile);
        });
        Assert.Equal("Created 20 stress players riding horses on the roller at 5,5 (20 players). Use :stress players clear to remove them.", owner.Whispers[^1]);
    }

    [Fact]
    public async Task HeavyModeWithoutARollerAndTooManyAvatarsAreRefusedBeforeAnythingComes()
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;

        await hotel.SayAsync(owner, ":stress players 5 heavy");
        Assert.Equal("Heavy mode needs a roller in the room. Stand on one or place one first.", owner.Whispers[^1]);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(11));
        await hotel.SayAsync(owner, ":stress players 1500");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(11));
        await hotel.SayAsync(owner, ":stress bots 501");

        Assert.Equal("This room has 1500 stress avatars and horses. The limit is 2000. Use :stress players clear or :stress bots clear first.", owner.Whispers[^1]);
        Assert.Equal(1500, room.TemporaryAvatars.Count);
    }

    [Fact]
    public async Task TheHotelLimitStopsASpawnAndSaysHowManyCameIn()
    {
        var (hotel, owner, _) = await StartAsync();
        await using var _hotel = hotel;
        var second = await OwnerOfNewRoomAsync(hotel, 4, "Second");
        var third = await OwnerOfNewRoomAsync(hotel, 5, "Third");

        await hotel.SayAsync(owner, ":stress players 2000");
        await hotel.SayAsync(second.Player, ":stress players 1900");
        await hotel.SayAsync(third.Player, ":stress players 120");

        Assert.Equal(100, third.Room.TemporaryAvatars.Count);
        Assert.Equal("Created 100 of 120 stress players. The hotel holds at most 4000 temporary avatars and horses.", third.Player.Whispers[^1]);
    }

    private static async Task<(FakePlayer Player, FakeRoom Room)> OwnerOfNewRoomAsync(FakeHotel hotel, int id, string name)
    {
        var player = hotel.AddPlayer(name + "Owner", id * 10);
        player.Grant(Permissions.Spawn);
        var room = hotel.Rooms.AddRoom(new(new(id), name, player.Id, player.Name), 30, 30);
        await hotel.LoginAsync(player);
        await hotel.EnterRoomAsync(player, room.Info);

        return (player, room);
    }

    [Fact]
    public async Task OnlyTheOwnRoomUnlessTheRankMaySpawnInAnyRoomAndNeverInAPublicRoom()
    {
        var (hotel, owner, _) = await StartAsync();
        await using var _hotel = hotel;
        hotel.Rooms.AddRoom(Other);
        hotel.Rooms.AddRoom(Public);

        await hotel.EnterRoomAsync(owner, Other);
        await hotel.SayAsync(owner, ":stress players 5");
        Assert.Equal("Stress spawning is only allowed in your own rooms.", owner.Whispers[^1]);

        owner.Grant(Permissions.AnyRoom);
        await hotel.SayAsync(owner, ":stress players 5");
        Assert.StartsWith("Created 5 roaming stress players", owner.Whispers[^1]);

        await hotel.EnterRoomAsync(owner, Public);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(11));
        await hotel.SayAsync(owner, ":stress players 5");
        Assert.Equal("Stress spawning is not allowed in public rooms.", owner.Whispers[^1]);
    }

    [Fact]
    public async Task APlayerWaitsTenSecondsBetweenTwoSpawnsButNotForAClear()
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;

        await hotel.SayAsync(owner, ":stress players 5");
        await hotel.SayAsync(owner, ":stress bots 5");
        Assert.Equal("Wait 10 seconds between stress requests.", owner.Whispers[^1]);

        await hotel.SayAsync(owner, ":stress players clear");
        Assert.Equal("Cleared 5 stress players.", owner.Whispers[^1]);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(10));
        await hotel.SayAsync(owner, ":stress bots 5");
        Assert.Equal(5, room.TemporaryAvatars.Count);
    }

    [Theory]
    [InlineData(":stress")]
    [InlineData(":stress bots")]
    [InlineData(":stress bots 0")]
    [InlineData(":stress bots 2001")]
    [InlineData(":stress bots many")]
    [InlineData(":stress players 5 light")]
    [InlineData(":stress players clear heavy")]
    [InlineData(":stress users 5")]
    public async Task AWrongCommandShowsTheUsage(string text)
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;

        await hotel.SayAsync(owner, text);

        Assert.Equal("Usage: :stress bots <1-2000>, :stress bots clear, :stress players <1-2000> [heavy] or :stress players clear.", owner.Whispers[^1]);
        Assert.Empty(room.TemporaryAvatars);
    }

    [Fact]
    public async Task WhenTheCallerLeavesTheRoomAllStressAvatarsThereLeaveToo()
    {
        var (hotel, owner, room) = await StartAsync();
        await using var _ = hotel;
        await hotel.SayAsync(owner, ":stress players 10");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(11));
        await hotel.SayAsync(owner, ":stress bots 10");

        await hotel.LeaveRoomAsync(owner);

        Assert.Empty(room.TemporaryAvatars);
    }

    [Fact]
    public async Task APlayerWithoutTheKeyCannotUseTheCommand()
    {
        var (hotel, _, room) = await StartAsync();
        await using var _hotel = hotel;
        var guest = hotel.AddPlayer("Guest", 11);
        await hotel.LoginAsync(guest);
        await hotel.EnterRoomAsync(guest, Home);

        await hotel.SayAsync(guest, ":stress players 5");

        Assert.Empty(room.TemporaryAvatars);
    }

    private static async Task<(FakeHotel Hotel, FakePlayer Owner, FakeRoom Room)> StartAsync()
    {
        var hotel = await FakeHotel.StartAsync<StressPlugin>();
        var room = hotel.Rooms.AddRoom(Home, 12, 12);
        var owner = hotel.AddPlayer("Owner", 10);
        owner.Grant(Permissions.Spawn);
        await hotel.LoginAsync(owner);
        await hotel.EnterRoomAsync(owner, Home);

        return (hotel, owner, room);
    }
}
