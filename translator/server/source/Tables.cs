using Plus.Plugin;

namespace Translator;

[PlayerData("choice")]
public sealed class Choice
{
    public PlayerId PlayerId { get; set; }

    /// <summary>Empty means the hotel language.</summary>
    [MaxLength(16)]
    public string Language { get; set; } = "";

    public bool Chat { get; set; } = true;
}

[Table("usage")]
public sealed class UsageRow
{
    /// <summary>The month in UTC, such as <c>2026-12</c>.</summary>
    [Key]
    [MaxLength(7)]
    public string Month { get; set; } = "";

    public long Characters { get; set; }
    public long Calls { get; set; }
}

[Table("usage_day")]
public sealed class DayUsageRow
{
    /// <summary>The day in UTC, such as <c>2026-12-07</c>.</summary>
    [Key]
    [MaxLength(10)]
    public string Day { get; set; } = "";

    public long Characters { get; set; }
}
