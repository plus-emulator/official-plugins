using Plus.Plugin;

namespace HabboRetros;

/// <summary>What the plugin knows of one client session of a player. It lives in memory only and ends at logout.</summary>
public sealed class Session(DateTime started)
{
    public string Id { get; } = Guid.NewGuid().ToString("N");

    public DateTime Started { get; } = started;

    public DateTime NextVoteAt { get; set; }

    public bool Snoozed { get; set; }

    public bool Alerted { get; set; }

    /// <summary>The last answer of HabboRetros about a vote on its website.</summary>
    public WebsiteAnswer? Website { get; set; }

    /// <summary>The vote on the website, until the player can vote again or the owner changes the connection.</summary>
    public CheckReply? WebsiteVote(Connection connection, DateTime now) =>
        Website is { Reply.Voted: true } known && known.Connection == connection && !(known.Reply.NextVoteAt <= now) ? known.Reply : null;
}

/// <summary>The client sessions of the players who are online.</summary>
public sealed class Sessions
{
    private readonly Dictionary<PlayerId, Session> _sessions = [];

    public Session Start(PlayerId player, DateTime now, DateTime nextVoteAt) => _sessions[player] = new Session(now) { NextVoteAt = nextVoteAt };

    public Session? Current(PlayerId player) => _sessions.GetValueOrDefault(player);

    public void End(PlayerId player) => _sessions.Remove(player);

    public void Snooze(PlayerId player)
    {
        if (_sessions.TryGetValue(player, out var session)) {
            session.Snoozed = true;
        }
    }

    public void Voted(PlayerId player, DateTime nextVoteAt)
    {
        if (_sessions.TryGetValue(player, out var session)) {
            session.NextVoteAt = nextVoteAt;
            session.Alerted = false;
        }
    }

    /// <summary>A vote token said how this vote ended, so the older answer about it is out of date.</summary>
    public void Settle(PlayerId player, string voteId)
    {
        if (_sessions.TryGetValue(player, out var session) && session.Website?.Reply.VoteId == voteId) {
            session.Website = null;
        }
    }

    /// <summary>The players whose next vote time passed during this session, and who were not told yet. They are marked as told.</summary>
    public IReadOnlyList<PlayerId> TakeDue(DateTime now)
    {
        var due = _sessions
            .Where(pair => !pair.Value.Snoozed && !pair.Value.Alerted && pair.Value.NextVoteAt > pair.Value.Started && pair.Value.NextVoteAt <= now)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var player in due) {
            _sessions[player].Alerted = true;
        }

        return due;
    }
}

/// <summary>Builds and sends the state message of the vote window, the toolbar icon and the popup.</summary>
public sealed class PlayerState(ConfigStore config, IStorage storage, IClientMessages client, IPlayers players, Sessions sessions, TimeProvider clock, IPluginLog log)
{
    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async ValueTask<PlayerRow> RowAsync(PlayerId player) => await storage.Table<PlayerRow>().GetAsync(player) ?? new PlayerRow { PlayerId = player };

    public static DateTime Later(DateTime saved, DateTime? website) => website is { } other && other > saved ? other : saved;

    /// <param name="login">Decides the popup. The daily popup counts as shown when it is sent.</param>
    public async ValueTask<StateMessage> BuildAsync(IPlayer player, bool login = false)
    {
        var current = config.Current;
        var row = await RowAsync(player.Id);
        var now = Now;
        var website = sessions.Current(player.Id)?.WebsiteVote(current.Connection, now);
        var nextVoteAt = Later(row.NextVoteAt, website?.NextVoteAt);
        var configured = current.Connection.IsComplete;
        var canVote = configured && now >= nextVoteAt;
        var streak = Streak.IsAlive(row.Streak, row.LastVoteAt, now, current.GraceHours) ? row.Streak : 0;
        var popup = false;

        if (login && canVote) {
            var today = now.ToString("yyyy-MM-dd");
            popup = current.Popup switch
            {
                PopupMode.EveryLogin => true,
                PopupMode.Daily => row.LastPopupDay != today,
                _ => false,
            };

            if (popup && current.Popup == PopupMode.Daily) {
                row.LastPopupDay = today;
                await storage.Table<PlayerRow>().UpsertAsync(row);
            }
        }

        return new StateMessage(
            configured,
            canVote,
            canVote ? DateTime.UnixEpoch : nextVoteAt,
            streak,
            row.BestStreak,
            streak + 1,
            current.EveryVote.Select(reward => reward.Line).ToList(),
            current.Milestones,
            popup,
            current.PopupDelaySeconds,
            current.OpenIn,
            current.Toolbar,
            current.HotelName,
            configured && await IsUncollectedAsync(website),
            sessions.Current(player.Id)?.Id ?? "");
    }

