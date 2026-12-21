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

    public void Start(PlayerId player, DateTime now, DateTime nextVoteAt)
    {
        lock (_lock) {
            _sessions[player] = new Session(now) { NextVoteAt = nextVoteAt };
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

    /// <param name="websiteNextVoteAt">The next vote time that HabboRetros knows from a vote outside the hotel.</param>
    /// <param name="login">Decides the popup. The daily popup counts as shown when it is sent.</param>
    public async ValueTask<StateMessage> BuildAsync(IPlayer player, DateTime? websiteNextVoteAt = null, bool login = false)
    {
        var current = config.Current;
        var row = await RowAsync(player.Id);
        var now = Now;
        var nextVoteAt = websiteNextVoteAt is { } website && website > row.NextVoteAt ? website : row.NextVoteAt;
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
            current.HotelName);
    }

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
    HabboRetrosApi api,
    IClientMessages client,
    Votes votes,
    TimeProvider clock) : IEventHandler<ClientPartReady>, IEventHandler<PlayerLoggedOut>, IMessageHandler<SnoozeMessage>
{
    public async ValueTask HandleAsync(ClientPartReady e, EventContext context)
    {
        var row = await state.RowAsync(e.Player.Id);
        var website = await WebsiteNextVoteAtAsync(e.Player, row);
        sessions.Start(e.Player.Id, state.Now, website is { } next && next > row.NextVoteAt ? next : row.NextVoteAt);
        await client.SendAsync(e.Player, await state.BuildAsync(e.Player, website, login: true));
        await votes.PayOwedAsync(e.Player);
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

    /// <summary>A vote on the website of HabboRetros hides the popup. It only changes what the window shows, never a reward.</summary>
    private async ValueTask<DateTime?> WebsiteNextVoteAtAsync(IPlayer player, PlayerRow row)
    {
        var current = config.Current;

        if (!current.Connection.IsComplete || state.Now < row.NextVoteAt) {
            return null;
        }

        var user = SignedUser.Create(player.Name, current.Connection.Slug, current.Connection.Secret, clock.GetUtcNow());
        var check = await api.CheckAsync(current.Connection, user);

        return check.Value is { Voted: true, NextVoteAt: { } next } && next > state.Now ? next : null;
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
