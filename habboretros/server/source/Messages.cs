using Plus.Plugin;

namespace HabboRetros;

public enum RewardKind
{
    Currency,
    Furni,
    Badge,
    Effect,
}

public enum PopupMode
{
    EveryLogin,
    Daily,
    Never,
}

public enum OpenIn
{
    Window,
    Tab,
}

/// <summary>One reward. <c>Day</c> 0 is a reward of every vote, a higher day is a streak bonus.</summary>
/// <param name="Repeat">The bonus comes again on every multiple of its day.</param>
/// <param name="Currency">The currency type of a currency reward: -1 credits, 0 duckets, 5 diamonds, or any other activity point type.</param>
/// <param name="FurniId">The furniture definition id of a furni reward.</param>
/// <param name="FurniName">The item name of the furni. The setup window may send it instead of <c>FurniId</c>.</param>
/// <param name="FurniClientId">The id of the furni in the furni data of the client, for its picture.</param>
/// <param name="EffectSeconds">How long an effect reward lasts.</param>
public sealed record RewardLine(
    int Day,
    bool Repeat,
    RewardKind Kind,
    int Currency,
    int Amount,
    int FurniId,
    string FurniName,
    int FurniClientId,
    bool WallFurni,
    string Badge,
    int EffectId,
    int EffectSeconds);

/// <summary>The streak bonus rewards of one day. Each reward says itself whether it repeats.</summary>
public sealed record MilestoneView(int Day, IReadOnlyList<RewardLine> Rewards);

/// <summary>What the client part needs to show the vote window, the toolbar icon and the popup.</summary>
/// <param name="CanVote">The player can vote now.</param>
/// <param name="NextVoteAt">When the player can vote again, when <c>CanVote</c> is false.</param>
/// <param name="Streak">The streak that is alive now. 0 when the player has no streak or it ended.</param>
/// <param name="NextDay">The streak day that the next counted vote gives.</param>
/// <param name="Today">The rewards of every vote.</param>
/// <param name="Popup">The client part opens the window after <c>PopupDelaySeconds</c>.</param>
/// <param name="HotelName">The name of the hotel on HabboRetros. Empty until the owner saved a working connection.</param>
/// <param name="Collect">The player voted, but the reward of that vote never came. Voting again gives a new token for the same vote.</param>
/// <param name="Session">The id of this login. A new id means a new session, so the client part forgets "Don't remind me this session".</param>
[Message("habboretros.state")]
public sealed record StateMessage(
    bool Configured,
    bool CanVote,
    DateTime NextVoteAt,
    int Streak,
    int BestStreak,
    int NextDay,
    IReadOnlyList<RewardLine> Today,
    IReadOnlyList<MilestoneView> Milestones,
    bool Popup,
    int PopupDelaySeconds,
    OpenIn OpenIn,
    bool Toolbar,
    string HotelName,
    bool Collect,
    string Session);

public enum WindowView
{
    Vote,
    Setup,
}

/// <summary>Opens the window of the client part, after a chat command.</summary>
[Message("habboretros.open")]
public sealed record OpenMessage(WindowView View);

/// <summary>The player does not want reminders until the next login.</summary>
[Message("habboretros.snooze")]
public sealed record SnoozeMessage;

/// <summary>Asks for a fresh vote link. The link holds a signed user that is valid for 10 minutes.</summary>
[Message("habboretros.link")]
public sealed record LinkRequest : IRequest<LinkAnswer>;

/// <param name="Error">A short code such as <c>not_configured</c>. Empty when <c>Ok</c>.</param>
public sealed record LinkAnswer(bool Ok, string Error, string Url);

/// <summary>A vote token from the vote page. The result comes back as <see cref="VerifyAnswer"/>.</summary>
[Message("habboretros.verify")]
public sealed record VerifyMessage(string Token);

public enum VoteOutcome
{
    Granted,
    Pending,
    Rejected,
    AlreadyUsed,
    SharedConnection,

    /// <summary>The vote came back without a player. The signing secret, the slug or the server clock is wrong.</summary>
    SetupNeedsCheck,

    /// <summary>HabboRetros may have used the token, but the hotel has no sure answer. Staff checks the vote.</summary>
    StaffCheck,
    AlreadyRewarded,
    Expired,
    Invalid,
    WrongServer,
    NotConfigured,
    Unreachable,
    RateLimited,
    SlowDown,
}

/// <param name="Token">The token that was checked, so the client part knows which check ended.</param>
/// <param name="Rewards">The rewards of every vote that the player got.</param>
/// <param name="Bonus">The streak bonus that the player got. Empty on a day without a bonus.</param>
/// <param name="Streak">The streak day of this vote. 0 for a test vote.</param>
/// <param name="Test">The vote comes from "Send a test vote" on HabboRetros. It never changes the streak or the next vote time.</param>
[Message("habboretros.verified")]
public sealed record VerifyAnswer(
    string Token,
    VoteOutcome Outcome,
    IReadOnlyList<RewardLine> Rewards,
    IReadOnlyList<RewardLine> Bonus,
    int Streak,
    DateTime NextVoteAt,
    bool Test = false)
{
    public static VerifyAnswer Refused(string token, VoteOutcome outcome, bool test = false) => new(token, outcome, [], [], 0, DateTime.UnixEpoch, test);
}

/// <summary>The settings of the owner. The API key and the signing secret are masked.</summary>
public sealed record SetupView(
    string Slug,
    string ApiKey,
    string Secret,
    PopupMode Popup,
    int PopupDelaySeconds,
    OpenIn OpenIn,
    bool Toolbar,
    int GraceHours,
    bool BubbleAlert,
    IReadOnlyList<RewardLine> Rewards);

[Message("habboretros.setup")]
public sealed record SetupRequest : IRequest<SetupAnswer>;

/// <param name="Error">A short code such as <c>no_permission</c>. Empty when <c>Ok</c>.</param>
public sealed record SetupAnswer(bool Ok, string Error, SetupView? Setup);

/// <summary>Saves the settings. An empty <c>ApiKey</c> or <c>Secret</c> keeps the saved value.</summary>
[Message("habboretros.save")]
public sealed record SaveRequest(
    string Slug,
    string ApiKey,
    string Secret,
    PopupMode Popup,
    int PopupDelaySeconds,
    OpenIn OpenIn,
    bool Toolbar,
    int GraceHours,
    bool BubbleAlert,
    IReadOnlyList<RewardLine> Rewards) : IRequest<SetupAnswer>;

/// <summary>
/// Asks HabboRetros for the server of the API key and compares its slug. An empty <c>ApiKey</c> tests the saved key, an empty
/// <c>Slug</c> the saved slug. It saves nothing.
/// </summary>
[Message("habboretros.test")]
public sealed record TestRequest(string ApiKey, string Slug = "") : IRequest<TestAnswer>;

public sealed record ServerInfo(string Name, string Slug, string Status, int Rank, int VotesToday, int VotesThisMonth);

/// <param name="Message">The error message of HabboRetros, when there is one.</param>
public sealed record TestAnswer(bool Ok, string Error, string Message, ServerInfo? Server);
