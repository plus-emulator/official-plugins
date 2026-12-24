using Plus.Plugin;

namespace HabboRetros;

/// <summary>The settings of the owner, in one row with the id 1. Texts instead of numbers, so an owner can edit the row in a database tool.</summary>
[Table("config")]
public sealed class ConfigRow
{
    public const int OnlyId = 1;

    [Key]
    public int Id { get; set; } = OnlyId;

    [MaxLength(64)]
    public string Slug { get; set; } = "";

    [MaxLength(200)]
    public string ApiKey { get; set; } = "";

    [MaxLength(200)]
    public string Secret { get; set; } = "";

    /// <summary>The address of HabboRetros. Not in the setup window.</summary>
    [MaxLength(200)]
    public string ApiBase { get; set; } = "https://habboretros.com";

    /// <summary><c>every_login</c>, <c>daily</c> or <c>never</c>.</summary>
    [MaxLength(16)]
    public string Popup { get; set; } = "daily";

    public int PopupDelaySeconds { get; set; } = 3;

    /// <summary><c>window</c> or <c>tab</c>.</summary>
    [MaxLength(16)]
    public string OpenIn { get; set; } = "window";

    public bool Toolbar { get; set; } = true;

    public int GraceHours { get; set; } = 48;

    public bool BubbleAlert { get; set; } = true;

    /// <summary>The name of the hotel on HabboRetros. The plugin fills it when the owner tests the connection.</summary>
    [MaxLength(100)]
    public string HotelName { get; set; } = "";
}

/// <summary>One reward. <c>Day</c> 0 is a reward of every vote, 2 to 365 a streak bonus.</summary>
[Table("rewards")]
public sealed class RewardRow
{
    [Key]
    public int Id { get; set; }

    public int Day { get; set; }

    public bool Repeat { get; set; }

    /// <summary><c>currency</c>, <c>furni</c>, <c>badge</c> or <c>effect</c>.</summary>
    [MaxLength(16)]
    public string Kind { get; set; } = "";

    public int Currency { get; set; }

    public int Amount { get; set; }

    public int FurniId { get; set; }

    [MaxLength(35)]
    public string Badge { get; set; } = "";

    public int EffectId { get; set; }

    public int EffectSeconds { get; set; }
}

/// <summary>One vote of HabboRetros that a player brought in. The key keeps a vote from paying twice.</summary>
[Table("votes")]
public sealed class VoteRow
{
    /// <summary>A vote whose token was used before it reached this plugin. It ends "Collect reward", and the check at the next login may still pay it.</summary>
    public const string Used = "used";

    /// <summary>A vote of "Send a test vote". It paid its rewards, but it is not part of the streak.</summary>
    public const string Test = "test";

    [Key]
    [MaxLength(64)]
    public string VoteId { get; set; } = "";

    [Index]
    public PlayerId PlayerId { get; set; }

    [MaxLength(64)]
    public string Username { get; set; } = "";

    public DateTime VotedAt { get; set; }

    /// <summary><c>counted</c>, <c>pending</c>, <c>rejected</c>, <see cref="Used"/> or <see cref="Test"/>.</summary>
    [MaxLength(16)]
    public string Status { get; set; } = "";

    public int StreakDay { get; set; }

    public bool Rewarded { get; set; }
}

[Table("players")]
public sealed class PlayerRow
{
    [Key]
    public PlayerId PlayerId { get; set; }

    public int Streak { get; set; }

    public int BestStreak { get; set; }

    public int TotalVotes { get; set; }

    /// <summary>The last counted vote.</summary>
    public DateTime LastVoteAt { get; set; }

    public DateTime NextVoteAt { get; set; }

    /// <summary>The day of the last popup, as <c>yyyy-MM-dd</c> in UTC.</summary>
    [MaxLength(10)]
    public string LastPopupDay { get; set; } = "";
}

/// <summary>
/// One reward that a counted vote owes. It keeps the reward as it was at the vote, so a later change of the rewards
/// does not change it, and its once-only key, so a second try never pays twice.
/// </summary>
[Table("grants")]
public sealed class GrantRow
{
    public const string Due = "due";
    public const string Done = "done";

    /// <summary>A reward that the hotel refused, or an effect whose call had no sure result. The plugin never gives it again by itself.</summary>
    public const string Failed = "failed";

    /// <summary>A reward whose once-only key was used, without proof that the player got it. The plugin never gives it again by itself.</summary>
    public const string Unsure = "unsure";

    [Key(0)]
    [MaxLength(64)]
    public string VoteId { get; set; } = "";

    [Key(1)]
    public int Line { get; set; }

    [Index]
    public PlayerId PlayerId { get; set; }

    /// <summary>The player while the row is <see cref="Due"/>, else empty. The login finds the owed rewards of a player by it.</summary>
    [Index]
    public PlayerId DuePlayer { get; set; }

    public bool Bonus { get; set; }

    /// <summary><c>currency</c>, <c>furni</c>, <c>badge</c> or <c>effect</c>.</summary>
    [MaxLength(16)]
    public string Kind { get; set; } = "";

    public int Currency { get; set; }

    public int Amount { get; set; }

    public int FurniId { get; set; }

    [MaxLength(35)]
    public string Badge { get; set; } = "";

    public int EffectId { get; set; }

    public int EffectSeconds { get; set; }

    /// <summary>The once-only key of the emulator. Empty for an effect.</summary>
    [Index]
    [MaxLength(120)]
    public string OnceKey { get; set; } = "";

    /// <summary>
    /// An effect that the plugin did not try to give yet. It becomes false before the call, because an effect has no once-only key.
    /// A row from before this column says false, so its effect goes to staff.
    /// </summary>
    public bool Untried { get; set; }

    /// <summary><see cref="Due"/>, <see cref="Done"/>, <see cref="Failed"/> or <see cref="Unsure"/>.</summary>
    [Index]
    [MaxLength(16)]
    public string State { get; set; } = Due;
}

/// <summary>
/// A vote token whose check with HabboRetros started. A check without a sure answer stays for staff, because HabboRetros may have
/// used the token. Then only a saved vote, or an answer that proves that nothing is owed, removes it.
/// </summary>
[Table("attempts")]
public sealed class AttemptRow
{
    public const string Open = "open";
    public const string Review = "review";

    /// <summary>The SHA-256 of the token, so the table never holds a token that still works.</summary>
    [Key]
    [MaxLength(64)]
    public string TokenHash { get; set; } = "";

    /// <summary>The player who cast the vote, when HabboRetros named that player. Else the player who brought the token.</summary>
    public PlayerId PlayerId { get; set; }

    [MaxLength(64)]
    public string Username { get; set; } = "";

    public DateTime At { get; set; }

    /// <summary><see cref="Open"/> or <see cref="Review"/>.</summary>
    [Index]
    [MaxLength(16)]
    public string State { get; set; } = Open;
}
