using Plus.Plugin;

namespace HabboRetros;

/// <summary>What HabboRetros said about today's vote of a player. It holds for the connection that asked only.</summary>
public sealed record WebsiteAnswer(CheckReply Reply, Connection Connection);

/// <summary>
/// Asks HabboRetros at login whether a player has a vote that did not come back to the hotel. The call runs beside the plugin's queue, so a slow
/// HabboRetros never holds up a verify. An answer is kept for a few minutes. After a failed call no call goes out for a minute.
/// At most 60 calls go out a minute, so verify keeps half of the 120 calls a minute of the API key.
/// </summary>
public sealed class WebsiteChecks(HabboRetrosApi api, IPluginQueue queue, TimeProvider clock)
{
    private const int PerMinute = 60;
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1);

    // A call ends on another thread than the queue.
    private readonly Lock _lock = new();
    private readonly Dictionary<PlayerId, (WebsiteAnswer Answer, DateTimeOffset At)> _answers = [];
    private readonly Queue<DateTimeOffset> _calls = new();
    private readonly List<Task> _running = [];
    private DateTimeOffset _pausedUntil;

    /// <summary>The answer for the player from the last few minutes over this connection, or null.</summary>
    public WebsiteAnswer? Known(PlayerId player, Connection connection)
    {
        var now = clock.GetUtcNow();

        lock (_lock) {
            foreach (var old in _answers.Where(pair => now - pair.Value.At >= Kept).Select(pair => pair.Key).ToList()) {
                _answers.Remove(old);
            }

            return _answers.TryGetValue(player, out var known) && known.Answer.Connection == connection ? known.Answer : null;
        }
    }

    /// <summary>Forgets the answer about this vote, because a vote token said more about it.</summary>
    public void Forget(PlayerId player, string voteId)
    {
        lock (_lock) {
            if (_answers.TryGetValue(player, out var known) && known.Answer.Reply.VoteId == voteId) {
                _answers.Remove(player);
            }
        }
    }

    /// <summary>Forgets that the player did not vote, because the player opens the vote page now.</summary>
    public void ForgetNoVote(PlayerId player)
    {
        lock (_lock) {
            if (_answers.TryGetValue(player, out var known) && !known.Answer.Reply.Voted) {
                _answers.Remove(player);
            }
        }
    }

    /// <summary>
    /// Starts a check, unless checks pause or the calls of this minute are used up. When the player voted, <paramref name="voted"/>
    /// runs on the plugin's queue with the answer. Nothing changes when the player did not vote.
    /// </summary>
    public void Start(PlayerId player, Connection connection, Func<WebsiteAnswer, ValueTask> voted)
    {
        var now = clock.GetUtcNow();

        lock (_lock) {
            while (_calls.TryPeek(out var first) && now - first >= TimeSpan.FromMinutes(1)) {
                _calls.Dequeue();
            }

            if (now < _pausedUntil || _calls.Count >= PerMinute) {
                return;
            }

            _calls.Enqueue(now);
            _running.RemoveAll(task => task.IsCompleted);
            _running.Add(Task.Run(() => RunAsync(player, connection, voted)));
        }
    }

    public Task IdleAsync()
    {
        lock (_lock) {
            return Task.WhenAll(_running);
        }
    }

    private async Task RunAsync(PlayerId player, Connection connection, Func<WebsiteAnswer, ValueTask> voted)
    {
        var answer = await api.CheckAsync(connection, SignedUser.ValueOf(player));
        var known = answer.Value is { } reply ? new WebsiteAnswer(reply, connection) : null;

        lock (_lock) {
            if (known == null) {
                if (answer.Failure == ApiFailure.Unreachable) {
                    _pausedUntil = clock.GetUtcNow() + Pause;
                }

                return;
            }

            _answers[player] = (known, clock.GetUtcNow());
        }

        if (known.Reply.Voted) {
            queue.Post(_ => voted(known));
        }
    }
}
