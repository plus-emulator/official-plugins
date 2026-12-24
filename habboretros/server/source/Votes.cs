using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Plus.Plugin;

namespace HabboRetros;

/// <summary>The reward rules of HabboRetros. A vote pays only when all of them hold.</summary>
public static class VoteRules
{
    /// <summary>
    /// What a verify answer means for this player. <see cref="VoteOutcome.Granted"/> means the vote may pay, if its id never paid before.
    /// The user of the vote comes first, so a player who shares a connection learns why, also for a token that was used already.
    /// HabboRetros sends <c>already_used</c> and <c>vote_rejected</c> with <c>valid: true</c>, so the reason counts whatever <c>valid</c> says.
    /// </summary>
    public static VoteOutcome Judge(VerifyReply reply, Voter voter)
    {
        if (reply.Vote is { User: "" }) {
            return VoteOutcome.SetupNeedsCheck;
        }

        if (reply.Vote is { } shown && !SignedUser.Is(shown.User, voter)) {
            return VoteOutcome.SharedConnection;
        }

        return JudgeForOwner(reply);
    }

    /// <summary>What a verify answer means for the player who cast the vote.</summary>
    public static VoteOutcome JudgeForOwner(VerifyReply reply)
    {
        switch (reply.Reason) {
            case "already_used":
                return VoteOutcome.AlreadyUsed;
            case "vote_rejected":
                return VoteOutcome.Rejected;
            case "expired":
                return VoteOutcome.Expired;
            case "wrong_server":
                return VoteOutcome.WrongServer;
            case not "":
                return VoteOutcome.Invalid;
        }

        if (!reply.Valid || reply.Vote is not { Id.Length: > 0 } vote) {
            return VoteOutcome.Invalid;
        }

        if (vote.Status == "rejected") {
            return VoteOutcome.Rejected;
        }

        if (!reply.ConsumedNow) {
            return VoteOutcome.AlreadyUsed;
        }

        return vote.Status == "counted" && vote.Counted ? VoteOutcome.Granted : VoteOutcome.Pending;
    }
}

/// <summary>At most a few calls per player per minute, so one player cannot use up the requests of the hotel's key.</summary>
public sealed class Throttle(TimeProvider clock)
{
    private const int PerMinute = 5;

    private readonly Dictionary<PlayerId, Queue<DateTimeOffset>> _calls = [];

    public bool Take(PlayerId player)
    {
        var now = clock.GetUtcNow();

        foreach (var (who, calls) in _calls) {
            while (calls.TryPeek(out var first) && now - first >= TimeSpan.FromMinutes(1)) {
                calls.Dequeue();
            }

            if (calls.Count == 0) {
                _calls.Remove(who);
            }
        }

        var mine = _calls.TryGetValue(player, out var known) ? known : _calls[player] = new Queue<DateTimeOffset>();

        if (mine.Count >= PerMinute) {
            return false;
        }

        mine.Enqueue(now);

        return true;
    }
}

/// <summary>The player of a vote check. The player may log out while HabboRetros answers.</summary>
public readonly record struct Voter(PlayerId Id, string Name);

