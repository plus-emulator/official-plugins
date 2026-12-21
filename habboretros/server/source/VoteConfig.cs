using Plus.Plugin;

namespace HabboRetros;

/// <summary>A reward with the id of its row. The id is part of the once-only key of the reward.</summary>
public sealed record Reward(int Id, RewardLine Line);

/// <summary>The settings and rewards that the plugin works with, read from its tables.</summary>
public sealed record VoteConfig(
    Connection Connection,
    PopupMode Popup,
    int PopupDelaySeconds,
    OpenIn OpenIn,
    bool Toolbar,
    int GraceHours,
    bool BubbleAlert,
    string HotelName,
    IReadOnlyList<Reward> Rewards)
{
    public static readonly VoteConfig Empty = new(new("", "", "", ""), PopupMode.Never, 0, OpenIn.Window, true, 48, false, "", []);

    public IReadOnlyList<Reward> EveryVote => Rewards.Where(reward => reward.Line.Day == 0).ToList();

    public IReadOnlyList<MilestoneView> Milestones => Rewards
        .Where(reward => reward.Line.Day > 0)
        .GroupBy(reward => reward.Line.Day)
        .OrderBy(day => day.Key)
        .Select(day => new MilestoneView(day.Key, day.Select(reward => reward.Line).ToList()))
        .ToList();

    /// <summary>The streak bonus of a day. Each bonus reward follows its own repeat flag.</summary>
    public IReadOnlyList<Reward> BonusFor(int streakDay) => Rewards
        .Where(reward => reward.Line.Day > 0 && (streakDay == reward.Line.Day || (reward.Line.Repeat && streakDay % reward.Line.Day == 0)))
        .ToList();
}

/// <summary>Reads the config row and the reward rows. It makes them, with example rewards, at the first start.</summary>
public sealed class ConfigStore(IStorage storage, IFurniDirectory furni, IPluginLog log)
{
    public const int MostRewards = 30;

    /// <summary>HabboRetros allows the next vote after 24 hours, so a shorter streak time could never keep a streak.</summary>
    public const int ShortestGrace = 30;
    public const int LongestGrace = 72;

    private static readonly Dictionary<string, PopupMode> PopupNames = new()
    {
        ["every_login"] = PopupMode.EveryLogin, ["daily"] = PopupMode.Daily, ["never"] = PopupMode.Never,
    };

    private static readonly Dictionary<string, OpenIn> OpenNames = new() { ["window"] = OpenIn.Window, ["tab"] = OpenIn.Tab };

    private static readonly Dictionary<string, RewardKind> KindNames = new()
    {
        ["currency"] = RewardKind.Currency, ["furni"] = RewardKind.Furni, ["badge"] = RewardKind.Badge, ["effect"] = RewardKind.Effect,
    };

    public VoteConfig Current { get; private set; } = VoteConfig.Empty;

    public static string NameOf(PopupMode mode) => PopupNames.First(pair => pair.Value == mode).Key;

    public static string NameOf(OpenIn openIn) => OpenNames.First(pair => pair.Value == openIn).Key;

    public static string NameOf(RewardKind kind) => KindNames.First(pair => pair.Value == kind).Key;

