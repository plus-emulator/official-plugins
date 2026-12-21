using Plus.Plugin;

namespace HabboRetros;

/// <summary>What the plugin knows of one client session of a player. It lives in memory only and ends at logout.</summary>
public sealed class Session(DateTime started)
{
    public DateTime Started { get; } = started;

    public DateTime NextVoteAt { get; set; }

    public bool Snoozed { get; set; }

    public bool Alerted { get; set; }
}

/// <summary>The client sessions of the players who are online. Several threads may use it, so it locks.</summary>
public sealed class Sessions
{
    private readonly Dictionary<PlayerId, Session> _sessions = [];
    private readonly Lock _lock = new();

    public Session Start(PlayerId player, DateTime now, DateTime nextVoteAt)
    {
        lock (_lock) {
            return _sessions[player] = new Session(now) { NextVoteAt = nextVoteAt };
        }
    }

    public Session? Current(PlayerId player)
    {
        lock (_lock) {
            return _sessions.GetValueOrDefault(player);
        }
    }

    public void End(PlayerId player)
    {
        lock (_lock) {
            _sessions.Remove(player);
        }
    }

    public void Snooze(PlayerId player)
    {
        lock (_lock) {
            if (_sessions.TryGetValue(player, out var session)) {
                session.Snoozed = true;
            }
        }
    }

    public void Voted(PlayerId player, DateTime nextVoteAt)
    {
        lock (_lock) {
            if (_sessions.TryGetValue(player, out var session)) {
                session.NextVoteAt = nextVoteAt;
                session.Alerted = false;
            }
        }
    }

    /// <summary>The players whose next vote time passed during this session, and who were not told yet. They are marked as told.</summary>
    public IReadOnlyList<PlayerId> TakeDue(DateTime now)
    {
        lock (_lock) {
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
}

/// <summary>Builds and sends the state message of the vote window, the toolbar icon and the popup.</summary>
public sealed class PlayerState(ConfigStore config, IStorage storage, IClientMessages client, IPlayers players, TimeProvider clock, IPluginLog log)
{
    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async ValueTask<PlayerRow> RowAsync(PlayerId player) => await storage.Table<PlayerRow>().GetAsync(player) ?? new PlayerRow { PlayerId = player };

    public static DateTime Later(DateTime saved, DateTime? website) => website is { } other && other > saved ? other : saved;

    /// <param name="website">What HabboRetros said about a vote on its website, when the plugin asked.</param>
    /// <param name="login">Decides the popup. The daily popup counts as shown when it is sent.</param>
    public async ValueTask<StateMessage> BuildAsync(IPlayer player, CheckReply? website = null, bool login = false)
    {
        var current = config.Current;
        var row = await RowAsync(player.Id);
        var now = Now;
        var nextVoteAt = Later(row.NextVoteAt, website is { Voted: true } ? website.NextVoteAt : null);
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
            configured && await IsUncollectedAsync(website));
    }

    /// <summary>A vote of the player that HabboRetros counts, and that never paid here, such as after a lost vote token.</summary>
    private async ValueTask<bool> IsUncollectedAsync(CheckReply? website) =>
        website is { Voted: true, VoteId.Length: > 0 } && website.Status != "rejected" && await storage.Table<VoteRow>().GetAsync(website.VoteId) is not { Status: "counted" };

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
    /// Sends the state at once. A vote on the website of HabboRetros only changes what the window shows, never a reward, so
    /// the check of HabboRetros may come later and send the state again.
    /// </summary>
    public async ValueTask HandleAsync(ClientPartReady e, EventContext context)
    {
        var player = e.Player;
        var row = await state.RowAsync(player.Id);
        var known = checks.Known(player.Id);
        var session = sessions.Start(player.Id, state.Now, PlayerState.Later(row.NextVoteAt, known?.NextVoteAt));
        await client.SendAsync(player, await state.BuildAsync(player, known, login: true));
        await votes.PayOwedAsync(player);
        var connection = config.Current.Connection;

        if (known != null || !connection.IsComplete || state.Now < row.NextVoteAt) {
            return;
        }

        var user = SignedUser.Create(player.Name, connection.Slug, connection.Secret, clock.GetUtcNow());
        checks.Start(player.Id, connection, user, async reply =>
        {
            if (sessions.Current(player.Id) != session || players.Find(player.Id) is not { } online || !client.IsReady(online)) {
                return;
            }

            sessions.Voted(player.Id, PlayerState.Later(row.NextVoteAt, reply.NextVoteAt));
            await client.SendAsync(online, await state.BuildAsync(online, reply));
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
