using Plus.Plugin;

namespace FriendCategoryPlugin;

public sealed class FriendCategoriesPlugin : PluginBase;

[Settings]
public sealed class CategorySettings
{
    /// <summary>How many categories a player may have, from 1 to 100.</summary>
    public int MostCategories { get; set; } = 20;

    /// <summary>How many characters a category name may have, from 1 to 50.</summary>
    public int LongestName { get; set; } = 25;
}

[Table("categories")]
public sealed class Category
{
    [Key(0)]
    [Index]
    public PlayerId PlayerId { get; set; }

    [Key(1)]
    public int CategoryId { get; set; }

    [MaxLength(FriendCategories.LongestName)]
    public string Name { get; set; } = "";
}

/// <summary>A friend in a category. A friend without a row is in no category.</summary>
[Table("friends")]
public sealed class Placement
{
    [Key(0)]
    [Index]
    public PlayerId PlayerId { get; set; }

    [Key(1)]
    public PlayerId FriendId { get; set; }

    public int CategoryId { get; set; }
}
