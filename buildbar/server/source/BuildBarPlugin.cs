using Plus.Plugin;

namespace BuildBar;

public sealed class BuildBarPlugin : PluginBase;

[Settings]
public sealed class BuildBarSettings
{
    /// <summary>How many build profiles a player may have, from 1 to 30.</summary>
    public int MostProfiles { get; set; } = 20;

    /// <summary>How many characters a profile name may have, from 1 to 50.</summary>
    public int LongestName { get; set; } = 25;
}

[Table("profiles")]
public sealed class ProfileRow
{
    [Key(0)]
    [Index]
    public PlayerId PlayerId { get; set; }

    [Key(1)]
    public int ProfileId { get; set; }

    [MaxLength(Profiles.LongestNameEver)]
    public string Name { get; set; } = "";
}

/// <summary>A filled slot of a profile. An empty slot has no row.</summary>
[Table("slots")]
public sealed class SlotRow
{
    [Key(0)]
    [Index]
    public PlayerId PlayerId { get; set; }

    [Key(1)]
    public int ProfileId { get; set; }

    [Key(2)]
    public int Slot { get; set; }

    public int OfferId { get; set; }

    public int TypeId { get; set; }

    public bool Wall { get; set; }

    [MaxLength(Profiles.LongestParam)]
    public string Param { get; set; } = "";

    public int Direction { get; set; }

    public int State { get; set; }
}

/// <summary>The profile that the bar of the player shows.</summary>
[PlayerData("active")]
public sealed class ActiveProfile
{
    public PlayerId PlayerId { get; set; }

    public int ProfileId { get; set; }
}