public sealed partial class Votes(
    ConfigStore config,
    HabboRetrosApi api,
    IStorage storage,
    IPlayers players,
    IClientMessages client,
    IPluginQueue queue,
    PlayerState state,
    Sessions sessions,
    WebsiteChecks checks,
    Throttle throttle,
    ITexts<HabboRetrosTexts> texts,
    IPluginLog log)
{
    /// <summary>HabboRetros takes one vote of a player in this time.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromHours(24);

    /// <summary>The votes since the start that came back without a player, for <c>:habboretros status</c>.</summary>
    public int UnsignedVotes { get; private set; }

    [GeneratedRegex("^[A-Za-z0-9._~-]{1,2048}$")]
    private static partial Regex TokenShape();

    // A check ends on another thread than the queue.
    private readonly Lock _lock = new();
    private readonly List<Task> _running = [];

    /// <summary>Waits for the checks with HabboRetros that run beside the queue.</summary>
    public Task IdleAsync()
    {
        lock (_lock) {
            return Task.WhenAll(_running);
        }
    }

    /// <summary>
    /// Starts the check of a vote token. The call to HabboRetros runs beside the plugin's queue, so slow checks never wait for each
    /// other. The answer is judged and paid on the queue, and the player gets a <see cref="VerifyAnswer"/>.
    /// </summary>
    public async ValueTask StartAsync(IPlayer player, string token)
    {
        var connection = config.Current.Connection;
        var refused = !connection.IsComplete ? VoteOutcome.NotConfigured
            : !TokenShape().IsMatch(token) ? VoteOutcome.Invalid
            : !throttle.Take(player.Id) ? VoteOutcome.SlowDown
            : (VoteOutcome?)null;

        if (refused is { } outcome) {
            await SendAsync(player.Id, VerifyAnswer.Refused(token, outcome));

            return;
        }

        var voter = new Voter(player.Id, player.Name);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

        if (_checks.TryGetValue(hash, out var running)) {
            // The answer names the token, so one check answers the same player twice.
            if (!running.Voters.Contains(voter)) {
                running.Voters.Add(voter);
            }

            return;
        }

        var check = _checks[hash] = new Check(token, hash, connection, [voter]);
        await BeginAsync(check);
    }

    /// <summary>A check of a token. The first voter is the one whose check runs now. The others brought the same token and wait.</summary>
    private sealed record Check(string Token, string Hash, Connection Connection, List<Voter> Voters);

    // Two checks of one token never overlap, so an open attempt from before a check is always one that never ended.
    private readonly Dictionary<string, Check> _checks = [];

    private async ValueTask BeginAsync(Check check)
    {
        var voter = check.Voters[0];
        Voter? earlier = null;

        try {
            var attempts = storage.Table<AttemptRow>();

            if (await attempts.GetAsync(check.Hash) is { } row) {
                earlier = new Voter(row.PlayerId, row.Username);
            }
            else {
                await attempts.UpsertAsync(new AttemptRow { TokenHash = check.Hash, PlayerId = voter.Id, Username = voter.Name, At = state.Now });
            }
        }
        catch {
            _checks.Remove(check.Hash);

            throw;
        }

        lock (_lock) {
            _running.RemoveAll(task => task.IsCompleted);
            _running.Add(Task.Run(async () =>
            {
                ApiResult<VerifyReply> reply;

                try {
                    reply = await api.VerifyAsync(check.Connection, check.Token);
                }
                catch (Exception e) {
                    // Any failure must end the check, or its token stays busy.
                    reply = ApiResult<VerifyReply>.Failed(ApiFailure.Unreachable, e.Message);
                }

                queue.Post(_ => EndAsync(check, voter, earlier, reply));
            }));
        }
    }

    private async ValueTask EndAsync(Check check, Voter voter, Voter? earlier, ApiResult<VerifyReply> reply)
    {
        try {
            await SendAsync(voter.Id, await FinishAsync(voter, check, earlier, reply));
        }
        finally {
            check.Voters.RemoveAt(0);

            if (check.Voters.Count == 0) {
                _checks.Remove(check.Hash);
            }
            else {
                await BeginAsync(check);
            }
        }
    }

    /// <summary>The checks that never got a sure answer, also those that stopped halfway, such as at a restart.</summary>
    public async ValueTask<int> StaffChecksAsync()
    {
        var attempts = storage.Table<AttemptRow>();
        var stopped = (await attempts.WhereAsync(row => row.State, AttemptRow.Open, 1000)).Count(row => state.Now - row.At > TimeSpan.FromMinutes(1));

        return (await attempts.WhereAsync(row => row.State, AttemptRow.Review, 1000)).Count + stopped;
    }

    private async ValueTask SendAsync(PlayerId player, VerifyAnswer answer)
    {
        if (players.Find(player) is { IsOnline: true } online && client.IsReady(online)) {
            await client.SendAsync(online, answer);
        }
    }

    /// <summary>Ends the attempt of the token: it stays for staff while a player may miss the reward of a counted vote.</summary>
    /// <param name="earlier">The player of an earlier check of this token that never got a sure answer.</param>
    private async ValueTask<VerifyAnswer> FinishAsync(Voter voter, Check check, Voter? earlier, ApiResult<VerifyReply> reply)
    {
        var (answer, unpaid) = await JudgeAsync(voter, check, reply, earlier);
        var attempts = storage.Table<AttemptRow>();

        if (unpaid is not { } owner) {
            await attempts.DeleteAsync(check.Hash);

            return answer;
        }

        var row = await attempts.GetAsync(check.Hash);

        if (row is not { State: AttemptRow.Review } || row.PlayerId != owner.Id || row.Username != owner.Name) {
            await attempts.UpsertAsync(new AttemptRow { TokenHash = check.Hash, PlayerId = owner.Id, Username = owner.Name, At = row?.At ?? state.Now, State = AttemptRow.Review });
            log.Warning($"HabboRetros may have counted a vote of {owner.Name}, but this check did not pay it. Look at the votes of {owner.Name} on HabboRetros and in the tables plg_habboretros_votes and plg_habboretros_grants, and give the reward by hand only if the plugin did not pay it. The plugin pays a counted vote by itself when the player logs in within a day.");
        }

        return answer;
    }

    /// <summary>
    /// Applies the reward rules to the answer of HabboRetros and pays the rewards when every rule holds. <c>Unpaid</c> is the player
    /// who may miss the reward of a counted vote.
    /// </summary>
    private async ValueTask<(VerifyAnswer Answer, Voter? Unpaid)> JudgeAsync(Voter voter, Check check, ApiResult<VerifyReply> reply, Voter? earlier)
    {
        var token = check.Token;

        if (reply.Value is not { } verdict) {
            var failure = reply.Failure switch
            {
                ApiFailure.BadKey or ApiFailure.Hidden or ApiFailure.NotFound => VoteOutcome.NotConfigured,
                ApiFailure.RateLimited => VoteOutcome.RateLimited,
                ApiFailure.Invalid => VoteOutcome.Invalid,
                _ => VoteOutcome.Unreachable,
            };

            return (VerifyAnswer.Refused(token, failure), earlier ?? (failure == VoteOutcome.Unreachable ? voter : null));
        }

        var outcome = VoteRules.Judge(verdict, voter);
        var vote = verdict.Vote;

        if (vote is { Test: true }) {
            return (await JudgeTestAsync(voter, vote, token, check.Hash, outcome), null);
        }

        Voter? unpaid = null;

        if (outcome == VoteOutcome.SetupNeedsCheck) {
            UnsignedVotes++;
            log.Warning($"HabboRetros sent vote {vote!.Id} back without a player. Check the signing secret, the server slug and the clock of the server.");
        }

        if (outcome == VoteOutcome.SharedConnection) {
            unpaid = await SettleForOwnerAsync(voter, vote!, check.Hash, VoteRules.JudgeForOwner(verdict), earlier);
        }
        else if (earlier != null && await MayBeOwedAsync(outcome, vote)) {
            unpaid = vote == null ? earlier : voter;
            outcome = outcome == VoteOutcome.AlreadyUsed ? VoteOutcome.StaffCheck : outcome;
        }

        if (outcome != VoteOutcome.Granted) {
            if (vote != null && outcome is VoteOutcome.Pending or VoteOutcome.Rejected or VoteOutcome.AlreadyUsed or VoteOutcome.StaffCheck
                    or VoteOutcome.SharedConnection or VoteOutcome.SetupNeedsCheck) {
                await RememberAsync(voter, vote, outcome);
            }

            return (VerifyAnswer.Refused(token, outcome), unpaid);
        }

        return await ClaimAndPayAsync(voter, vote!, check.Hash) switch
        {
            null => (VerifyAnswer.Refused(token, VoteOutcome.AlreadyRewarded), null),
            { Saved: false } => (VerifyAnswer.Refused(token, VoteOutcome.StaffCheck), voter),
            var claimed => (new VerifyAnswer(token, VoteOutcome.Granted, claimed.Rewards, claimed.Bonus, claimed.StreakDay, claimed.NextVoteAt), null),
        };
    }

    /// <summary>
    /// "Send a test vote" on HabboRetros. It pays the rewards of every vote, so the owner sees that they work. The page of HabboRetros
    /// can make many of them for any player, so only a rank that may set up the plugin gets something.
    /// </summary>
    private async ValueTask<VerifyAnswer> JudgeTestAsync(Voter voter, ApiVote vote, string token, string tokenHash, VoteOutcome outcome)
    {
        if (outcome != VoteOutcome.Granted) {
            return VerifyAnswer.Refused(token, outcome, test: true);
        }

        if (players.Find(voter.Id) is not { } player || !player.Has(Permissions.Setup)) {
            return VerifyAnswer.Refused(token, VoteOutcome.Invalid, test: true);
        }

        return await ClaimAndPayAsync(voter, vote, tokenHash) switch
        {
            null => VerifyAnswer.Refused(token, VoteOutcome.AlreadyRewarded, test: true),
            { Saved: false } => VerifyAnswer.Refused(token, VoteOutcome.Unreachable, test: true),
            var claimed => new VerifyAnswer(token, VoteOutcome.Granted, claimed.Rewards, [], 0, DateTime.UnixEpoch, true),
        };
    }

    /// <summary>
    /// Pays a vote that HabboRetros counted for this player and that never paid here, such as after the player closed the vote page
    /// too early. The check of HabboRetros asked for this player only. True when the player got a new state.
    /// </summary>
    public async ValueTask<bool> CollectAsync(IPlayer player, CheckReply reply)
    {
        if (reply is not { Voted: true, Status: "counted", VoteId.Length: > 0 }
            || await storage.Table<VoteRow>().GetAsync(reply.VoteId) is { Status: "counted" or "rejected" }) {
            return false;
        }

        var user = SignedUser.ValueOf(player.Id);
        var vote = new ApiVote(reply.VoteId, reply.Status, true, reply.VotedAt, reply.NextVoteAt, user);

        if (await ClaimAndPayAsync(new Voter(player.Id, player.Name), vote, null) is not { Saved: true }) {
            return false;
        }

        await EndStaffChecksAsync(player.Id, vote);

        if (player.IsOnline) {
            var hotel = config.Current.HotelName;
            await player.BubbleAsync(texts.Value.Collected.Format(new { hotel = hotel == "" ? texts.Value.TheHotel : hotel }));
        }

        return true;
    }

    /// <summary>A player has one vote a day, so the checks of the player since this vote were about this vote, and it is paid now.</summary>
    private async ValueTask EndStaffChecksAsync(PlayerId player, ApiVote vote)
    {
        var attempts = storage.Table<AttemptRow>();
        var votedAt = vote.VotedAt ?? state.Now;
        var open = (await attempts.WhereAsync(row => row.State, AttemptRow.Open, 1000)).Concat(await attempts.WhereAsync(row => row.State, AttemptRow.Review, 1000));

        foreach (var row in open.Where(row => row.PlayerId == player && row.At >= votedAt && row.At < NextVoteAt(vote, votedAt) && !_checks.ContainsKey(row.TokenHash))) {
            await attempts.DeleteAsync(row.TokenHash);
        }
    }

    /// <summary>
    /// After an earlier check without a sure answer, these outcomes do not prove that nothing is owed: that check may have used the
    /// token, a used token grows old too, and the owner may have changed the hotel since. A vote that the plugin saved is paid.
    /// </summary>
    private async ValueTask<bool> MayBeOwedAsync(VoteOutcome outcome, ApiVote? vote)
    {
        if (outcome is not (VoteOutcome.AlreadyUsed or VoteOutcome.Expired or VoteOutcome.Invalid or VoteOutcome.WrongServer)) {
            return false;
        }

        try {
            return vote == null || await storage.Table<VoteRow>().GetAsync(vote.Id) is not { Status: "counted" };
        }
        catch (PluginCallException) {
            return true;
        }
    }

    private sealed record Claimed(bool Saved, int StreakDay, DateTime NextVoteAt, IReadOnlyList<RewardLine> Rewards, IReadOnlyList<RewardLine> Bonus);

    /// <summary>Saves a counted vote of the player and pays it when the player is online. Null when the vote id paid before.</summary>
    /// <param name="tokenHash">The token that brought the vote. Null when the check at login found the vote.</param>
    private async ValueTask<Claimed?> ClaimAndPayAsync(Voter voter, ApiVote vote, string? tokenHash)
    {
        var votedAt = vote.VotedAt ?? state.Now;
        var nextVoteAt = NextVoteAt(vote, votedAt);
        var (saved, claim) = await ClaimWithRetriesAsync(voter, vote, tokenHash, votedAt, nextVoteAt, config.Current);

        if (!saved) {
            return new Claimed(false, 0, nextVoteAt, [], []);
        }

        if (claim is not var (streakDay, lines)) {
            return null;
        }

        if (vote.Test) {
            log.Info($"{voter.Name} sent a test vote from HabboRetros (vote {vote.Id}).");
        }
        else {
            sessions.Voted(voter.Id, nextVoteAt);
            log.Info($"{voter.Name} voted on HabboRetros (vote {vote.Id}, streak day {streakDay}).");
        }

        if (players.Find(voter.Id) is not { IsOnline: true } player) {
            return new Claimed(true, streakDay, nextVoteAt, [], []);
        }

        var paid = await PayAsync(player, lines.Select(line => line.Row).ToList());
        await PayOwedAsync(player);
        await state.SendAsync(player);
        RewardLine[] PaidNow(bool bonus) => lines.Where(line => line.Row.Bonus == bonus && paid.Contains(Key(line.Row))).Select(line => line.Reward).ToArray();

        return new Claimed(true, streakDay, nextVoteAt, PaidNow(false), PaidNow(true));
    }

    /// <summary>
    /// Another account on the same connection brought in a vote. When HabboRetros used a counted vote now, its owner could never bring
    /// it in any more, so the vote is saved for the owner and paid now or at the next login. The account that brought it gets nothing.
    /// Returns the owner when the owner may miss the reward.
    /// </summary>
    /// <param name="outcome">What the answer of HabboRetros means for the owner of the vote.</param>
    private async ValueTask<Voter?> SettleForOwnerAsync(Voter bringer, ApiVote vote, string tokenHash, VoteOutcome outcome, Voter? earlier)
    {
        var counted = outcome == VoteOutcome.Granted;

        if (!counted && (earlier == null || !await MayBeOwedAsync(outcome, vote))) {
            return null;
        }

        PlayerProfile? profile;

        try {
            profile = !SignedUser.IsId(vote.User) ? await players.ProfileAsync(vote.User)
                : int.TryParse(vote.User, out var id) ? await players.ProfileAsync(new PlayerId(id))
                : null;
        }
        catch (PluginCallException e) {
            log.Warning($"{bringer.Name} brought in vote {vote.Id} of {vote.User}, but the plugin could not find {vote.User}: {e.Message}");

            return new Voter(default, vote.User);
        }

        if (profile == null || !SignedUser.Is(vote.User, new Voter(profile.Id, profile.Name))) {
            log.Warning($"{bringer.Name} brought in vote {vote.Id} of {vote.User}, but this hotel has no player with that id or name.");

            return new Voter(default, vote.User);
        }

        var owner = new Voter(profile.Id, profile.Name);

        if (!counted) {
            return owner;
        }

        log.Info($"{bringer.Name} brought in vote {vote.Id} of {owner.Name} from the same connection. The reward goes to {owner.Name}.");

        return await ClaimAndPayAsync(owner, vote, tokenHash) is { Saved: false } ? owner : null;
    }

    /// <summary>
    /// Pays every reward that the votes of the player still owe, with the key that each reward got at its vote.
    /// An effect has no such key, so an effect that the plugin tried before is not given again; it waits for a person.
    /// </summary>
    public async ValueTask PayOwedAsync(IPlayer player) =>
        await PayAsync(player, await storage.Table<GrantRow>().WhereAsync(row => row.DuePlayer, player.Id, MostOwed));

    private const int MostOwed = 500;

    /// <summary>Pays these owed rewards. Returns the rewards that were paid now.</summary>
    private async ValueTask<IReadOnlySet<(string VoteId, int Line)>> PayAsync(IPlayer player, IReadOnlyList<GrantRow> owed)
    {
        var grants = storage.Table<GrantRow>();
        var paid = new HashSet<(string VoteId, int Line)>();

        foreach (var row in owed) {
            var result = await GrantAsync(player, row);

            if (result == null) {
                continue;
            }

            row.State = result.Value.State;
            row.DuePlayer = default;
            await grants.UpsertAsync(row);

            if (result.Value.Paid) {
                paid.Add(Key(row));
            }
        }

        foreach (var voteId in owed.Select(row => row.VoteId).Distinct()) {
            await SettleAsync(voteId);
        }

        return paid;
    }

    /// <summary>Marks the vote as rewarded when none of its rewards is still owed.</summary>
    private async ValueTask SettleAsync(string voteId)
    {
        var lines = await storage.Table<GrantRow>().WhereAsync(row => row.VoteId, voteId, 100);

        if (lines.All(row => row.State != GrantRow.Due) && await storage.Table<VoteRow>().GetAsync(voteId) is { Rewarded: false } vote) {
            vote.Rewarded = true;
            await storage.Table<VoteRow>().UpsertAsync(vote);
        }
    }

    private static (string VoteId, int Line) Key(GrantRow row) => (row.VoteId, row.Line);

    /// <summary>
    /// The rewards that the votes of all players still owe, the effects that wait for a person, the rewards that the hotel refused,
    /// and the rewards that the player may have or not.
    /// </summary>
    public async ValueTask<(int Due, int FailedEffects, int Refused, int Unsure)> OwedAsync()
    {
        var grants = storage.Table<GrantRow>();
        var failed = await grants.WhereAsync(row => row.State, GrantRow.Failed, 1000);

        return (
            (await grants.WhereAsync(row => row.State, GrantRow.Due, 1000)).Count,
            failed.Count(row => row.Kind == "effect"),
            failed.Count(row => row.Kind != "effect"),
            (await grants.WhereAsync(row => row.State, GrantRow.Unsure, 1000)).Count);
    }

    /// <summary>
    /// The new state of the row, and whether the player got the reward now. Null when the call failed for a while, so the row stays due.
    /// A reward that the hotel refuses, such as a badge code that it does not have, fails for good, or it would be tried at every login.
    /// </summary>
    private async ValueTask<(string State, bool Paid)?> GrantAsync(IPlayer player, GrantRow row)
    {
        if (row.Kind == "effect") {
            return await GrantEffectAsync(player, row);
        }

        var once = OnceKey.Forever(row.OnceKey);

        try {
            var result = row.Kind switch
            {
                "currency" => await players.Actions.GiveCurrencyAsync(player.Id, new Currency(row.Currency), row.Amount, once),
                "furni" => await players.Actions.GiveFurniAsync(player.Id, row.FurniId, row.Amount, once),
                "badge" => await players.Actions.GiveBadgeAsync(player.Id, row.Badge, once),
                _ => throw new InvalidOperationException($"There is no reward of the kind {row.Kind}."),
            };

            // The emulator saves the key before it pays. So a used key does not prove that the player got a reward of this vote.
            if (result != GrantResult.Done && !await IsKnownRepeatAsync(row)) {
                log.Warning($"The hotel started to pay reward {row.Line} of vote {row.VoteId} for {player.Name} before, but the plugin does not know whether it arrived. Check it, and give it by hand if it is missing.");

                return (GrantRow.Unsure, false);
            }

            return (GrantRow.Done, result == GrantResult.Done);
        }
        catch (PluginCallException e) {
            if (e.Error == CallError.Invalid) {
                log.Warning($"The hotel refused the reward {row.Line} of vote {row.VoteId} for {player.Name}: {e.Message} The plugin does not try it again. Fix the reward and give it by hand.");

                return (GrantRow.Failed, false);
            }

            log.Warning($"The reward {row.Line} of vote {row.VoteId} for {player.Name} failed: {e.Message} It is paid again at the next login.");

            return null;
        }
    }

    /// <summary>
    /// The key of a badge is the same for every vote, so a used key is normal when another row with that key settled, or waits for staff.
    /// </summary>
    private async ValueTask<bool> IsKnownRepeatAsync(GrantRow row) =>
        row.Kind == "badge" && (await storage.Table<GrantRow>().WhereAsync(other => other.OnceKey, row.OnceKey, 100))
            .Any(other => Key(other) != Key(row) && other.State is GrantRow.Done or GrantRow.Unsure);

    /// <summary>Tries an effect once only. The row says that the try started before the call goes out.</summary>
    private async ValueTask<(string State, bool Paid)?> GrantEffectAsync(IPlayer player, GrantRow row)
    {
        if (!row.Untried) {
            log.Warning($"The effect {row.EffectId} of vote {row.VoteId} for {player.Name} may be missing. Give it by hand if needed: {row.EffectSeconds} seconds.");

            return (GrantRow.Failed, false);
        }

        if (!await MarkUntriedAsync(row, false)) {
            return null;
        }

        try {
            await players.Actions.GiveEffectAsync(player.Id, row.EffectId, TimeSpan.FromSeconds(row.EffectSeconds));

            return (GrantRow.Done, true);
        }
        catch (PluginCallException e) when (e.Error == CallError.NotFound) {
            // The player just left, so the effect was not given.
            await MarkUntriedAsync(row, true);

            return null;
        }
        catch (PluginCallException e) {
            log.Warning($"The effect {row.EffectId} of vote {row.VoteId} for {player.Name} failed: {e.Message} Give it by hand: {row.EffectSeconds} seconds.");

            return (GrantRow.Failed, false);
        }
    }

    /// <summary>False when the save failed. The row stays due then, and the next payment reads from the database what was saved.</summary>
    private async ValueTask<bool> MarkUntriedAsync(GrantRow row, bool untried)
    {
        row.Untried = untried;

        try {
            await storage.Table<GrantRow>().UpsertAsync(row);

            return true;
        }
        catch (PluginCallException e) {
            log.Warning($"The effect {row.EffectId} of vote {row.VoteId} waits for the next login, because its row could not be saved: {e.Message}");

            return false;
        }
    }

    /// <summary>
    /// Writes the vote row and the rewards it owes before any reward is paid, so a second verify of the same vote id finds it
    /// and pays nothing. The check of the token ends in the same save, so a paid vote never waits for staff. Returns the streak day and the owed rewards, or null when the vote id has paid already.
    /// </summary>
    private async ValueTask<(int StreakDay, IReadOnlyList<(GrantRow Row, RewardLine Reward)> Lines)?> ClaimAsync(Voter player, ApiVote vote, string? tokenHash, DateTime votedAt, DateTime nextVoteAt, VoteConfig current)
    {
        (int, IReadOnlyList<(GrantRow, RewardLine)>)? claim = null;
        await storage.TransactionAsync(async tables =>
        {
            var votes = tables.Table<VoteRow>();

            if (await votes.GetAsync(vote.Id) is { } known && (known.Rewarded || known.Status is "counted" or VoteRow.Test)) {
                return;
            }

            var streakDay = 0;

            if (!vote.Test) {
                var row = await tables.Table<PlayerRow>().GetAsync(player.Id) ?? new PlayerRow { PlayerId = player.Id };
                streakDay = Streak.Next(row.Streak, row.LastVoteAt, votedAt, current.GraceHours);
                row.Streak = streakDay;
                row.BestStreak = Math.Max(row.BestStreak, streakDay);
                row.TotalVotes++;
                row.LastVoteAt = votedAt;
                row.NextVoteAt = nextVoteAt;
                await tables.Table<PlayerRow>().UpsertAsync(row);
            }

            await votes.UpsertAsync(new VoteRow
            {
                VoteId = vote.Id, PlayerId = player.Id, Username = player.Name, VotedAt = votedAt, Status = vote.Test ? VoteRow.Test : "counted", StreakDay = streakDay,
            });

            var owed = current.EveryVote.Select(reward => (reward, false)).Concat((vote.Test ? [] : current.BonusFor(streakDay)).Select(reward => (reward, true)))
                .Select((pair, index) => (Owed(player.Id, vote.Id, index, pair.reward, pair.Item2), pair.reward.Line))
                .ToList();

            foreach (var (grant, _) in owed) {
                await tables.Table<GrantRow>().UpsertAsync(grant);
            }

            if (tokenHash != null) {
                await tables.Table<AttemptRow>().DeleteAsync(tokenHash);
            }

            claim = (streakDay, owed);
        });

        return claim;
    }

    /// <summary>HabboRetros counted the vote and used its token, so the claim must be saved. A failed save is tried again.</summary>
    private async ValueTask<(bool Saved, (int StreakDay, IReadOnlyList<(GrantRow Row, RewardLine Reward)> Lines)? Claim)> ClaimWithRetriesAsync(
        Voter voter, ApiVote vote, string? tokenHash, DateTime votedAt, DateTime nextVoteAt, VoteConfig current)
    {
        const int Tries = 3;

        for (var round = 1; ; round++) {
            try {
                return (true, await ClaimAsync(voter, vote, tokenHash, votedAt, nextVoteAt, current));
            }
            catch (PluginCallException e) when (round < Tries) {
                log.Debug($"Saving vote {vote.Id} of {voter.Name} failed, trying again: {e.Message}");
            }
            catch (PluginCallException e) {
                log.Warning($"HabboRetros counted vote {vote.Id} of {voter.Name}, but the plugin could not save it: {e.Message} Give the reward by hand.");

                return (false, null);
            }
        }
    }

    /// <summary>The owed reward with its once-only key. A badge is once per player, the other rewards once per vote.</summary>
    private static GrantRow Owed(PlayerId player, string voteId, int index, Reward reward, bool bonus)
    {
        var line = reward.Line;

        return new GrantRow
        {
            VoteId = voteId,
            Line = index,
            PlayerId = player,
            DuePlayer = player,
            Bonus = bonus,
            Kind = ConfigStore.NameOf(line.Kind),
            Currency = line.Currency,
            Amount = line.Amount,
            FurniId = line.FurniId,
            Badge = line.Badge,
            EffectId = line.EffectId,
            EffectSeconds = line.EffectSeconds,
            OnceKey = line.Kind switch
            {
                RewardKind.Badge => $"badge:{player}:{line.Badge}",
                RewardKind.Effect => "",
                _ => $"vote:{voteId}:{reward.Id}",
            },
            Untried = line.Kind == RewardKind.Effect,
        };
    }

    /// <summary>HabboRetros says when the player can vote again. Without that, a day after the vote.</summary>
    private static DateTime NextVoteAt(ApiVote vote, DateTime votedAt) => vote.ExpiresAt ?? votedAt + Every;

    /// <summary>
    /// A vote that pays nothing here still uses today's vote of the connection, so the player cannot vote again until HabboRetros
    /// allows it. A vote of the player itself is kept, so "Collect reward" ends for it.
    /// </summary>
    private async ValueTask RememberAsync(Voter player, ApiVote vote, VoteOutcome outcome)
    {
        var votedAt = vote.VotedAt ?? state.Now;
        var nextVoteAt = NextVoteAt(vote, votedAt);
        var votes = storage.Table<VoteRow>();

        var mine = vote.Id != "" && SignedUser.Is(vote.User, player);
        var known = mine ? await votes.GetAsync(vote.Id) : null;

        if (known is { Status: "pending" } && outcome == VoteOutcome.Rejected) {
            known.Status = "rejected";
            await votes.UpsertAsync(known);
        }

        if (mine && known == null) {
            await votes.UpsertAsync(new VoteRow
            {
                VoteId = vote.Id,
                PlayerId = player.Id,
                Username = player.Name,
                VotedAt = votedAt,
                Status = outcome switch
                {
                    VoteOutcome.Rejected => "rejected",
                    VoteOutcome.Pending => "pending",
                    _ => VoteRow.Used,
                },
            });
        }

        sessions.Settle(player.Id, vote.Id);
        checks.Forget(player.Id, vote.Id);
        var row = await state.RowAsync(player.Id);

        if (row.NextVoteAt < nextVoteAt) {
            row.NextVoteAt = nextVoteAt;
            await storage.Table<PlayerRow>().UpsertAsync(row);
            sessions.Voted(player.Id, row.NextVoteAt);
        }

        if (players.Find(player.Id) is { IsOnline: true } online) {
            await state.SendAsync(online);
        }
    }
}

public sealed class VoteHandlers(Votes votes, ConfigStore config, WebsiteChecks checks, TimeProvider clock) : IRequestHandler<LinkRequest, LinkAnswer>, IMessageHandler<VerifyMessage>
{
    public ValueTask<LinkAnswer> HandleAsync(LinkRequest request, MessageContext context)
    {
        var connection = config.Current.Connection;

        if (!connection.IsComplete) {
            return ValueTask.FromResult(new LinkAnswer(false, "not_configured", ""));
        }

        checks.ForgetNoVote(context.Player.Id);
        var user = SignedUser.Create(SignedUser.ValueOf(context.Player.Id), connection.Slug, connection.Secret, clock.GetUtcNow());
        var url = $"{connection.Base}/servers/{Uri.EscapeDataString(connection.Slug)}/vote?minimal=1&return=1&user={Uri.EscapeDataString(user)}";

        return ValueTask.FromResult(new LinkAnswer(true, "", url));
    }

    public ValueTask HandleAsync(VerifyMessage message, MessageContext context) => votes.StartAsync(context.Player, message.Token);
}
