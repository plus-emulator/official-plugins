using BuildTool;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace BuildTool.Tests;

public sealed class BuildToolTests
{
    private static readonly RoomInfo Lobby = new(new(1), "Lobby", new(1), "Frank");
    private static readonly RoomInfo Club = new(new(2), "Club", new(99), "Owner");
    private static readonly FurniDefinition Chair = new(30, "chair", "Chair", FurniKind.Floor, 3030, "default", 1, 1, 1, true, false, true);
    private static readonly FurniDefinition Table = new(31, "table", "Table", FurniKind.Floor, 3031, "default", 2, 1, 1, true, false, false);
    private static readonly FurniDefinition Poster = new(32, "poster", "Poster", FurniKind.Wall, 3032, "default", 1, 1, 0, false, false, false);
    private static readonly PlayerId Owner = new(99);

    private int _nextFurni = 100;

    [Fact]
    public async Task AClickSelectsAFurniAndASecondClickTakesItOut()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 2, 2, frank.Id);

        Assert.True((await AskAsync(hotel, frank, new SelectRequest(chair.Id))).Ok);
        Assert.Equal(1, Selection(frank).Count);
        Assert.Equal([chair.Id], Selection(frank).Furni);

        await AskAsync(hotel, frank, new SelectRequest(chair.Id));
        Assert.Equal(0, Selection(frank).Count);
    }

    [Fact]
    public async Task APlayerWhoIsInNoRoomCannotBuild()
    {
        await using var hotel = await FakeHotel.StartAsync<BuildToolPlugin>();
        var frank = hotel.AddPlayer("Frank", 1).Grant("buildtool.use");
        await hotel.LoginAsync(frank);

        Assert.Equal(BuildResult.Refused("no_room"), await AskAsync(hotel, frank, new SelectRequest(new(5))));
    }

    [Fact]
    public async Task EveryPlayerMayUseTheToolRightAfterTheInstall()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 2, 2, frank.Id);
        var guest = hotel.AddPlayer("Guest", 2);
        await hotel.LoginAsync(guest);
        await hotel.EnterRoomAsync(guest, Lobby);

        Assert.True((await AskAsync(hotel, guest, new SelectRequest(chair.Id))).Ok);
    }

    [Fact]
    public async Task WithAllPlayersOffAPlayerWithoutTheKeyCannotUseTheTool()
    {
        var (hotel, frank, room) = await StartAsync(allPlayers: false);
        await using var _ = hotel;
        var chair = Add(room, Chair, 2, 2, frank.Id);
        var guest = hotel.AddPlayer("Guest", 2);
        await hotel.LoginAsync(guest);
        await hotel.EnterRoomAsync(guest, Lobby);

        Assert.Equal(BuildResult.Refused("no_permission"), await AskAsync(hotel, guest, new SelectRequest(chair.Id)));
        Assert.Equal(BuildResult.Refused("no_permission"), await AskAsync(hotel, guest, new UndoRequest()));
    }

    [Fact]
    public async Task TheSelectionStopsAtTheLimitOfTheOwner()
    {
        var (hotel, frank, room) = await StartAsync(maxFurni: 2);
        await using var _ = hotel;
        var furni = Enumerable.Range(0, 5).Select(x => Add(room, Chair, x, 0, frank.Id)).ToList();

        await AskAsync(hotel, frank, new SelectRequest(furni[0].Id));
        await AskAsync(hotel, frank, new SelectRequest(furni[1].Id));

        Assert.Equal(BuildResult.Refused("limit"), await AskAsync(hotel, frank, new SelectRequest(furni[2].Id)));

        await AskAsync(hotel, frank, new ClearRequest());
        await AskAsync(hotel, frank, new SelectRequest(furni[0].Id));
        await AskAsync(hotel, frank, new GrowRequest(Grow.SameKind));
        Assert.Equal((2, 2, false, false), (Selection(frank).Count, Selection(frank).Limit, Selection(frank).CanUndo, Selection(frank).CanRedo));
        Assert.Equal([furni[0].Id, furni[1].Id], Selection(frank).Furni.OrderBy(id => id.Value));
    }

    [Fact]
    public async Task AnActionWithoutASelectionDoesNothing()
    {
        var (hotel, frank, _) = await StartAsync();
        await using var __ = hotel;

        Assert.Equal(BuildResult.Refused("no_selection"), await AskAsync(hotel, frank, new MoveRequest(Direction.East)));
    }

    [Fact]
    public async Task AreaSelectsTheFloorFurniBetweenTwoCornersOnly()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var corner = Add(room, Chair, 1, 1, frank.Id);
        var otherCorner = Add(room, Chair, 3, 3, frank.Id);
        var inside = Add(room, Table, 2, 2, frank.Id);
        var poster = Add(room, Poster, 2, 1, frank.Id);
        var outside = Add(room, Chair, 4, 2, frank.Id);
        var halfOut = Add(room, Table, 3, 1, frank.Id);

        await AskAsync(hotel, frank, new SelectRequest(corner.Id));
        await AskAsync(hotel, frank, new SelectRequest(otherCorner.Id));
        var result = await AskAsync(hotel, frank, new GrowRequest(Grow.Area));

        Assert.Equal(new BuildResult(true, Done: 1), result);
        Assert.Equal(3, Selection(frank).Count);

        await AskAsync(hotel, frank, new MoveRequest(Direction.South));
        Assert.Equal(new Tile(2, 3), Find(room, inside.Id).Tile);
        Assert.Equal(poster.Tile, Find(room, poster.Id).Tile);
        Assert.Equal(outside.Tile, Find(room, outside.Id).Tile);
        Assert.Equal(halfOut.Tile, Find(room, halfOut.Id).Tile);
    }

    [Fact]
    public async Task ADraggedAreaAddsTheFloorFurniInsideIt()
    {
        var (hotel, frank, room) = await StartAsync(maxFurni: 3);
        await using var _ = hotel;
        var picked = Add(room, Chair, 6, 6, frank.Id);
        var inside = Add(room, Table, 2, 2, frank.Id);
        var corner = Add(room, Chair, 4, 3, frank.Id);
        var poster = Add(room, Poster, 3, 2, frank.Id);
        var halfOut = Add(room, Table, 4, 2, frank.Id);
        var outside = Add(room, Chair, 1, 1, frank.Id);
        var tooMany = Add(room, Chair, 3, 3, frank.Id);

        await SelectAsync(hotel, frank, picked);
        var result = await AskAsync(hotel, frank, new SelectAreaRequest(2, 2, 3, 2));

        Assert.Equal(new BuildResult(true, Done: 2), result);
        Assert.Equal(3, Selection(frank).Furni.Count);
        Assert.Contains(picked.Id, Selection(frank).Furni);
        Assert.DoesNotContain(poster.Id, Selection(frank).Furni);
        Assert.DoesNotContain(halfOut.Id, Selection(frank).Furni);
        Assert.DoesNotContain(outside.Id, Selection(frank).Furni);
        Assert.Equal(2, new[] { inside.Id, corner.Id, tooMany.Id }.Count(Selection(frank).Furni.Contains));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, -1)]
    public async Task AnEmptyAreaIsRefused(int width, int length)
    {
        var (hotel, frank, _) = await StartAsync();
        await using var __ = hotel;

        Assert.Equal(BuildResult.Refused("bad_value"), await AskAsync(hotel, frank, new SelectAreaRequest(1, 1, width, length)));
    }

    [Fact]
    public async Task SameKindSelectsEveryFurniOfTheSelectedKinds()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chairs = Enumerable.Range(0, 4).Select(x => Add(room, Chair, x * 2, 5, frank.Id)).ToList();
        Add(room, Table, 0, 0, frank.Id);

        await AskAsync(hotel, frank, new SelectRequest(chairs[0].Id));
        Assert.Equal(new BuildResult(true, Done: 3), await AskAsync(hotel, frank, new GrowRequest(Grow.SameKind)));

        await AskAsync(hotel, frank, new RotateRequest(2));
        Assert.All(room.Furni.Where(furni => furni.DefinitionId == Chair.Id), furni => Assert.Equal(2, furni.Rotation));
        Assert.Equal(0, room.Furni.Single(furni => furni.DefinitionId == Table.Id).Rotation);
    }

    [Fact]
    public async Task AMoveKeepsTheHeightOfEachFurniSoAStackStaysWhole()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var bottom = Add(room, Table, 2, 2, frank.Id);
        var top = Add(room, Chair, 2, 2, frank.Id, height: 1.35);

        await SelectAsync(hotel, frank, bottom, top);
        var result = await AskAsync(hotel, frank, new MoveRequest(Direction.East));

        Assert.Equal(new BuildResult(true, Done: 2), result);
        Assert.Equal((new Tile(3, 2), 0.0), (Find(room, bottom.Id).Tile, Find(room, bottom.Id).Height));
        Assert.Equal((new Tile(3, 2), 1.35), (Find(room, top.Id).Tile, Find(room, top.Id).Height));
    }

    [Fact]
    public async Task FurniInARoomWithoutRightsStayWhereTheyAre()
    {
        var (hotel, frank, room) = await StartAsync(roomInfo: Club);
        await using var _ = hotel;
        var chair = Add(room, Chair, 2, 2, Owner);

        await SelectAsync(hotel, frank, chair);

        Assert.Equal(new BuildResult(true, Done: 0, Failed: 1), await AskAsync(hotel, frank, new MoveRequest(Direction.North)));
        Assert.Equal(new BuildResult(true, Done: 0, Failed: 1), await NextAsync(hotel, frank, new PickUpRequest()));
        Assert.Equal(chair, Find(room, chair.Id));
        Assert.False(Selection(frank).CanUndo);
    }

    [Fact]
    public async Task HeightStateAndDirectionChangeTheSelection()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var lamp = Add(room, Chair, 2, 2, frank.Id, state: "0");

        await SelectAsync(hotel, frank, lamp);
        await AskAsync(hotel, frank, new HeightRequest(2.5));
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        await AskAsync(hotel, frank, new StateRequest(1));
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        await AskAsync(hotel, frank, new RotateRequest(4));

        var changed = Find(room, lamp.Id);
        Assert.Equal((2.5, "1", 4), (changed.Height, changed.State, changed.Rotation));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(40.5)]
    [InlineData(1000)]
    public async Task AHeightOutsideTheRoomIsRefused(double height)
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        await SelectAsync(hotel, frank, Add(room, Chair, 2, 2, frank.Id));

        Assert.Equal(BuildResult.Refused("bad_value"), await AskAsync(hotel, frank, new HeightRequest(height)));
    }

    [Fact]
    public async Task UndoAndRedoRaiseAndLowerBackToTheSameHeights()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var low = Add(room, Chair, 1, 1, frank.Id, height: 0.5);
        var high = Add(room, Chair, 2, 1, frank.Id, height: 3);

        await SelectAsync(hotel, frank, low, high);
        await AskAsync(hotel, frank, new RaiseRequest(0.25));
        Assert.Equal((0.75, 3.25), (Find(room, low.Id).Height, Find(room, high.Id).Height));

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(new BuildResult(true, Done: 2), await AskAsync(hotel, frank, new UndoRequest()));
        Assert.Equal((0.5, 3.0), (Find(room, low.Id).Height, Find(room, high.Id).Height));
        Assert.True(Selection(frank).CanRedo);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        await AskAsync(hotel, frank, new RedoRequest());
        Assert.Equal((0.75, 3.25), (Find(room, low.Id).Height, Find(room, high.Id).Height));
    }

    [Fact]
    public async Task UndoGivesEachFurniItsOwnStateBack()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var off = Add(room, Chair, 1, 1, frank.Id, state: "0");
        var on = Add(room, Chair, 2, 1, frank.Id, state: "3");

        await SelectAsync(hotel, frank, off, on);
        await AskAsync(hotel, frank, new StateRequest(1));
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        await AskAsync(hotel, frank, new UndoRequest());

        Assert.Equal(("0", "3"), (Find(room, off.Id).State, Find(room, on.Id).State));
    }

    [Fact]
    public async Task ACopyComesFromTheInventoryAndGoesNextToTheSelection()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var table = Add(room, Table, 1, 1, frank.Id);
        var chair = Add(room, Chair, 1, 2, frank.Id, height: 0.5, state: "2");
        frank.Furni[Table.Id] = 1;
        frank.Furni[Chair.Id] = 1;

        await SelectAsync(hotel, frank, table, chair);
        var result = await AskAsync(hotel, frank, new CopyRequest(Direction.East));

        Assert.Equal(new BuildResult(true, Done: 2), result);
        Assert.Equal(4, room.Furni.Count);
        Assert.Contains(room.Furni, furni => furni.DefinitionId == Table.Id && furni.Tile == new Tile(3, 1));
        Assert.Contains(room.Furni, furni => furni.DefinitionId == Chair.Id && furni.Tile == new Tile(3, 2) && furni.Height == 0.5 && furni.State == "2");
        Assert.Equal(0, frank.Furni[Table.Id] + frank.Furni[Chair.Id]);
        Assert.Equal(2, Selection(frank).Count);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(new BuildResult(true, Done: 0, Failed: 2), await AskAsync(hotel, frank, new CopyRequest(Direction.East)));
        Assert.Equal(4, room.Furni.Count);
    }

    [Fact]
    public async Task ACopyOntoATileWithoutFloorDoesNothing()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 9, 1, frank.Id);
        var table = Add(room, Table, 7, 1, frank.Id);
        frank.Furni[Chair.Id] = 1;
        frank.Furni[Table.Id] = 1;

        await SelectAsync(hotel, frank, chair, table);

        Assert.Equal(BuildResult.Refused("bad_tile"), await AskAsync(hotel, frank, new CopyRequest(Direction.East)));
        Assert.Equal((2, 2, false), (room.Furni.Count, Selection(frank).Count, Selection(frank).CanUndo));
        Assert.Equal((1, 1), (frank.Furni[Chair.Id], frank.Furni[Table.Id]));
        Assert.Equal(new BuildResult(true, Done: 2), await AskAsync(hotel, frank, new CopyRequest(Direction.South)));
    }

    [Fact]
    public async Task AMoveOntoATileWithoutFloorDoesNothing()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 5, 1, frank.Id);
        var table = Add(room, Table, 8, 1, frank.Id);

        await SelectAsync(hotel, frank, chair, table);

        Assert.Equal(BuildResult.Refused("bad_tile"), await AskAsync(hotel, frank, new MoveRequest(Direction.East)));
        Assert.Equal((new Tile(5, 1), new Tile(8, 1)), (Find(room, chair.Id).Tile, Find(room, table.Id).Tile));
        Assert.Equal(new BuildResult(true, Done: 2), await AskAsync(hotel, frank, new MoveRequest(Direction.West)));
    }

    [Fact]
    public async Task UndoOfACopyPutsTheCopiesBackIntoTheInventory()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 1, 1, frank.Id);
        frank.Furni[Chair.Id] = 1;

        await SelectAsync(hotel, frank, chair);
        await AskAsync(hotel, frank, new CopyRequest(Direction.South));
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        await AskAsync(hotel, frank, new UndoRequest());

        Assert.Equal([chair], room.Furni);
        Assert.Equal(1, frank.Furni[Chair.Id]);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        await AskAsync(hotel, frank, new RedoRequest());
        Assert.Contains(room.Furni, furni => furni.Tile == new Tile(1, 2));
        Assert.Equal(0, frank.Furni[Chair.Id]);
    }

    [Fact]
    public async Task RedoAfterAnUndoneCopyMovesTheNewCopies()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 1, 1, frank.Id);
        frank.Furni[Chair.Id] = 1;

        await SelectAsync(hotel, frank, chair);
        await AskAsync(hotel, frank, new CopyRequest(Direction.East));
        await NextAsync(hotel, frank, new MoveRequest(Direction.South));
        await NextAsync(hotel, frank, new UndoRequest());
        await NextAsync(hotel, frank, new UndoRequest());
        await NextAsync(hotel, frank, new RedoRequest());

        Assert.Equal(new BuildResult(true, Done: 1), await NextAsync(hotel, frank, new RedoRequest()));
        Assert.Contains(room.Furni, furni => furni.Id != chair.Id && furni.Tile == new Tile(2, 2));
    }

    [Fact]
    public async Task UndoOfAPickUpPlacesBackOnlyTheFurniOfTheBuilder()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var guest = hotel.AddPlayer("Guest", 99);
        var mine = Add(room, Chair, 1, 1, frank.Id);
        var theirs = Add(room, Chair, 2, 1, guest.Id);

        await SelectAsync(hotel, frank, mine, theirs);
        Assert.Equal(new BuildResult(true, Done: 2), await AskAsync(hotel, frank, new PickUpRequest()));
        Assert.Empty(room.Furni);
        Assert.Equal((1, 1), (frank.Furni[Chair.Id], guest.Furni[Chair.Id]));
        Assert.Equal(0, Selection(frank).Count);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(new BuildResult(true, Done: 1, Failed: 1), await AskAsync(hotel, frank, new UndoRequest()));

        var back = Assert.Single(room.Furni);
        Assert.Equal((new Tile(1, 1), frank.Id), (back.Tile, back.OwnerId));
        Assert.Equal((0, 1), (frank.Furni[Chair.Id], guest.Furni[Chair.Id]));
    }

    [Fact]
    public async Task UndoUsesTheRightsOfNow()
    {
        var (hotel, frank, room) = await StartAsync(roomInfo: Club);
        await using var _ = hotel;
        room.Rights.Add(frank.Id);
        var chair = Add(room, Chair, 2, 2, Owner);

        await SelectAsync(hotel, frank, chair);
        await AskAsync(hotel, frank, new MoveRequest(Direction.West));
        room.Rights.Remove(frank.Id);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));

        Assert.Equal(new BuildResult(true, Done: 0, Failed: 1), await AskAsync(hotel, frank, new UndoRequest()));
        Assert.Equal(new Tile(1, 2), Find(room, chair.Id).Tile);
    }

    [Fact]
    public async Task ABuilderWaitsTenMillisecondsPerChangedFurni()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var furni = Enumerable.Range(0, 5).Select(x => Add(room, Chair, x, 1, frank.Id)).ToArray();

        await SelectAsync(hotel, frank, furni);
        await AskAsync(hotel, frank, new RaiseRequest(1));

        Assert.Equal(BuildResult.Refused("busy"), await AskAsync(hotel, frank, new RaiseRequest(1)));
        Assert.Equal(BuildResult.Refused("busy"), await AskAsync(hotel, frank, new UndoRequest()));

        await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(50));
        Assert.Equal(new BuildResult(true, Done: 5), await AskAsync(hotel, frank, new RaiseRequest(1)));
    }

    [Fact]
    public async Task TheHistoryKeepsTheLastTwentySteps()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 1, 1, frank.Id);

        await SelectAsync(hotel, frank, chair);

        for (var step = 0; step < 25; step++) {
            await NextAsync(hotel, frank, new RaiseRequest(1));
        }

        for (var step = 0; step < 20; step++) {
            Assert.True((await NextAsync(hotel, frank, new UndoRequest())).Ok);
        }

        Assert.Equal(BuildResult.Refused("nothing_to_undo"), await NextAsync(hotel, frank, new UndoRequest()));
        Assert.Equal(5, Find(room, chair.Id).Height);
    }

    [Fact]
    public async Task LeavingTheRoomEndsTheSelectionAndTheHistory()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var chair = Add(room, Chair, 1, 1, frank.Id);

        await SelectAsync(hotel, frank, chair);
        await AskAsync(hotel, frank, new RaiseRequest(1));
        await hotel.LeaveRoomAsync(frank);
        await hotel.EnterRoomAsync(frank, Lobby);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));

        Assert.Equal(BuildResult.Refused("nothing_to_undo"), await AskAsync(hotel, frank, new UndoRequest()));
        Assert.Equal(BuildResult.Refused("no_selection"), await AskAsync(hotel, frank, new RaiseRequest(1)));
    }

    [Fact]
    public async Task AFurniThatLeftTheRoomLeavesTheSelection()
    {
        var (hotel, frank, room) = await StartAsync();
        await using var _ = hotel;
        var gone = Add(room, Chair, 1, 1, frank.Id);
        var stays = Add(room, Chair, 2, 1, frank.Id);

        await SelectAsync(hotel, frank, gone, stays);
        room.Furni.Remove(gone);

        Assert.Equal(new BuildResult(true, Done: 1), await AskAsync(hotel, frank, new MoveRequest(Direction.South)));
        Assert.Equal(1, Selection(frank).Count);
    }

    private async Task<(FakeHotel Hotel, FakePlayer Frank, FakeRoom Room)> StartAsync(RoomInfo? roomInfo = null, int? maxFurni = null, bool? allPlayers = null)
    {
        var info = roomInfo ?? Lobby;
        var hotel = await FakeHotel.StartAsync<BuildToolPlugin>(options =>
        {
            if (maxFurni is { } max) {
                options.Settings["max_furni"] = max.ToString();
            }

            if (allPlayers is { } all) {
                options.Settings["all_players"] = all ? "true" : "false";
            }
        });
        var room = hotel.Rooms.AddRoom(info);
        hotel.Rooms.AddDefinition(Chair);
        hotel.Rooms.AddDefinition(Table);
        hotel.Rooms.AddDefinition(Poster);
        var frank = hotel.AddPlayer("Frank", 1).Grant("buildtool.use");
        await hotel.LoginAsync(frank);
        await hotel.EnterRoomAsync(frank, info);
        await hotel.ClientReadyAsync(frank);

        return (hotel, frank, room);
    }

    private FurniInfo Add(FakeRoom room, FurniDefinition definition, int x, int y, PlayerId owner, double height = 0, string state = "")
    {
        var furni = new FurniInfo(new(_nextFurni++), definition.Id, definition.ItemName, definition.InteractionName, new(x, y), definition.Width, definition.Length, height, 0, state, owner);
        room.Furni.Add(furni);

        return furni;
    }

    private static async Task SelectAsync(FakeHotel hotel, FakePlayer player, params FurniInfo[] furni)
    {
        foreach (var item in furni) {
            await AskAsync(hotel, player, new SelectRequest(item.Id));
        }
    }

    private static Task<BuildResult> AskAsync(FakeHotel hotel, FakePlayer player, IRequest<BuildResult> request) => hotel.RequestFromClientAsync(player, request);

    /// <summary>An action after the wait of the last one.</summary>
    private static async Task<BuildResult> NextAsync(FakeHotel hotel, FakePlayer player, IRequest<BuildResult> request)
    {
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));

        return await AskAsync(hotel, player, request);
    }

    private static SelectionMessage Selection(FakePlayer player) => player.Messages.OfType<SelectionMessage>().Last();

    private static FurniInfo Find(FakeRoom room, FurniId id) => room.Furni.Single(furni => furni.Id == id);
}
