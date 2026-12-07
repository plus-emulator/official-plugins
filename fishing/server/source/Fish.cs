using System.Text.Json;
using System.Text.Json.Serialization;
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

    private const int LargestMessage = 56 * 1024;

    /// <summary>The message to the client part writes enums as names.</summary>
    private static readonly JsonSerializerOptions ClientSize = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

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

        var views = fish.Select(View).ToList();
        var fits = Fitting(views);

        if (fits < views.Count) {
            WarnOnce($"Only {fits} of the {views.Count} fish fit in the message to the client parts. The fish after {views[fits - 1].Name} are left out.");
            fish.RemoveRange(fits, fish.Count - fits);
            views.RemoveRange(fits, views.Count - fits);
        }

        var message = new FishList(views);
        var changed = JsonSerializer.Serialize(message) != JsonSerializer.Serialize(Message);
        (All, Message) = (fish, message);

        return changed;
    }

    /// <summary>How many fish, from the first, fit in one message to the client part. It has at most 64 KB; some is kept free.</summary>
    private static int Fitting(IReadOnlyList<FishView> views)
    {
        var size = 32;

        for (var i = 0; i < views.Count; i++) {
            size += JsonSerializer.SerializeToUtf8Bytes(views[i], ClientSize).Length + 1;

            if (size > LargestMessage) {
                return i;
            }
        }

        return views.Count;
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
        Make(1, "Sardine", Rarity.Common, 400, 20, 90, 2, Credits, 1, FishShape.Slim, FishPattern.Plain, "#7d9cb0,#4f6b7c,#dfe8ee", "petfood2"),
        Make(2, "Shrimp", Rarity.Common, 380, 10, 60, 2, Credits, 1, FishShape.Slim, FishPattern.Stripes, "#f08a5d,#c4542f,#ffd8c2", "petfood24"),
        Make(3, "Red Tuna", Rarity.Common, 340, 800, 3200, 4, Credits, 2, FishShape.Round, FishPattern.Plain, "#d9473f,#9c2a25,#f6c4b8", "petfood21"),
        Make(4, "Salmon", Rarity.Common, 360, 600, 2400, 3, Credits, 2, FishShape.Slim, FishPattern.Spots, "#9aa7ad,#5f6c73,#f2a48a", "petfood9"),
        Make(5, "Crab", Rarity.Uncommon, 170, 300, 1400, 6, Duckets, 4, FishShape.Flat, FishPattern.Plain, "#d4602c,#9a3d17,#f6c39b", "lc_crab2"),
        Make(6, "Clownfish", Rarity.Uncommon, 150, 60, 250, 8, Duckets, 4, FishShape.Round, FishPattern.Stripes, "#f36c21,#ffffff,#ffb37a", "coralking_c18_clownfish"),
        Make(7, "Tropical Fish", Rarity.Uncommon, 140, 150, 700, 9, Duckets, 5, FishShape.Flat, FishPattern.Stripes, "#f2a12e,#8cc63f,#ffe07a", "coralking_c18_tropicalfish"),
        Make(8, "Angelfish", Rarity.Rare, 70, 200, 900, 18, Credits, 6, FishShape.Flat, FishPattern.Stripes, "#2e6fd8,#f6d32b,#8fd0ff", "coralking_c18_angelfish"),
        Make(9, "Catfish", Rarity.Rare, 60, 1500, 6800, 22, Credits, 7, FishShape.Long, FishPattern.Stripes, "#d98a3a,#9c5a1f,#f6e3c4", "coralking_c18_catfish"),
        Make(10, "Squid", Rarity.Rare, 65, 700, 3100, 20, Credits, 6, FishShape.Round, FishPattern.Spots, "#e39b3b,#a8661c,#f8d9a0", "easter_r16_squid"),
        Make(11, "Sea Turtle", Rarity.Epic, 22, 30000, 160000, 2, Diamonds, 8, FishShape.Flat, FishPattern.Scales, "#6f8f2e,#4a6420,#d8c27a", "fish/sea-turtle.png"),
        Make(12, "Golden Fish", Rarity.Epic, 18, 1200, 5200, 3, Diamonds, 8, FishShape.Round, FishPattern.Glow, "#f2b632,#c47f12,#ffe9a8", "coralking_c18_goldenfish"),
        Make(13, "Great White Shark", Rarity.Legendary, 5, 300000, 1100000, 6, Diamonds, 9, FishShape.Long, FishPattern.Plain, "#5c6470,#3a4049,#e8ecef", "js_r16_shark"),
        Make(14, "Kraken", Rarity.Legendary, 3, 500000, 2000000, 10, Diamonds, 10, FishShape.Eel, FishPattern.Glow, "#8a3fc7,#5a2390,#c9a2f0", "pirate_kraken"),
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
        string colors, string image) => new()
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
        Image = image,
    };
}
