using System.Text.Json;
using Plus.Plugin;

namespace Fishing;

public enum Rarity
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary,
}

public enum FishShape
{
    Slim,
    Round,
    Long,
    Eel,
    Flat,
}

public enum FishPattern
{
    Plain,
    Stripes,
    Spots,
    Scales,
    Glow,
}

/// <summary>A kind of fish. The owner adds, changes and switches off fish in this table.</summary>
[Table("fish")]
public sealed class Fish
{
    [Key]
    public int Id { get; set; }

    [MaxLength(48)]
    public string Name { get; set; } = "";

    public Rarity Rarity { get; set; }

    /// <summary>How often the fish bites, against the chance of the other fish in the same water.</summary>
    public int Chance { get; set; }

    public int MinGrams { get; set; }
    public int MaxGrams { get; set; }

    /// <summary>The price of one fish. 0 or less: the fish cannot be sold.</summary>
    public int Price { get; set; }

    public int Currency { get; set; }

    /// <summary>1 (easy) to 10 (hard).</summary>
    public int Difficulty { get; set; }

    public FishShape Shape { get; set; }
    public FishPattern Pattern { get; set; }

    [MaxLength(64)]
    public string Colors { get; set; } = "";

    [MaxLength(255)]
    public string Image { get; set; } = "";

    /// <summary>The item names of the water furni where the fish lives, split by commas. Empty: every deep water.</summary>
    [MaxLength(255)]
    public string Waters { get; set; } = "";

    public bool Enabled { get; set; } = true;

    public bool LivesIn(string water) =>
        Waters.Length == 0 || Waters.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Contains(water, StringComparer.OrdinalIgnoreCase);
}

/// <summary>The fish of one player of one kind. A row is stored at once, so a catch or a sale is never lost in a crash.</summary>
[Table("catches")]
public sealed class Catch
{
    [Key(0)]
    [Index]
    public PlayerId PlayerId { get; set; }

    [Key(1)]
    public int FishId { get; set; }

    /// <summary>The fish that the player has now.</summary>
    public int Count { get; set; }

    public int BestGrams { get; set; }

    /// <summary>All fish of this kind that the player ever caught.</summary>
    public long Caught { get; set; }

    /// <summary>All fish of this kind that the player sold. It also names the next sale, so a sale is paid once.</summary>
    public long Sold { get; set; }

    /// <summary>The fish of a sale that started and did not end. The next sale ends it first.</summary>
    public int Selling { get; set; }

    public DateTime FirstCaughtAt { get; set; }
}

/// <summary>The fish of the hotel. It runs on the plugin's queue only.</summary>
public sealed class FishCatalog(IStorage storage, IPluginLog log)
{
    public const int MostFish = 500;

    private readonly HashSet<string> _warned = [];

    public IReadOnlyList<Fish> All { get; private set; } = [];

    public FishList Message { get; private set; } = new([]);

    public Fish? Find(int id) => All.FirstOrDefault(fish => fish.Id == id);

    /// <summary>Picks the fish that bites in this water, by the chance of each fish. Null when no fish lives there.</summary>
    public Fish? Pick(string water, Random random)
    {
        var fish = All.Where(fish => fish.Enabled && fish.Chance > 0 && fish.LivesIn(water)).ToList();
        var total = fish.Sum(one => (long)one.Chance);

        if (total == 0) {
            return null;
        }

        var roll = random.NextInt64(total);

        foreach (var one in fish) {
            roll -= one.Chance;

            if (roll < 0) {
                return one;
            }
        }

        return fish[^1];
    }

    /// <summary>Reads the fish again. True when the client parts must get the new list.</summary>
    public async ValueTask<bool> LoadAsync()
    {
        var rows = await storage.Table<Fish>().RangeAsync(fish => fish.Id, 1, int.MaxValue, MostFish);

        if (rows.Count == MostFish) {
            WarnOnce($"The plugin reads at most {MostFish} fish. The table may have more.");
        }

        var fish = new List<Fish>();

        foreach (var row in rows) {
            if (Problem(row) is { } problem) {
                WarnOnce($"The fish {row.Id} ({row.Name}) is left out: {problem}.");
            }
            else {
                fish.Add(row);
            }
        }

        var message = new FishList(fish.Select(View).ToList());
        var changed = JsonSerializer.Serialize(message) != JsonSerializer.Serialize(Message);
        (All, Message) = (fish, message);

        return changed;
    }

    private static FishView View(Fish fish) => new(fish.Id, fish.Name, fish.Rarity, fish.Shape, fish.Pattern, fish.Colors, fish.Image, fish.MinGrams, fish.MaxGrams,
        Math.Clamp(fish.Difficulty, 1, 10), new Price(fish.Currency, Math.Max(0, fish.Price)), fish.Enabled);

    private static string? Problem(Fish fish) => fish switch
    {
        _ when string.IsNullOrWhiteSpace(fish.Name) => "the name is empty",
        _ when fish.MinGrams < 1 || fish.MaxGrams < fish.MinGrams => "the weight needs MinGrams of 1 or more and MaxGrams of at least MinGrams",
        _ when !Enum.IsDefined(fish.Rarity) => "the rarity is not 0 to 4",
        _ when !Enum.IsDefined(fish.Shape) => "the shape is not 0 to 4",
        _ when !Enum.IsDefined(fish.Pattern) => "the pattern is not 0 to 4",
        _ => null,
    };

