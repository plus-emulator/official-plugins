using Plus.Plugin.Testing;
using Xunit;

namespace CommandList.Tests;

public sealed class CommandListTests
{
    private static readonly CommandView Ha = new("ha", "%message%", "Send a message to the entire hotel.");
    private static readonly CommandView Hal = new("hal", "%link% %message%", "Send a message to the entire hotel, with a link.");
    private static readonly CommandView Sit = new("sit", "", "Sit down.");

    [Fact]
    public async Task APlayerGetsOnlyTheCommandsThatTheirRankMayUse()
    {
        await using var hotel = await StartAsync();
        var staff = await LoginAsync(hotel, "Staff", 1, "command.ha", "command.hal");
        var guest = await LoginAsync(hotel, "Guest", 2);

        Assert.Equal([Ha, Hal, Sit], await AskAsync(hotel, staff));
        Assert.Equal([Sit], await AskAsync(hotel, guest));
    }

    [Fact]
    public async Task ACommandThatTheRankGetsLaterIsInTheNextList()
    {
        await using var hotel = await StartAsync();
        var guest = await LoginAsync(hotel, "Guest", 2);

        Assert.Equal([Sit], await AskAsync(hotel, guest));

        guest.Grant("command.ha");

        Assert.Equal([Ha, Sit], await AskAsync(hotel, guest));
    }

    private static async Task<FakeHotel> StartAsync()
    {
        var hotel = await FakeHotel.StartAsync<CommandListPlugin>();
        hotel.AddHotelCommand("sit", "", "Sit down.");
        hotel.AddHotelCommand("hal", "%link% %message%", "Send a message to the entire hotel, with a link.", "command.hal");
        hotel.AddHotelCommand("ha", "%message%", "Send a message to the entire hotel.", "command.ha");

        return hotel;
    }

    private static async Task<FakePlayer> LoginAsync(FakeHotel hotel, string name, int id, params string[] keys)
    {
        var player = hotel.AddPlayer(name, id);

        foreach (var key in keys) {
            player.Grant(key);
        }

        await hotel.LoginAsync(player);

        return player;
    }

    private static async Task<IReadOnlyList<CommandView>> AskAsync(FakeHotel hotel, FakePlayer player) =>
        (await hotel.RequestFromClientAsync(player, new CommandsRequest())).Commands;
}
