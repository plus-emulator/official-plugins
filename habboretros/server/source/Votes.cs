using System.Text.RegularExpressions;
using Plus.Plugin;

namespace HabboRetros;

/// <summary>The reward rules of HabboRetros. A vote pays only when all of them hold.</summary>
public static class VoteRules
{
    /// <summary>
    /// What a verify answer means for this player. <see cref="VoteOutcome.Granted"/> means the vote may pay, if its id never paid before.
    /// The user of the vote comes first, so a player who shares a connection learns why, also for a token that was used already.
    /// </summary>
    public static VoteOutcome Judge(VerifyReply reply, string username)
    {
        if (reply.Vote is { User: "" }) {
            return VoteOutcome.SetupNeedsCheck;
        }

        if (reply.Vote is { } shown && !string.Equals(shown.User, username, StringComparison.OrdinalIgnoreCase)) {
            return VoteOutcome.SharedConnection;
        }

        if (!reply.Valid) {
            return reply.Reason switch
            {
                "already_used" => VoteOutcome.AlreadyUsed,
                "vote_rejected" => VoteOutcome.Rejected,
                "expired" => VoteOutcome.Expired,
                "wrong_server" => VoteOutcome.WrongServer,
                _ => VoteOutcome.Invalid,
            };
        }

        if (!reply.ConsumedNow) {
            return VoteOutcome.AlreadyUsed;
        }

        if (reply.Vote is not { Id.Length: > 0 } vote) {
            return VoteOutcome.Invalid;
        }

        return vote.Status switch
        {
            "rejected" => VoteOutcome.Rejected,
            "counted" when vote.Counted => VoteOutcome.Granted,
            _ => VoteOutcome.Pending,
        };
    }
}

/// <summary>At most a few calls per player per minute, so one player cannot use up the requests of the hotel's key.</summary>
public sealed class Throttle(TimeProvider clock)
{
    private const int PerMinute = 5;

    private readonly Dictionary<PlayerId, Queue<DateTimeOffset>> _calls = [];
    private readonly Lock _lock = new();