    /// <summary>The fish are read once a minute, so the same problem is written to the log only once.</summary>
    private void WarnOnce(string warning)
    {
        if (_warned.Add(warning)) {
            log.Warning(warning);
        }
    }
}

/// <summary>Reads the fish again once a minute and sends a changed list to the players.</summary>
[Schedule("00:01:00")]
public sealed class FishReload(FishCatalog catalog, IPlayers players, IClientMessages client, IPluginLog log) : IScheduledJob
{
    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        if (await catalog.LoadAsync()) {
            await Tell.EachAsync(players.Online.Where(client.IsReady), log, player => client.SendAsync(player, catalog.Message));
        }
    }
}

/// <summary>The fish that a new hotel starts with.</summary>
public sealed class ExampleFish(IStorage storage, ISettings<FishingSettings> settings, IPluginLog log)
{
    private const int Credits = -1;
    private const int Duckets = 0;
    private const int Diamonds = 5;

    public static readonly IReadOnlyList<Fish> All =
    [
        Make(1, "Pebble Minnow", Rarity.Common, 400, 20, 90, 2, Credits, 1, FishShape.Slim, FishPattern.Plain, "#9fb4c2,#6f8796,#e6eef2"),
        Make(2, "Reed Perch", Rarity.Common, 380, 150, 600, 3, Credits, 2, FishShape.Round, FishPattern.Stripes, "#b9c65a,#d0682e,#f2efc8"),
        Make(3, "Mud Carp", Rarity.Common, 340, 800, 3200, 4, Credits, 2, FishShape.Round, FishPattern.Scales, "#9a7b4f,#6b5233,#e3cfa5"),
        Make(4, "Silver Sprat", Rarity.Common, 360, 30, 140, 2, Credits, 1, FishShape.Slim, FishPattern.Scales, "#c9d6e3,#8fa3b8,#f4f8fb"),
        Make(5, "Copper Trout", Rarity.Uncommon, 170, 400, 1800, 6, Duckets, 4, FishShape.Slim, FishPattern.Spots, "#c77a3c,#8e4d22,#f6d9b8"),
        Make(6, "Bubble Puffer", Rarity.Uncommon, 150, 200, 900, 8, Duckets, 4, FishShape.Round, FishPattern.Spots, "#f2c94c,#d98e1f,#fff3c4"),
        Make(7, "Lantern Gudgeon", Rarity.Uncommon, 140, 60, 260, 9, Duckets, 5, FishShape.Slim, FishPattern.Glow, "#3f6f8f,#2a4a60,#bfe7ff"),
        Make(8, "Midnight Eel", Rarity.Rare, 70, 900, 4200, 18, Credits, 6, FishShape.Eel, FishPattern.Plain, "#2c2f5a,#1a1c38,#6f74b8"),
        Make(9, "Glass Pike", Rarity.Rare, 60, 1500, 6800, 22, Credits, 7, FishShape.Long, FishPattern.Stripes, "#8fd3c9,#4a9c92,#e8fbf8"),
        Make(10, "Coral Snapper", Rarity.Rare, 65, 700, 3100, 20, Credits, 6, FishShape.Round, FishPattern.Stripes, "#ef6f6c,#b8403e,#ffd9cf"),
        Make(11, "Thunderfin Ray", Rarity.Epic, 22, 4000, 15000, 2, Diamonds, 8, FishShape.Flat, FishPattern.Spots, "#4b5d7a,#f4d35e,#cfd8e6"),
        Make(12, "Ghost Koi", Rarity.Epic, 18, 1200, 5200, 3, Diamonds, 8, FishShape.Round, FishPattern.Glow, "#eef3ff,#c7d2f0,#ffffff"),
        Make(13, "Moonscale Koi", Rarity.Legendary, 5, 3000, 9000, 6, Diamonds, 9, FishShape.Round, FishPattern.Scales, "#cfd9ff,#8a7cf0,#fff6d6"),
        Make(14, "Crowned Leviathan", Rarity.Legendary, 3, 20000, 64000, 10, Diamonds, 10, FishShape.Eel, FishPattern.Glow, "#1f6f78,#f4b942,#9ff0e6"),
    ];

    /// <summary>Adds the example fish when the table has no fish at all and the owner did not switch this off.</summary>
    public async ValueTask FillWhenEmptyAsync()
    {
        if (!settings.Value.ExampleFish || await storage.Table<Fish>().CountAsync() > 0) {
            return;
        }

        foreach (var fish in All) {
            await storage.Table<Fish>().UpsertAsync(fish);
        }

        log.Info($"Added {All.Count} example fish.");
    }

    private static Fish Make(int id, string name, Rarity rarity, int chance, int minGrams, int maxGrams, int price, int currency, int difficulty, FishShape shape, FishPattern pattern,
        string colors) => new()
    {
        Id = id,
        Name = name,
        Rarity = rarity,
        Chance = chance,
        MinGrams = minGrams,
        MaxGrams = maxGrams,
        Price = price,
        Currency = currency,
        Difficulty = difficulty,
        Shape = shape,
        Pattern = pattern,
        Colors = colors,
    };
}
