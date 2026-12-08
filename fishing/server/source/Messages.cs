using Plus.Plugin;

namespace Fishing;

/// <param name="Currency">The currency type: -1 credits, 0 duckets, 5 diamonds, or any other activity point type of the hotel.</param>
public sealed record Price(int Currency, int Amount);

/// <param name="Colors">Three colours for the picture of the client part: body, fins and belly, such as <c>#5b8fd6,#2d5a99,#dcecff</c>.</param>
/// <param name="Image">The address of a picture that the client part shows instead of its own drawing. Empty for the drawing.</param>
/// <param name="Catchable">False when the owner switched the fish off. Players keep and sell the fish they have.</param>
public sealed record FishView(
    int Id,
    string Name,
    Rarity Rarity,
    FishShape Shape,
    FishPattern Pattern,
    string Colors,
    string Image,
    int MinGrams,
    int MaxGrams,
    int Difficulty,
    Price Price,
    bool Catchable);

/// <summary>All fish of the hotel. The client part shows the fish that the player has not caught yet as shadows.</summary>
[Message("fishing.fish")]
public sealed record FishList(IReadOnlyList<FishView> Fish);

/// <param name="Caught">How many of this fish the player has caught in total, also the sold ones.</param>
public sealed record BucketRow(int FishId, int Count, int BestGrams, long Caught);

/// <summary>The fish that the player has.</summary>
[Message("fishing.bucket")]
public sealed record BucketMessage(IReadOnlyList<BucketRow> Rows);

/// <param name="Near">The avatar of the player stands next to deep water.</param>
/// <param name="RodOut">The avatar holds the fishing rod.</param>
[Message("fishing.spot")]
public sealed record SpotMessage(bool Near, bool RodOut);

public enum AnglerPhase
{
    /// <summary>The line is out of the water.</summary>
    None,
    Waiting,
    Fighting,
    Caught,
    Escaped,
}

/// <summary>What a player in the room does with their rod. Every client part in the room shows it above the avatar of that player.</summary>
/// <param name="FishId">The landed fish, for <see cref="AnglerPhase.Caught"/>. Else 0.</param>
[Message("fishing.angler")]
public sealed record AnglerMessage(PlayerId Player, AnglerPhase Phase, int FishId, int Grams);

[Message("fishing.cast")]
public sealed record CastRequest : IRequest<CastAnswer>;

/// <param name="Error">A short code such as <c>not_near_water</c>. The client part turns it into a text.</param>
/// <param name="Cast">The number of this cast. The next requests name it.</param>
/// <param name="BiteInMs">When the fish bites, counted from the answer.</param>
/// <param name="StrikeMs">How long the player has to strike after the bite.</param>
/// <param name="WaterX">The water tile closest to the avatar. The client part turns the avatar to it.</param>
public sealed record CastAnswer(bool Ok, string Error, int Cast, int BiteInMs, int StrikeMs, int WaterX, int WaterY)
{
    public static CastAnswer Refused(string error) => new(false, error, 0, 0, 0, 0, 0);
}

[Message("fishing.strike")]
public sealed record StrikeRequest(int Cast) : IRequest<StrikeAnswer>;

/// <summary>The fight with the hooked fish. The client part runs it. The name of the fish stays secret until it is landed; the picture shows only as a shadow in the water.</summary>
/// <param name="Seed">Starts the swim pattern of the fish, so the same fight never comes twice.</param>
/// <param name="FillMs">How long the fish must stay in the zone, all together, to be landed.</param>
/// <param name="EscapeMs">How long the fish may be out of the zone, all together, before it gets away. Time in the zone wins some of it back.</param>
/// <param name="Zone">The width of the zone, as a part of the water from 0 to 1.</param>
public sealed record FightView(int Cast, Rarity Rarity, FishShape Shape, int Difficulty, int Seed, int FillMs, int EscapeMs, double Zone, string Image);

public sealed record StrikeAnswer(bool Ok, string Error, FightView Fight)
{
    public static StrikeAnswer Refused(string error) => new(false, error, new FightView(0, Rarity.Common, FishShape.Slim, 0, 0, 0, 0, 0, ""));
}

[Message("fishing.land")]
public sealed record LandRequest(int Cast, bool Caught) : IRequest<LandAnswer>;

/// <param name="NewSpecies">The first fish of this kind for the player.</param>
/// <param name="Record">Heavier than every fish of this kind that the player caught before.</param>
public sealed record CatchView(int FishId, int Grams, bool NewSpecies, bool Record);

public sealed record LandAnswer(bool Ok, string Error, CatchView Catch)
{
    public static readonly CatchView NoCatch = new(0, 0, false, false);

    public static LandAnswer Refused(string error) => new(false, error, NoCatch);
}

/// <summary>The player takes the line out of the water before a fish bites.</summary>
[Message("fishing.reel")]
public sealed record ReelMessage;

/// <param name="FishId">The fish to sell, all of that kind. 0 sells every fish that has a price.</param>
[Message("fishing.sell")]
public sealed record SellRequest(int FishId) : IRequest<SellAnswer>;

/// <param name="Sold">How many fish were sold.</param>
/// <param name="Paid">What the player got, one line per currency.</param>
public sealed record SellAnswer(bool Ok, string Error, int Sold, IReadOnlyList<Price> Paid);