    public bool Take(PlayerId player)
    {
        var now = clock.GetUtcNow();

        lock (_lock) {
            var calls = _calls.TryGetValue(player, out var known) ? known : _calls[player] = new Queue<DateTimeOffset>();

            while (calls.TryPeek(out var first) && now - first >= TimeSpan.FromMinutes(1)) {
                calls.Dequeue();
            }

            if (calls.Count >= PerMinute) {
                return false;
            }

            calls.Enqueue(now);

            return true;
        }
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

    private readonly SemaphoreSlim _claims = new(1, 1);

    /// <summary>The votes since the start that came back without a player name, for <c>:habboretros status</c>.</summary>
    public int UnsignedVotes { get; private set; }

    [GeneratedRegex("^[A-Za-z0-9._~-]{1,2048}$")]
    private static partial Regex TokenShape();

    /// <summary>Checks a vote token with HabboRetros and pays the rewards when every reward rule holds.</summary>
    public async ValueTask<VerifyAnswer> VerifyAsync(IPlayer player, string token)
    {
        var current = config.Current;

        if (!current.Connection.IsComplete) {
            return VerifyAnswer.Refused(VoteOutcome.NotConfigured);
        }

        if (!TokenShape().IsMatch(token)) {
            return VerifyAnswer.Refused(VoteOutcome.Invalid);
        }

        if (!throttle.Take(player.Id)) {
            return VerifyAnswer.Refused(VoteOutcome.SlowDown);
        }

        var reply = await api.VerifyAsync(current.Connection, token);

        if (reply.Value is not { } verdict) {
            return VerifyAnswer.Refused(reply.Failure switch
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
            return VerifyAnswer.Refused(outcome);
        }

        var votedAt = vote!.VotedAt ?? state.Now;
        var nextVoteAt = NextVoteAt(vote, votedAt);
        var streakDay = await ClaimAsync(player, vote, votedAt, nextVoteAt, current.GraceHours);

        if (streakDay == 0) {
            return VerifyAnswer.Refused(VoteOutcome.AlreadyRewarded);
        }

        var bonusRewards = current.BonusFor(streakDay);
        var (everyVote, everyVoteSettled) = await GrantAsync(player, vote.Id, current.EveryVote);
        var (bonus, bonusSettled) = await GrantAsync(player, vote.Id, bonusRewards);

        if (everyVoteSettled + bonusSettled == current.EveryVote.Count + bonusRewards.Count) {
            var row = await storage.Table<VoteRow>().GetAsync(vote.Id);

            if (row != null) {
                row.Rewarded = true;
                await storage.Table<VoteRow>().UpsertAsync(row);
            }
        }

        sessions.Voted(player.Id, nextVoteAt);
        log.Info($"{player.Name} voted on HabboRetros (vote {vote.Id}, streak day {streakDay}).");
        await state.SendAsync(player);

        return new VerifyAnswer(VoteOutcome.Granted, everyVote, bonus, streakDay, nextVoteAt);
    }

    /// <summary>
    /// Writes the vote row before any reward, so a second verify of the same vote id finds it and pays nothing.
    /// Returns the streak day, or 0 when the vote id has paid already.
    /// </summary>
    private async ValueTask<int> ClaimAsync(IPlayer player, ApiVote vote, DateTime votedAt, DateTime nextVoteAt, int graceHours)
    {
        await _claims.WaitAsync();

        try {
            var streakDay = 0;
            await storage.TransactionAsync(async tables =>
            {
                var votes = tables.Table<VoteRow>();

                if (await votes.GetAsync(vote.Id) is { } known && (known.Rewarded || known.Status == "counted")) {
                    return;
                }

                var row = await tables.Table<PlayerRow>().GetAsync(player.Id) ?? new PlayerRow { PlayerId = player.Id };
                streakDay = Streak.Next(row.Streak, row.LastVoteAt, votedAt, graceHours);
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
            });

            return streakDay;
        }
        finally {
            _claims.Release();
        }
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

    /// <summary>
    /// Pays each reward once. Currency, furni and badges use a key that the emulator keeps for ever; effects have no such key.
    /// Returns the rewards that were paid now, and how many rewards are settled: paid now or paid before.
    /// </summary>
    private async ValueTask<(IReadOnlyList<RewardLine> Paid, int Settled)> GrantAsync(IPlayer player, string voteId, IReadOnlyList<Reward> rewards)
    {
        var paid = new List<RewardLine>();
        var settled = 0;

        foreach (var reward in rewards) {
            var line = reward.Line;
            var once = OnceKey.Forever($"vote:{voteId}:{reward.Id}");

            try {
                var result = line.Kind switch
                {
                    RewardKind.Currency => await players.Actions.GiveCurrencyAsync(player.Id, new Currency(line.Currency), line.Amount, once),
                    RewardKind.Furni => await players.Actions.GiveFurniAsync(player.Id, line.FurniId, line.Amount, once),
                    RewardKind.Badge => await players.Actions.GiveBadgeAsync(player.Id, line.Badge, OnceKey.Forever($"badge:{player.Id}:{line.Badge}")),
                    _ => await GiveEffectAsync(player.Id, line),
                };

                settled++;

                if (result == GrantResult.Done) {
                    paid.Add(line);
                }
            }
            catch (PluginCallException e) {
                log.Warning($"The reward {reward.Id} of vote {voteId} for {player.Name} failed: {e.Message}");
            }
        }

        return (paid, settled);
    }

    private async ValueTask<GrantResult> GiveEffectAsync(PlayerId player, RewardLine line)
    {
        await players.Actions.GiveEffectAsync(player, line.EffectId, TimeSpan.FromSeconds(line.EffectSeconds));

        return GrantResult.Done;
    }
}

public sealed class VoteHandlers(Votes votes, ConfigStore config, TimeProvider clock) : IRequestHandler<LinkRequest, LinkAnswer>, IRequestHandler<VerifyRequest, VerifyAnswer>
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

    public ValueTask<VerifyAnswer> HandleAsync(VerifyRequest request, MessageContext context) => votes.VerifyAsync(context.Player, request.Token);
}
