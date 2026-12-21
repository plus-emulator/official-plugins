using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace DeleteItem.Tests;

public sealed class DeleteItemTests
{
    private const int Throne = 230;

    [Fact]
    public async Task ThePlayerDeletesSomeFurniOfAStack()
    {
        await using var hotel = await FakeHotel.StartAsync<DeleteItemPlugin>();
        var frank = await hotel.LoginAsync("Frank");
        var thrones = frank.AddInventoryFurni(Throne, 3);

        var answer = await hotel.RequestFromClientAsync(frank, new DeleteRequest([thrones[0], thrones[1]]));

        Assert.Equal(new DeleteAnswer(true, "", 2), answer);
        Assert.Equal([thrones[2]], frank.InventoryFurni.Keys);
        Assert.Equal(1, frank.Furni[Throne]);
    }

    [Fact]
    public async Task FurniOfAnotherPlayerStopTheWholeDelete()
    {
        await using var hotel = await FakeHotel.StartAsync<DeleteItemPlugin>();
        var frank = await hotel.LoginAsync("Frank");
        var gemma = await hotel.LoginAsync("Gemma");
        var mine = frank.AddInventoryFurni(Throne);
        var hers = gemma.AddInventoryFurni(Throne);

        var answer = await hotel.RequestFromClientAsync(frank, new DeleteRequest([mine[0], hers[0]]));

        Assert.Equal(new DeleteAnswer(false, "refused", 0), answer);
        Assert.Single(frank.InventoryFurni);
        Assert.Single(gemma.InventoryFurni);
    }

    [Fact]
    public async Task APlayerWhoTradesDeletesNothing()
    {
        await using var hotel = await FakeHotel.StartAsync<DeleteItemPlugin>();
        var frank = await hotel.LoginAsync("Frank");
        var thrones = frank.AddInventoryFurni(Throne, 2);
        frank.IsTrading = true;

        Assert.Equal(new DeleteAnswer(false, "refused", 0), await hotel.RequestFromClientAsync(frank, new DeleteRequest(thrones)));
        Assert.Equal(2, frank.InventoryFurni.Count);
    }

    [Fact]
    public async Task AnEmptyOrTooLongListOrAnIdTwiceDeletesNothing()
    {
        await using var hotel = await FakeHotel.StartAsync<DeleteItemPlugin>();
        var frank = await hotel.LoginAsync("Frank");
        var thrones = frank.AddInventoryFurni(Throne, Requests.MostFurni + 1);
        var invalid = new DeleteAnswer(false, "invalid", 0);

        Assert.Equal(invalid, await hotel.RequestFromClientAsync(frank, new DeleteRequest([])));
        Assert.Equal(invalid, await hotel.RequestFromClientAsync(frank, new DeleteRequest(thrones)));
        Assert.Equal(invalid, await hotel.RequestFromClientAsync(frank, new DeleteRequest([thrones[0], thrones[0]])));

        Assert.Equal(Requests.MostFurni + 1, frank.InventoryFurni.Count);
    }
}