    /// <summary>
    /// A vote of the player that HabboRetros counts, and that never paid here, such as after a lost vote token.
    /// A vote whose token was used already, or that a vote token showed as rejected, cannot pay any more.
    /// </summary>
    private async ValueTask<bool> IsUncollectedAsync(CheckReply? website) =>
        website is { VoteId.Length: > 0 } && website.Status != "rejected"
        && await storage.Table<VoteRow>().GetAsync(website.VoteId) is not { Status: "counted" or "rejected" or VoteRow.Used };

    public async ValueTask SendAsync(IPlayer player)
    {
        if (client.IsReady(player)) {
            await client.SendAsync(player, await BuildAsync(player));
        }
    }

    /// <summary>After the owner changed the settings, every open client part shows the new rewards.</summary>
    public async ValueTask SendAllAsync()
    {
        foreach (var player in players.Online.Where(client.IsReady).ToList()) {
            try {
                await SendAsync(player);
            }
            catch (PluginCallException e) {
                log.Debug($"Skipped {player.Name}: {e.Message}");
            }
        }
    }
}

public sealed class PlayerHandlers(
    PlayerState state,
    Sessions sessions,
    ConfigStore config,
    WebsiteChecks checks,
    IClientMessages client,
    IPlayers players,
    Votes votes,
    TimeProvider clock) : IEventHandler<ClientPartReady>, IEventHandler<PlayerLoggedOut>, IMessageHandler<SnoozeMessage>
{
    /// <summary>
    /// Sends the state at once. The check for a vote that did not come back to the hotel may take longer. It pays that vote and
    /// sends the state again.
    /// </summary>
    public async ValueTask HandleAsync(ClientPartReady e, EventContext context)
    {
        var player = e.Player;
        var row = await state.RowAsync(player.Id);
        var connection = config.Current.Connection;
        var known = checks.Known(player.Id, connection);
        var session = sessions.Start(player.Id, state.Now, PlayerState.Later(row.NextVoteAt, known?.Reply.NextVoteAt));
        session.Website = known;
        await client.SendAsync(player, await state.BuildAsync(player, login: true));
        await votes.PayOwedAsync(player);

        if (known != null) {
            await votes.CollectAsync(player, known.Reply);

            return;
        }

        // The next vote time alone does not say that the last vote was paid.
        if (!connection.IsComplete || (state.Now < row.NextVoteAt && state.Now - row.LastVoteAt < Votes.Every)) {
            return;
        }

        checks.Start(player.Id, connection, async answer =>
        {
            if (sessions.Current(player.Id) != session || config.Current.Connection != connection || players.Find(player.Id) is not { } online || !client.IsReady(online)) {
                return;
            }

            session.Website = answer;
            sessions.Voted(player.Id, PlayerState.Later(row.NextVoteAt, answer.Reply.NextVoteAt));

            if (!await votes.CollectAsync(online, answer.Reply)) {
                await client.SendAsync(online, await state.BuildAsync(online));
            }
        });
    }

    public ValueTask HandleAsync(PlayerLoggedOut e, EventContext context)
    {
        sessions.End(e.Player.Id);

        return ValueTask.CompletedTask;
    }

    public ValueTask HandleAsync(SnoozeMessage message, MessageContext context)
    {
        sessions.Snooze(context.Player.Id);

        return ValueTask.CompletedTask;
    }
}

/// <summary>Tells a player with a bubble when they can vote again during their session.</summary>
[Schedule("00:01:00")]
public sealed class VoteAgainAlerts(Sessions sessions, ConfigStore config, PlayerState state, IPlayers players, ITexts<HabboRetrosTexts> texts, IPluginLog log) : IScheduledJob
{
    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        var current = config.Current;
        var due = sessions.TakeDue(state.Now);

        if (!current.BubbleAlert || !current.Connection.IsComplete) {
            return;
        }

        foreach (var id in due) {
            if (players.Find(id) is not { IsOnline: true } player) {
                continue;
            }

            try {
                await player.BubbleAsync(texts.Value.VoteAgain.Format(new { hotel = current.HotelName == "" ? texts.Value.TheHotel : current.HotelName }));
                await state.SendAsync(player);
            }
            catch (PluginCallException e) {
                log.Debug($"Skipped {player.Name}: {e.Message}");
            }
        }
    }
}
