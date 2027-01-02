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

    /// <summary>The part of <see cref="Characters"/> that went to Azure for hotel texts.</summary>
    public long TextCharacters { get; set; }
}

[Table("usage_day")]
public sealed class DayUsageRow
{
    /// <summary>The day in UTC, such as <c>2026-12-07</c>.</summary>
    [Key]
    [MaxLength(10)]
    public string Day { get; set; } = "";

    public long Characters { get; set; }

    /// <summary>The part of <see cref="Characters"/> that went to Azure for hotel texts.</summary>
    public long TextCharacters { get; set; }
}

[Table("texts")]
public sealed class TextRow
{
    /// <summary>The hotel language, the language of the translation and the hash of the hotel text, such as <c>en&gt;de:0123456789abcdef</c>.</summary>
    [Key]
    [MaxLength(2 * Config.LongestCode + 18)]
    public string Id { get; set; } = "";

    /// <summary>Empty when the hotel text has no translation that can be shown.</summary>
    [MaxLength(8000)]
    public string Text { get; set; } = "";
}