    public async ValueTask<ConfigRow> RowAsync() => await storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId) ?? new ConfigRow();

    public async ValueTask LoadAsync()
    {
        var row = await storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId);

        if (row == null) {
            row = new ConfigRow();
            await storage.TransactionAsync(async tables =>
            {
                await tables.Table<ConfigRow>().UpsertAsync(row);

                foreach (var example in Examples()) {
                    await tables.Table<RewardRow>().UpsertAsync(example);
                }
            });
        }

        var rewards = new List<Reward>();

        foreach (var reward in await storage.Table<RewardRow>().RangeAsync(reward => reward.Id, int.MinValue, int.MaxValue, MostRewards)) {
            if (await LineOfAsync(reward) is { } line) {
                rewards.Add(new Reward(reward.Id, line));
            }
            else {
                log.Warning($"The reward row {reward.Id} is left out: its kind, day or values are not valid.");
            }
        }

        Current = new VoteConfig(
            new Connection(row.ApiBase.Trim(), row.Slug.Trim(), row.ApiKey.Trim(), row.Secret.Trim()),
            PopupNames.GetValueOrDefault(row.Popup.Trim().ToLowerInvariant(), PopupMode.Daily),
            Math.Clamp(row.PopupDelaySeconds, 0, 60),
            OpenNames.GetValueOrDefault(row.OpenIn.Trim().ToLowerInvariant(), OpenIn.Window),
            row.Toolbar,
            Math.Clamp(row.GraceHours, ShortestGrace, LongestGrace),
            row.BubbleAlert,
            row.HotelName,
            rewards);
    }

    /// <summary>Writes the settings and replaces every reward, all or nothing. Then reads them again.</summary>
    public async ValueTask SaveAsync(ConfigRow row, IReadOnlyList<RewardRow> rewards)
    {
        var table = storage.Table<RewardRow>();
        var old = await table.RangeAsync(reward => reward.Id, int.MinValue, int.MaxValue, 1000);

        await storage.TransactionAsync(async tables =>
        {
            await tables.Table<ConfigRow>().UpsertAsync(row);

            foreach (var reward in old) {
                await tables.Table<RewardRow>().DeleteAsync(reward.Id);
            }

            foreach (var reward in rewards) {
                await tables.Table<RewardRow>().UpsertAsync(reward);
            }
        });

        await LoadAsync();
    }

    public async ValueTask SetHotelNameAsync(string name)
    {
        var row = await RowAsync();

        if (row.HotelName != name) {
            row.HotelName = name;
            await storage.Table<ConfigRow>().UpsertAsync(row);
            Current = Current with { HotelName = name };
        }
    }

    /// <summary>The line of a reward row, with the furni data for its picture. Null when the row is not valid.</summary>
    public async ValueTask<RewardLine?> LineOfAsync(RewardRow row)
    {
        if (!KindNames.TryGetValue(row.Kind.Trim().ToLowerInvariant(), out var kind) || row.Day is < 0 or 1 or > 365) {
            return null;
        }

        var repeat = row.Day > 0 && row.Repeat;

        switch (kind) {
            case RewardKind.Currency when row.Currency >= -1 && row.Amount is > 0 and <= 1_000_000:
                return new RewardLine(row.Day, repeat, kind, row.Currency, row.Amount, 0, "", 0, false, "", 0, 0);
            case RewardKind.Furni when row.Amount is >= 1 and <= 100 && await furni.FindAsync(row.FurniId) is { } definition:
                return new RewardLine(row.Day, repeat, kind, 0, row.Amount, definition.Id, definition.ItemName, definition.ClientId, definition.Kind == FurniKind.Wall, "", 0, 0);
            case RewardKind.Badge when row.Badge.Trim() is { Length: >= 1 and <= 35 } badge:
                return new RewardLine(row.Day, repeat, kind, 0, 1, 0, "", 0, false, badge, 0, 0);
            case RewardKind.Effect when row.EffectId is >= 1 and <= 99_999 && row.EffectSeconds is >= 1 and <= 365 * 24 * 3600:
                return new RewardLine(row.Day, repeat, kind, 0, 1, 0, "", 0, false, "", row.EffectId, row.EffectSeconds);
            default:
                return null;
        }
    }

    private static IEnumerable<RewardRow> Examples() =>
    [
        new() { Id = 1, Day = 0, Kind = "currency", Currency = -1, Amount = 100 },
        new() { Id = 2, Day = 0, Kind = "currency", Currency = 0, Amount = 25 },
        new() { Id = 3, Day = 7, Repeat = true, Kind = "currency", Currency = 5, Amount = 5 },
    ];
}
