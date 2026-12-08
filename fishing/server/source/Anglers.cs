using Plus.Plugin;

namespace Fishing;

/// <summary>A player who holds the rod. The rod stays out while the avatar stands on the tile where the player cast.</summary>
public sealed class Angler
{
    public required RoomId Room { get; init; }
    public required Tile Tile { get; init; }
    public required string Water { get; init; }

    /// <summary>The effect that the avatar showed before the rod. It comes back when the rod goes away.</summary>
    public required int EffectBefore { get; init; }

    public AnglerPhase Phase { get; set; }
    public int Cast { get; set; }
    public Fish? Hooked { get; set; }
    public DateTimeOffset BiteAt { get; set; }
    public DateTimeOffset FightStart { get; set; }
    public FightView? Fight { get; set; }
}

/// <summary>
/// Casts, bites, fights and catches. The server decides the fish, the bite time and the rules of the fight; the client part only plays the fight.
/// It runs on the plugin's queue only.
/// </summary>
public sealed class Anglers(
    Waters waters,
    FishCatalog catalog,
    Bucket bucket,
    IRooms rooms,
    IPlayers players,
    IClientMessages client,
    ISettings<FishingSettings> settings,
    TimeProvider clock,
    IPluginLog log)
{
    /// <summary>A strike may come this much before the bite or after the strike time, for the time a message needs.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(400);

    /// <summary>A fight that the client part never ends is over after this time.</summary>
    public static readonly TimeSpan LongestFight = TimeSpan.FromMinutes(3);

    private readonly Dictionary<PlayerId, Angler> _anglers = [];
    private readonly Dictionary<PlayerId, (RoomId Room, bool Near)> _spots = [];
    private readonly Random _random = new();
    private int _casts;

    public Angler? Find(PlayerId playerId) => _anglers.GetValueOrDefault(playerId);

    public IEnumerable<(PlayerId Player, Angler Angler)> In(RoomId roomId) => _anglers.Where(pair => pair.Value.Room == roomId).Select(pair => (pair.Key, pair.Value));

    /// <summary>Fight values from the difficulty: a harder fish needs more time in the zone, gets away sooner and leaves a smaller zone.</summary>
    public static FightView FightFor(Fish fish, int cast, int seed)
    {
        var difficulty = Math.Clamp(fish.Difficulty, 1, 10);

        return new FightView(cast, fish.Rarity, fish.Shape, difficulty, seed, 3000 + difficulty * 600, 3200 - difficulty * 180, Math.Round(0.34 - difficulty * 0.02, 2), fish.Image);
    }

    public async ValueTask SteppedAsync(IPlayer player, RoomId roomId, Tile to)
    {
        if (Find(player.Id) is { } angler && (angler.Room != roomId || angler.Tile != to)) {
            await PutAwayAsync(player, angler);
        }

        var near = await waters.NearAsync(roomId, to) != null;

        if (_spots.TryGetValue(player.Id, out var spot) && spot == (roomId, near)) {
            return;
        }

        _spots[player.Id] = (roomId, near);
        await SendSpotAsync(player);
    }

    public async ValueTask<CastAnswer> CastAsync(IPlayer player)
    {
        if (player.RoomId is not { } roomId || await rooms.SnapshotAsync(roomId) is not { } room
                                             || room.Avatars.FirstOrDefault(avatar => avatar.PlayerId == player.Id) is not { } avatar) {
            return CastAnswer.Refused("not_in_room");
        }

        var angler = Find(player.Id);

        if (angler is { Phase: AnglerPhase.Waiting or AnglerPhase.Fighting }) {
            return CastAnswer.Refused("busy");
        }

        if (angler != null && (angler.Room != roomId || angler.Tile != avatar.Tile)) {
            await PutAwayAsync(player, angler);
            angler = null;
        }

        if (await waters.NearAsync(roomId, avatar.Tile) is not { } water) {
            return CastAnswer.Refused("not_near_water");
        }

        if (catalog.Pick(water.ItemName, _random) is not { } fish) {
            return CastAnswer.Refused("no_fish");
        }

        if (angler == null) {
            var rod = settings.Value.RodEffect;
            angler = new Angler { Room = roomId, Tile = avatar.Tile, Water = water.ItemName, EffectBefore = avatar.Effect == rod ? 0 : avatar.Effect };
            _anglers[player.Id] = angler;
            await ShowEffectAsync(player, rod);
        }

        var (shortest, longest) = BiteWait();
        var wait = TimeSpan.FromMilliseconds(_random.Next((int)shortest.TotalMilliseconds, (int)longest.TotalMilliseconds + 1));
        angler.Phase = AnglerPhase.Waiting;
        angler.Cast = ++_casts;
        angler.Hooked = fish;
        angler.BiteAt = clock.GetUtcNow() + wait;
        angler.Fight = null;
        _spots[player.Id] = (roomId, true);

        await SendSpotAsync(player);
        await TellRoomAsync(player.Id, angler, AnglerPhase.Waiting);

        return new CastAnswer(true, "", angler.Cast, (int)wait.TotalMilliseconds, (int)StrikeTime().TotalMilliseconds, water.Tile.X, water.Tile.Y);
    }

    public async ValueTask<StrikeAnswer> StrikeAsync(IPlayer player, int cast)
    {
        if (Find(player.Id) is not { Phase: AnglerPhase.Waiting, Hooked: { } fish } angler || angler.Cast != cast) {
            return StrikeAnswer.Refused("no_cast");
        }

        var now = clock.GetUtcNow();

        if (now < angler.BiteAt - Grace || now > angler.BiteAt + StrikeTime() + Grace) {
            await EndAsync(player.Id, angler, AnglerPhase.None);

            return StrikeAnswer.Refused(now < angler.BiteAt ? "too_early" : "too_late");
        }

        angler.Phase = AnglerPhase.Fighting;
        angler.FightStart = now;
        angler.Fight = FightFor(fish, cast, _random.Next(1, int.MaxValue));
        await TellRoomAsync(player.Id, angler, AnglerPhase.Fighting);

        return new StrikeAnswer(true, "", angler.Fight);
    }

    public async ValueTask<LandAnswer> LandAsync(IPlayer player, LandRequest request)
    {
        if (Find(player.Id) is not { Phase: AnglerPhase.Fighting, Hooked: { } fish, Fight: { } fight } angler || angler.Cast != request.Cast) {
            return LandAnswer.Refused("no_fight");
        }

        if (!request.Caught) {
            await EndAsync(player.Id, angler, AnglerPhase.Escaped);

            return new LandAnswer(true, "", LandAnswer.NoCatch);
        }

        var took = clock.GetUtcNow() - angler.FightStart;

        // The fish must have been in the zone for the whole fill time. A client part that lands sooner does not play the fight.
        if (took < TimeSpan.FromMilliseconds(fight.FillMs) - Grace || took > LongestFight) {
            log.Warning($"{player.Name} landed a fish after {took.TotalMilliseconds:0} ms. The fight needs at least {fight.FillMs} ms, so the fish got away.");
            await EndAsync(player.Id, angler, AnglerPhase.Escaped);

            return LandAnswer.Refused(took > LongestFight ? "too_late" : "too_fast");
        }

        var grams = WeightOf(fish);
        Clear(angler);
        CatchView caught;

        try {
            caught = await bucket.AddAsync(player, fish, grams);
        }
        catch {
            await TellRoomAsync(player.Id, angler, AnglerPhase.None);
            throw;
        }

        await TellRoomAsync(player.Id, angler, AnglerPhase.Caught, fish.Id, grams);

        return new LandAnswer(true, "", caught);
    }

    public async ValueTask ReelInAsync(IPlayer player)
    {
        if (Find(player.Id) is { Phase: AnglerPhase.Waiting } angler) {
            await EndAsync(player.Id, angler, AnglerPhase.None);
        }
    }

    /// <summary>Ends casts that the client part forgot: a bite that nobody struck, a fight that never ended.</summary>
    public async ValueTask SweepAsync()
    {
        var now = clock.GetUtcNow();

        foreach (var (playerId, angler) in _anglers.ToList()) {
            if (angler.Phase == AnglerPhase.Waiting && now > angler.BiteAt + StrikeTime() + Grace) {
                await EndAsync(playerId, angler, AnglerPhase.None);
            }
            else if (angler.Phase == AnglerPhase.Fighting && now > angler.FightStart + LongestFight) {
                await EndAsync(playerId, angler, AnglerPhase.Escaped);
            }
        }
    }

    /// <summary>The room took the effect away, so there is nothing to put back. The others stop seeing the float.</summary>
    public async ValueTask LeftAsync(PlayerId playerId)
    {
        _spots.Remove(playerId);

        if (_anglers.Remove(playerId, out var angler) && angler.Phase != AnglerPhase.None) {
            await TellRoomAsync(playerId, angler, AnglerPhase.None);
        }
    }

    /// <summary>The plugin stops: every rod goes away, so no avatar keeps the rod effect.</summary>
    public async ValueTask PutAllAwayAsync()
    {
        foreach (var (playerId, angler) in _anglers.ToList()) {
            _anglers.Remove(playerId);

            if (players.Online.FirstOrDefault(player => player.Id == playerId) is { } player && player.RoomId == angler.Room) {
                await ShowEffectAsync(player, angler.EffectBefore);
            }
        }
    }

    public async ValueTask SendSpotAsync(IPlayer player)
    {
        if (!client.IsReady(player)) {
            return;
        }

        var near = _spots.TryGetValue(player.Id, out var spot) && spot.Room == player.RoomId && spot.Near;
        await client.SendAsync(player, new SpotMessage(near, Find(player.Id) != null));
    }

    /// <summary>Shows a player who comes into a room what the players there do with their rods.</summary>
    public async ValueTask SendRoomAsync(IPlayer player, RoomId roomId)
    {
        if (!client.IsReady(player)) {
            return;
        }

        foreach (var (playerId, angler) in In(roomId).ToList()) {
            await client.SendAsync(player, new AnglerMessage(playerId, angler.Phase, 0, 0));
        }
    }

    private async ValueTask PutAwayAsync(IPlayer player, Angler angler)
    {
        _anglers.Remove(player.Id);

        if (angler.Phase != AnglerPhase.None) {
            await TellRoomAsync(player.Id, angler, AnglerPhase.None);
        }

        if (player.RoomId == angler.Room) {
            await ShowEffectAsync(player, angler.EffectBefore);
        }

        await SendSpotAsync(player);
    }

    private async ValueTask EndAsync(PlayerId playerId, Angler angler, AnglerPhase phase)
    {
        Clear(angler);
        await TellRoomAsync(playerId, angler, phase);
    }

    private static void Clear(Angler angler)
    {
        angler.Phase = AnglerPhase.None;
        angler.Hooked = null;
        angler.Fight = null;
    }

    private async ValueTask TellRoomAsync(PlayerId playerId, Angler angler, AnglerPhase phase, int fishId = 0, int grams = 0)
    {
        var message = new AnglerMessage(playerId, phase, fishId, grams);
        await Tell.EachAsync(players.Online.Where(player => player.RoomId == angler.Room && client.IsReady(player)), log, player => client.SendAsync(player, message));
    }

    private async ValueTask ShowEffectAsync(IPlayer player, int effect)
    {
        if (settings.Value.RodEffect <= 0) {
            return;
        }

        try {
            await players.Actions.ShowEffectAsync(player.Id, effect);
        }
        catch (PluginCallException e) {
            log.Debug($"The effect {effect} of {player.Name} did not change: {e.Message}");
        }
    }

    /// <summary>A heavy fish is rarer than a light one of the same kind.</summary>
    private int WeightOf(Fish fish)
    {
        var roll = _random.NextDouble();

        return fish.MinGrams + (int)Math.Round((fish.MaxGrams - fish.MinGrams) * roll * roll);
    }

    private (TimeSpan Shortest, TimeSpan Longest) BiteWait()
    {
        var value = settings.Value;
        var shortest = TimeSpan.FromSeconds(Math.Clamp(value.ShortestWaitSeconds, 1, 120));

        return (shortest, TimeSpan.FromSeconds(Math.Clamp(value.LongestWaitSeconds, shortest.TotalSeconds, 120)));
    }

    private TimeSpan StrikeTime() => TimeSpan.FromMilliseconds(Math.Clamp(settings.Value.StrikeMilliseconds, 500, 5000));
}

