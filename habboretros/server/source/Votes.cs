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
    public static VoteOutcome Judge(VerifyReply reply, string username)
    {
        if (reply.Vote is { User: "" }) {
            return VoteOutcome.SetupNeedsCheck;
        }

        if (reply.Vote is { } shown && !string.Equals(shown.User, username, StringComparison.OrdinalIgnoreCase)) {
            return VoteOutcome.SharedConnection;
        }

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
    IPluginLog log)
{
    private static readonly TimeSpan VoteEvery = TimeSpan.FromHours(24);

    /// <summary>The votes since the start that came back without a player name, for <c>:habboretros status</c>.</summary>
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
        var attempts = storage.Table<AttemptRow>();

        if (await attempts.GetAsync(hash) is null) {
            await attempts.UpsertAsync(new AttemptRow { TokenHash = hash, PlayerId = voter.Id, Username = voter.Name, At = state.Now });
        }

        lock (_lock) {
            _running.RemoveAll(task => task.IsCompleted);
            _running.Add(Task.Run(async () =>
            {
                var reply = await api.VerifyAsync(connection, token);
                queue.Post(async _ => await SendAsync(voter.Id, await FinishAsync(voter, token, hash, reply)));
            }));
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

    /// <summary>Ends the attempt of the token: a sure answer removes it, else it stays for staff.</summary>
    private async ValueTask<VerifyAnswer> FinishAsync(Voter voter, string token, string hash, ApiResult<VerifyReply> reply)
    {
        var attempts = storage.Table<AttemptRow>();
        var attempt = await attempts.GetAsync(hash);
        var answer = await JudgeAsync(voter, token, reply, unsure: attempt is { State: AttemptRow.Review });

        if (answer.Outcome is not (VoteOutcome.Unreachable or VoteOutcome.StaffCheck)) {
            await attempts.DeleteAsync(hash);
        }
        else if (attempt is not { State: AttemptRow.Review }) {
            await attempts.UpsertAsync(new AttemptRow { TokenHash = hash, PlayerId = voter.Id, Username = voter.Name, At = attempt?.At ?? state.Now, State = AttemptRow.Review });
            log.Warning($"The check of a vote of {voter.Name} got no sure answer from HabboRetros, so HabboRetros may have counted it. Check the votes of {voter.Name} on HabboRetros and give the reward by hand if needed.");
        }

        return answer;
    }

    /// <summary>
    /// Applies the reward rules to the answer of HabboRetros and pays the rewards when every rule holds.
    /// <paramref name="unsure"/> means that an earlier check of the same token got no sure answer.
    /// </summary>
    private async ValueTask<VerifyAnswer> JudgeAsync(Voter voter, string token, ApiResult<VerifyReply> reply, bool unsure)
    {
        if (reply.Value is not { } verdict) {
            return VerifyAnswer.Refused(token, reply.Failure switch
            {
                ApiFailure.BadKey or ApiFailure.Hidden or ApiFailure.NotFound => VoteOutcome.NotConfigured,
                ApiFailure.RateLimited => VoteOutcome.RateLimited,
                _ => VoteOutcome.Unreachable,
            });
        }

        var outcome = VoteRules.Judge(verdict, voter.Name);
        var vote = verdict.Vote;

        if (outcome == VoteOutcome.SetupNeedsCheck) {
            UnsignedVotes++;
            log.Warning($"HabboRetros sent vote {vote!.Id} back without a player name. Check the signing secret, the server slug and the clock of the server.");
        }

        if (outcome == VoteOutcome.AlreadyUsed && unsure) {
            outcome = VoteOutcome.StaffCheck;
        }

        if (outcome == VoteOutcome.SharedConnection && VoteRules.Judge(verdict, vote!.User) == VoteOutcome.Granted) {
            await PayOwnerAsync(voter, vote);
        }

        if (outcome != VoteOutcome.Granted) {
            if (vote != null && outcome is VoteOutcome.Pending or VoteOutcome.Rejected or VoteOutcome.AlreadyUsed or VoteOutcome.StaffCheck
                    or VoteOutcome.SharedConnection or VoteOutcome.SetupNeedsCheck) {
                await RememberAsync(voter, vote, outcome);
            }

            return VerifyAnswer.Refused(token, outcome);
        }

        return await ClaimAndPayAsync(voter, vote!) switch
        {
            null => VerifyAnswer.Refused(token, VoteOutcome.AlreadyRewarded),
            { Saved: false } => VerifyAnswer.Refused(token, VoteOutcome.StaffCheck),
            var claimed => new VerifyAnswer(token, VoteOutcome.Granted, claimed.Rewards, claimed.Bonus, claimed.StreakDay, claimed.NextVoteAt),
        };
    }

    private sealed record Claimed(bool Saved, int StreakDay, DateTime NextVoteAt, IReadOnlyList<RewardLine> Rewards, IReadOnlyList<RewardLine> Bonus);

    /// <summary>Saves a counted vote of the player and pays it when the player is online. Null when the vote id paid before.</summary>
    private async ValueTask<Claimed?> ClaimAndPayAsync(Voter voter, ApiVote vote)
    {
        var votedAt = vote.VotedAt ?? state.Now;
        var nextVoteAt = NextVoteAt(vote, votedAt);
        var (saved, claim) = await ClaimWithRetriesAsync(voter, vote, votedAt, nextVoteAt, config.Current);

        if (!saved) {
            return new Claimed(false, 0, nextVoteAt, [], []);
        }

        if (claim is not var (streakDay, lines)) {
            return null;
        }

        sessions.Voted(voter.Id, nextVoteAt);
        log.Info($"{voter.Name} voted on HabboRetros (vote {vote.Id}, streak day {streakDay}).");

        if (players.Find(voter.Id) is not { IsOnline: true } player) {
            return new Claimed(true, streakDay, nextVoteAt, [], []);
        }

        var paid = await PayAsync(player, lines.Select(line => line.Row).ToList(), fresh: true);
        await PayOwedAsync(player);
        await state.SendAsync(player);
        RewardLine[] PaidNow(bool bonus) => lines.Where(line => line.Row.Bonus == bonus && paid.Contains(Key(line.Row))).Select(line => line.Reward).ToArray();

        return new Claimed(true, streakDay, nextVoteAt, PaidNow(false), PaidNow(true));
    }

    /// <summary>
    /// Another account on the same connection brought in a counted vote, and HabboRetros used it now. Its owner could never bring it
    /// in any more, so the vote is saved for the owner and paid now or at the next login. The account that brought it gets nothing.
    /// </summary>
    private async ValueTask PayOwnerAsync(Voter bringer, ApiVote vote)
    {
        if (await players.ProfileAsync(vote.User) is not { } owner) {
            log.Warning($"HabboRetros counted vote {vote.Id} for {vote.User}, but this hotel has no player with that name. {bringer.Name} brought it in, and nobody gets its reward.");

            return;
        }

        log.Info($"{bringer.Name} brought in vote {vote.Id} of {owner.Name} from the same connection. The reward goes to {owner.Name}.");
        await ClaimAndPayAsync(new Voter(owner.Id, owner.Name), vote);
    }

    /// <summary>
    /// Pays every reward that the votes of the player still owe, with the key that each reward got at its vote.
    /// An effect has no such key, so an older effect is not given again; it waits for a person.
    /// </summary>
    public async ValueTask PayOwedAsync(IPlayer player) =>
        await PayAsync(player, await storage.Table<GrantRow>().WhereAsync(row => row.DuePlayer, player.Id, MostOwed), fresh: false);

    private const int MostOwed = 500;

    /// <summary>Pays these owed rewards. <paramref name="fresh"/> rewards belong to the vote that the player brings in now. Returns the rewards that were paid now.</summary>
    private async ValueTask<IReadOnlySet<(string VoteId, int Line)>> PayAsync(IPlayer player, IReadOnlyList<GrantRow> owed, bool fresh)
    {
        var grants = storage.Table<GrantRow>();
        var paid = new HashSet<(string VoteId, int Line)>();

        foreach (var row in owed) {
            var result = await GrantAsync(player, row, fresh);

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

    /// <summary>The rewards that the votes of all players still owe, the effects that wait for a person, and the rewards that the hotel refused.</summary>
    public async ValueTask<(int Due, int FailedEffects, int Refused)> OwedAsync()
    {
        var grants = storage.Table<GrantRow>();
        var failed = await grants.WhereAsync(row => row.State, GrantRow.Failed, 1000);

        return ((await grants.WhereAsync(row => row.State, GrantRow.Due, 1000)).Count, failed.Count(row => row.Kind == "effect"), failed.Count(row => row.Kind != "effect"));
    }

    /// <summary>
    /// The new state of the row, and whether the player got the reward now. Null when the call failed for a while, so the row stays due.
    /// A reward that the hotel refuses, such as a badge code that it does not have, fails for good, or it would be tried at every login.
    /// </summary>
    private async ValueTask<(string State, bool Paid)?> GrantAsync(IPlayer player, GrantRow row, bool fresh)
    {
        var once = OnceKey.Forever(row.OnceKey);

        try {
            var result = row.Kind switch
            {
                "currency" => await players.Actions.GiveCurrencyAsync(player.Id, new Currency(row.Currency), row.Amount, once),
                "furni" => await players.Actions.GiveFurniAsync(player.Id, row.FurniId, row.Amount, once),
                "badge" => await players.Actions.GiveBadgeAsync(player.Id, row.Badge, once),
                _ => (GrantResult?)null,
            };

            if (result != null) {
                return (GrantRow.Done, result == GrantResult.Done);
            }

            if (!fresh) {
                log.Warning($"The effect {row.EffectId} of vote {row.VoteId} for {player.Name} may be missing. Give it by hand if needed: {row.EffectSeconds} seconds.");

                return (GrantRow.Failed, false);
            }

            await players.Actions.GiveEffectAsync(player.Id, row.EffectId, TimeSpan.FromSeconds(row.EffectSeconds));

            return (GrantRow.Done, true);
        }
        catch (PluginCallException e) {
            if (row.Kind == "effect") {
                log.Warning($"The effect {row.EffectId} of vote {row.VoteId} for {player.Name} failed: {e.Message} Give it by hand: {row.EffectSeconds} seconds.");

                return (GrantRow.Failed, false);
            }

            if (e.Error == CallError.Invalid) {
                log.Warning($"The hotel refused the reward {row.Line} of vote {row.VoteId} for {player.Name}: {e.Message} The plugin does not try it again. Fix the reward and give it by hand.");

                return (GrantRow.Failed, false);
            }

            log.Warning($"The reward {row.Line} of vote {row.VoteId} for {player.Name} failed: {e.Message} It is paid again at the next login.");

            return null;
        }
    }

    /// <summary>
    /// Writes the vote row and the rewards it owes before any reward is paid, so a second verify of the same vote id finds it
    /// and pays nothing. Returns the streak day and the owed rewards, or null when the vote id has paid already.
    /// </summary>
    private async ValueTask<(int StreakDay, IReadOnlyList<(GrantRow Row, RewardLine Reward)> Lines)?> ClaimAsync(Voter player, ApiVote vote, DateTime votedAt, DateTime nextVoteAt, VoteConfig current)
    {
        (int, IReadOnlyList<(GrantRow, RewardLine)>)? claim = null;
        await storage.TransactionAsync(async tables =>
        {
            var votes = tables.Table<VoteRow>();

            if (await votes.GetAsync(vote.Id) is { } known && (known.Rewarded || known.Status == "counted")) {
                return;
            }

            var row = await tables.Table<PlayerRow>().GetAsync(player.Id) ?? new PlayerRow { PlayerId = player.Id };
            var streakDay = Streak.Next(row.Streak, row.LastVoteAt, votedAt, current.GraceHours);
            row.Streak = streakDay;
            row.BestStreak = Math.Max(row.BestStreak, streakDay);
            row.TotalVotes++;
            row.LastVoteAt = votedAt;
            row.NextVoteAt = nextVoteAt;
            await tables.Table<PlayerRow>().UpsertAsync(row);
            await votes.UpsertAsync(new VoteRow
            {
                VoteId = vote.Id, PlayerId = player.Id, Username = player.Name, VotedAt = votedAt, Status = "counted", StreakDay = streakDay,
            });

            var owed = current.EveryVote.Select(reward => (reward, false)).Concat(current.BonusFor(streakDay).Select(reward => (reward, true)))
                .Select((pair, index) => (Owed(player.Id, vote.Id, index, pair.reward, pair.Item2), pair.reward.Line))
                .ToList();

            foreach (var (grant, _) in owed) {
                await tables.Table<GrantRow>().UpsertAsync(grant);
            }

            claim = (streakDay, owed);
        });

        return claim;
    }

    /// <summary>HabboRetros counted the vote and used its token, so the claim must be saved. A failed save is tried again.</summary>
    private async ValueTask<(bool Saved, (int StreakDay, IReadOnlyList<(GrantRow Row, RewardLine Reward)> Lines)? Claim)> ClaimWithRetriesAsync(
        Voter voter, ApiVote vote, DateTime votedAt, DateTime nextVoteAt, VoteConfig current)
    {
        const int Tries = 3;

        for (var round = 1; ; round++) {
            try {
                return (true, await ClaimAsync(voter, vote, votedAt, nextVoteAt, current));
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
        };
    }

    /// <summary>HabboRetros says when the player can vote again. Without that, a day after the vote.</summary>
    private static DateTime NextVoteAt(ApiVote vote, DateTime votedAt) => vote.ExpiresAt ?? votedAt + VoteEvery;

    /// <summary>
    /// A vote that pays nothing here still uses today's vote of the connection, so the player cannot vote again until HabboRetros
    /// allows it. A vote of the player itself is kept, so "Collect reward" ends for it.
    /// </summary>
    private async ValueTask RememberAsync(Voter player, ApiVote vote, VoteOutcome outcome)
    {
        var votedAt = vote.VotedAt ?? state.Now;
        var nextVoteAt = NextVoteAt(vote, votedAt);
        var votes = storage.Table<VoteRow>();

        if (vote.Id != "" && string.Equals(vote.User, player.Name, StringComparison.OrdinalIgnoreCase) && await votes.GetAsync(vote.Id) is null) {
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

public sealed class VoteHandlers(Votes votes, ConfigStore config, TimeProvider clock) : IRequestHandler<LinkRequest, LinkAnswer>, IMessageHandler<VerifyMessage>
{
    public ValueTask<LinkAnswer> HandleAsync(LinkRequest request, MessageContext context)
    {
        var connection = config.Current.Connection;

        if (!connection.IsComplete) {
            return ValueTask.FromResult(new LinkAnswer(false, "not_configured", ""));
        }

        var user = SignedUser.Create(context.Player.Name, connection.Slug, connection.Secret, clock.GetUtcNow());
        var url = $"{connection.Base}/servers/{Uri.EscapeDataString(connection.Slug)}/vote?minimal=1&return=1&user={Uri.EscapeDataString(user)}";

        return ValueTask.FromResult(new LinkAnswer(true, "", url));
    }

    public ValueTask HandleAsync(VerifyMessage message, MessageContext context) => votes.StartAsync(context.Player, message.Token);
}
