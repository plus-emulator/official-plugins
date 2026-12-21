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

public sealed partial class Votes(
    ConfigStore config,
    HabboRetrosApi api,
    IStorage storage,
    IPlayers players,
    PlayerState state,
    Sessions sessions,
    Throttle throttle,
    IPluginLog log)
{
    private static readonly TimeSpan VoteEvery = TimeSpan.FromHours(24);

    /// <summary>The votes since the start that came back without a player name, for <c>:habboretros status</c>.</summary>
    public int UnsignedVotes { get; private set; }

    [GeneratedRegex("^[A-Za-z0-9._~-]{1,2048}$")]
    private static partial Regex TokenShape();

    /// <summary>Waits for the checks with HabboRetros that run beside the queue.</summary>
    public Task IdleAsync() => Task.CompletedTask;

    /// <summary>Checks a vote token with HabboRetros and pays the rewards when every reward rule holds.</summary>
    public async ValueTask<VerifyAnswer> VerifyAsync(IPlayer player, string token)
    {
        var current = config.Current;

        if (!current.Connection.IsComplete) {
            return VerifyAnswer.Refused(token, VoteOutcome.NotConfigured);
        }

        if (!TokenShape().IsMatch(token)) {
            return VerifyAnswer.Refused(token, VoteOutcome.Invalid);
        }

        if (!throttle.Take(player.Id)) {
            return VerifyAnswer.Refused(token, VoteOutcome.SlowDown);
        }

        var reply = await api.VerifyAsync(current.Connection, token);

        if (reply.Value is not { } verdict) {
            return VerifyAnswer.Refused(token, reply.Failure switch
            {
                ApiFailure.BadKey or ApiFailure.Hidden or ApiFailure.NotFound => VoteOutcome.NotConfigured,
                ApiFailure.RateLimited => VoteOutcome.RateLimited,
                _ => VoteOutcome.Unreachable,
            });
        }

        var outcome = VoteRules.Judge(verdict, player.Name);
        var vote = verdict.Vote;

        if (outcome == VoteOutcome.SetupNeedsCheck) {
            UnsignedVotes++;
            log.Warning($"HabboRetros sent vote {vote!.Id} back without a player name. Check the signing secret, the server slug and the clock of the server.");
        }

        if (outcome is VoteOutcome.Pending or VoteOutcome.Rejected && vote is { User.Length: > 0 } && string.Equals(vote.User, player.Name, StringComparison.OrdinalIgnoreCase)) {
            await RememberUnpaidAsync(player, vote, outcome);
        }

        if (outcome != VoteOutcome.Granted) {
            return VerifyAnswer.Refused(token, outcome);
        }

        var votedAt = vote!.VotedAt ?? state.Now;
        var nextVoteAt = NextVoteAt(vote, votedAt);
        var claim = await ClaimAsync(player, vote, votedAt, nextVoteAt, current);

        if (claim == null) {
            return VerifyAnswer.Refused(token, VoteOutcome.AlreadyRewarded);
        }

        var (streakDay, lines) = claim.Value;
        var paid = await PayOwedAsync(player, lines.Select(line => Key(line.Row)).ToHashSet());
        RewardLine[] PaidNow(bool bonus) => lines.Where(line => line.Row.Bonus == bonus && paid.Contains(Key(line.Row))).Select(line => line.Reward).ToArray();

        sessions.Voted(player.Id, nextVoteAt);
        log.Info($"{player.Name} voted on HabboRetros (vote {vote.Id}, streak day {streakDay}).");
        await state.SendAsync(player);

        return new VerifyAnswer(token, VoteOutcome.Granted, PaidNow(false), PaidNow(true), streakDay, nextVoteAt);
    }

    /// <summary>
    /// Pays every reward that the votes of the player still owe, with the key that each reward got at its vote.
    /// An effect has no such key, so only an effect of <paramref name="fresh"/> is given; an older one waits for a person.
    /// Returns the rewards that were paid now.
    /// </summary>
    public async ValueTask<IReadOnlySet<(string VoteId, int Line)>> PayOwedAsync(IPlayer player, IReadOnlySet<(string VoteId, int Line)>? fresh = null)
    {
        var grants = storage.Table<GrantRow>();
        var owed = (await grants.WhereAsync(row => row.State, GrantRow.Due, 1000)).Where(row => row.PlayerId == player.Id).ToList();
        var paid = new HashSet<(string VoteId, int Line)>();

        foreach (var row in owed) {
            var result = await PayAsync(player, row, fresh?.Contains(Key(row)) == true);

            if (result == null) {
                continue;
            }

            row.State = result.Value.State;
            await grants.UpsertAsync(row);

            if (result.Value.Paid) {
                paid.Add(Key(row));
            }
        }

        foreach (var voteId in owed.Select(row => row.VoteId).Distinct()) {
            if (owed.All(row => row.VoteId != voteId || row.State != GrantRow.Due) && await storage.Table<VoteRow>().GetAsync(voteId) is { Rewarded: false } vote) {
                vote.Rewarded = true;
                await storage.Table<VoteRow>().UpsertAsync(vote);
            }
        }

        return paid;
    }

    private static (string VoteId, int Line) Key(GrantRow row) => (row.VoteId, row.Line);

    /// <summary>The rewards that the votes of all players still owe, and the effects that wait for a person.</summary>
    public async ValueTask<(int Due, int Failed)> OwedAsync()
    {
        var grants = storage.Table<GrantRow>();

        return ((await grants.WhereAsync(row => row.State, GrantRow.Due, 1000)).Count, (await grants.WhereAsync(row => row.State, GrantRow.Failed, 1000)).Count);
    }

    /// <summary>The new state of the row, and whether the player got the reward now. Null when the call failed and the row stays due.</summary>
    private async ValueTask<(string State, bool Paid)?> PayAsync(IPlayer player, GrantRow row, bool fresh)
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

            log.Warning($"The reward {row.Line} of vote {row.VoteId} for {player.Name} failed: {e.Message} It is paid again at the next login.");

            return null;
        }
    }

    /// <summary>
    /// Writes the vote row and the rewards it owes before any reward is paid, so a second verify of the same vote id finds it
    /// and pays nothing. Returns the streak day and the owed rewards, or null when the vote id has paid already.
    /// </summary>
    private async ValueTask<(int StreakDay, IReadOnlyList<(GrantRow Row, RewardLine Reward)> Lines)?> ClaimAsync(IPlayer player, ApiVote vote, DateTime votedAt, DateTime nextVoteAt, VoteConfig current)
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

    /// <summary>The owed reward with its once-only key. A badge is once per player, the other rewards once per vote.</summary>
    private static GrantRow Owed(PlayerId player, string voteId, int index, Reward reward, bool bonus)
    {
        var line = reward.Line;

        return new GrantRow
        {
            VoteId = voteId,
            Line = index,
            PlayerId = player,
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

    /// <summary>A pending or rejected vote pays nothing, but the player cannot vote again for a day.</summary>
    private async ValueTask RememberUnpaidAsync(IPlayer player, ApiVote vote, VoteOutcome outcome)
    {
        var votedAt = vote.VotedAt ?? state.Now;
        var nextVoteAt = NextVoteAt(vote, votedAt);
        var votes = storage.Table<VoteRow>();

        if (await votes.GetAsync(vote.Id) is null) {
            await votes.UpsertAsync(new VoteRow
            {
                VoteId = vote.Id, PlayerId = player.Id, Username = player.Name, VotedAt = votedAt, Status = outcome == VoteOutcome.Rejected ? "rejected" : "pending",
            });
        }

        var row = await state.RowAsync(player.Id);

        if (row.NextVoteAt < nextVoteAt) {
            row.NextVoteAt = nextVoteAt;
            await storage.Table<PlayerRow>().UpsertAsync(row);
            sessions.Voted(player.Id, row.NextVoteAt);
        }
    }
}

public sealed class VoteHandlers(Votes votes, ConfigStore config, IClientMessages client, TimeProvider clock) : IRequestHandler<LinkRequest, LinkAnswer>, IMessageHandler<VerifyMessage>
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

    public async ValueTask HandleAsync(VerifyMessage message, MessageContext context)
    {
        var answer = await votes.VerifyAsync(context.Player, message.Token);

        if (client.IsReady(context.Player)) {
            await client.SendAsync(context.Player, answer);
        }
    }
}