public sealed class AnglerEvents(Anglers anglers, Bucket bucket, FishCatalog catalog, IClientMessages client)
    : IEventHandler<PlayerStepped>, IEventHandler<PlayerEnteredRoom>, IEventHandler<PlayerLeftRoom>, IEventHandler<PlayerLoggedOut>, IEventHandler<ClientPartReady>
{
    public ValueTask HandleAsync(PlayerStepped e, EventContext context) => anglers.SteppedAsync(e.Player, e.RoomId, e.To);

    public async ValueTask HandleAsync(PlayerEnteredRoom e, EventContext context)
    {
        await anglers.LeftAsync(e.Player.Id);
        await anglers.SendSpotAsync(e.Player);
        await anglers.SendRoomAsync(e.Player, e.Room.Id);
    }

    public async ValueTask HandleAsync(PlayerLeftRoom e, EventContext context)
    {
        await anglers.LeftAsync(e.Player.Id);
        await anglers.SendSpotAsync(e.Player);
    }

    public ValueTask HandleAsync(PlayerLoggedOut e, EventContext context) => anglers.LeftAsync(e.Player.Id);

    public async ValueTask HandleAsync(ClientPartReady e, EventContext context)
    {
        await client.SendAsync(e.Player, catalog.Message);
        await client.SendAsync(e.Player, await bucket.MessageAsync(e.Player.Id));
        await anglers.SendSpotAsync(e.Player);

        if (e.Player.RoomId is { } roomId) {
            await anglers.SendRoomAsync(e.Player, roomId);
        }
    }
}

public sealed class AnglerRequests(Anglers anglers)
    : IRequestHandler<CastRequest, CastAnswer>, IRequestHandler<StrikeRequest, StrikeAnswer>, IRequestHandler<LandRequest, LandAnswer>, IMessageHandler<ReelMessage>
{
    public ValueTask<CastAnswer> HandleAsync(CastRequest request, MessageContext context) => anglers.CastAsync(context.Player);

    public ValueTask<StrikeAnswer> HandleAsync(StrikeRequest request, MessageContext context) => anglers.StrikeAsync(context.Player, request.Cast);

    public ValueTask<LandAnswer> HandleAsync(LandRequest request, MessageContext context) => anglers.LandAsync(context.Player, request);

    public ValueTask HandleAsync(ReelMessage message, MessageContext context) => anglers.ReelInAsync(context.Player);
}

[Schedule("00:00:02")]
public sealed class AnglerSweep(Anglers anglers) : IScheduledJob
{
    public ValueTask RunAsync(CancellationToken cancellation) => anglers.SweepAsync();
}
