using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace LampGlow.Tests;

public sealed class LampGlowTests
{
    private static readonly RoomInfo Lounge = new(new(7), "Lounge", new(1), "Frank");

    [Fact]
    public async Task ThePlayerLearnsWhichFurniTypesInTheRoomAreLamps()
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();
        var room = hotel.Rooms.AddRoom(Lounge);
        room.Furni.AddRange([Lantern(hotel, 70, 30, 4001, Lamp.Name), Lantern(hotel, 71, 31, 4002, "default"), Lantern(hotel, 72, 32, 4003, ReversedLamp.Name)]);
        var frank = await hotel.LoginAsync("Frank");
        await hotel.EnterRoomAsync(frank, Lounge);

        var answer = await hotel.RequestFromClientAsync(frank, new LampsRequest());

        Assert.Equal(Lounge.Id.Value, answer.Room);
        Assert.Equal([4001], answer.Lamps);
        Assert.Equal([4003], answer.ReversedLamps);
    }

    [Fact]
    public async Task ATypeThatStandsInTheRoomTwiceIsSentOnce()
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();
        var lantern = Lantern(hotel, 70, 30, 4001, Lamp.Name);
        hotel.Rooms.AddRoom(Lounge).Furni.AddRange([lantern, lantern with { Id = new(71) }]);
        var frank = await hotel.LoginAsync("Frank");
        await hotel.EnterRoomAsync(frank, Lounge);

        var answer = await hotel.RequestFromClientAsync(frank, new LampsRequest());

        Assert.Equal([4001], answer.Lamps);
    }

    [Fact]
    public async Task AWallFurniIsNoLamp()
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();
        hotel.Rooms.AddRoom(Lounge).Furni.Add(Lantern(hotel, 70, 30, 4001, Lamp.Name, FurniKind.Wall));
        var frank = await hotel.LoginAsync("Frank");
        await hotel.EnterRoomAsync(frank, Lounge);

        var answer = await hotel.RequestFromClientAsync(frank, new LampsRequest());

        Assert.Empty(answer.Lamps);
    }

    [Fact]
    public async Task APlayerOutsideARoomGetsNoRoomAndNoLamps()
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();
        hotel.Rooms.AddRoom(Lounge).Furni.Add(Lantern(hotel, 70, 30, 4001, Lamp.Name));
        var frank = await hotel.LoginAsync("Frank");

        var answer = await hotel.RequestFromClientAsync(frank, new LampsRequest());

        Assert.Equal(0, answer.Room);
        Assert.Empty(answer.Lamps);
    }

    [Fact]
    public async Task TheAnswerHasTheLightOfTheSettings()
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();
        var frank = await hotel.LoginAsync("Frank");
        await hotel.ChangeSettingAsync("brightness", "150");
        await hotel.ChangeSettingAsync("reach", "4");
        await hotel.ChangeSettingAsync("room_dim", "0");

        var answer = await hotel.RequestFromClientAsync(frank, new LampsRequest());

        Assert.Equal((150, 4, 0), (answer.Brightness, answer.Reach, answer.RoomDim));
    }

    [Theory]
    [InlineData("5", "1", "-10", 10, 2, 0)]
    [InlineData("900", "90", "100", 300, 12, 80)]
    public async Task ASettingOutsideItsRangeGetsTheClosestAllowedValue(string brightness, string reach, string dim, int sentBrightness, int sentReach, int sentDim)
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();
        var frank = await hotel.LoginAsync("Frank");
        await hotel.ChangeSettingAsync("brightness", brightness);
        await hotel.ChangeSettingAsync("reach", reach);
        await hotel.ChangeSettingAsync("room_dim", dim);

        var answer = await hotel.RequestFromClientAsync(frank, new LampsRequest());

        Assert.Equal((sentBrightness, sentReach, sentDim), (answer.Brightness, answer.Reach, answer.RoomDim));
    }

    [Theory]
    [InlineData(Lamp.Name, "1")]
    [InlineData(ReversedLamp.Name, "0")]
    public async Task ALampLightsUpWhenAPlayerPlacesIt(string interaction, string litState)
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();

        var actions = await hotel.PlaceInteractionAsync(new(Lounge.Id, Furni(70, interaction), new(1)));

        Assert.Equal([new RoomAction("SetState", Furni: new FurniId(70), Text: litState)], actions);
    }

    [Fact]
    public async Task TheHotelSwitchesTheLampItself()
    {
        await using var hotel = await FakeHotel.StartAsync<LampGlowPlugin>();
        var frank = new AvatarInfo(new(4), new(1), "Frank", new(2, 2), 0, 2, GameTeam.None, 0, 0, false);

        Assert.Null(await hotel.UseInteractionAsync(new(Lounge.Id, Furni(70, Lamp.Name), frank, 0, HasRights: true)));
    }

    private static FurniInfo Lantern(FakeHotel hotel, int id, int definitionId, int clientId, string interaction, FurniKind kind = FurniKind.Floor)
    {
        hotel.Rooms.AddDefinition(new(definitionId, "lamp", "Lamp", kind, clientId, interaction, 1, 1, 1, false, false, false));

        return Furni(id, interaction) with { DefinitionId = definitionId };
    }

    private static FurniInfo Furni(int id, string interaction) => new(new(id), 30, "lamp", interaction, new(2, 2), 1, 1, 1, 0, "0", new(1));
}
