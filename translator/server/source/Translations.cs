using Plus.Plugin;

namespace Translator;

/// <summary>
/// Sends each chat line to the players who heard it and read another language. The calls to Azure run beside the plugin's queue,
/// so a slow Azure never holds up the chat. Everything else, and every field, belongs to the queue.
/// </summary>
[Schedule("00:00:15")]
public sealed class Translations(
    CurrentConfig config,
    AzureTranslator azure,
    TranslationCache cache,
    Budget budget,
    ServiceHealth health,
    Picks picks,
    IPlayers players,
    IClientMessages client,
    ClientSender sender,
    IWordFilter filter,
    IPluginQueue queue,
    TimeProvider clock,
    IPluginLog log) : IEventHandler<PlayerChatted>, IScheduledJob
{
    /// <summary>A setting value from this length on can be a key that is in the wrong setting, so it must not reach the log.</summary>
    private const int ShortestSecret = 32;

    /// <summary>Added to the timeout of a call. The chat has moved on when a translation comes later than that after its line.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(1);

    /// <summary>The word filter takes no more readers in one call.</summary>
    private const int MostReaders = 500;

    private static readonly TimeSpan LanguagesRetry = TimeSpan.FromMinutes(1);

    /// <summary>A line for the players who read the same language.</summary>
    /// <param name="At">When the line came in, as a timestamp of the clock.</param>
    /// <param name="Spoken">The language of the speaker at that time.</param>
    private sealed record Delivery(PlayerChatted Chat, long At, string Spoken, LineKey Key, IReadOnlyList<IPlayer> Listeners);

    // The key of each running call, with the deliveries that wait for its answer.
    private readonly Dictionary<LineKey, List<Delivery>> _underWay = [];
    private readonly RareWarning _filterWarning = new(clock, log);
    private Connection? _connection;
    private string? _languagesFrom;

    // A timestamp of the clock. Null while Azure is asked and after it gave its languages.
    private long? _languagesFailedAt;
    private IReadOnlyList<string> _droppedCodes = [];
    private readonly SideWork _work = new();

    /// <summary>Ends when every line and call is done, with the parts that the plugin's queue still has to run.</summary>
    public Task IdleAsync() => _work.IdleAsync();

    /// <summary>Does again what did not work: the question for the languages, and a state that did not reach a player.</summary>
    public ValueTask RunAsync(CancellationToken cancellation) => RefreshAsync();

    /// <summary>Follows the settings: at the start, after a change of the owner and when Azure named its languages.</summary>
    public async ValueTask RefreshAsync()
    {
        if (sender.IsStopped) {
            return;
        }

        var now = config.Value;

        if (now.Connection != _connection) {
            _connection = now.Connection;
            health.Reset();
        }

        if (now.ServiceConnection is { } connection
            && (connection.Endpoint != _languagesFrom || _languagesFailedAt is { } failedAt && clock.GetElapsedTime(failedAt) >= LanguagesRetry)) {
            _languagesFrom = connection.Endpoint;
            _languagesFailedAt = null;
            _work.Run(() => AskLanguagesAsync(connection));
        }

        if (now.DroppedCodes.Except(_droppedCodes).ToList() is { Count: > 0 } dropped) {
            log.Warning(LineText.Clean($"The settings languages and hotel_language have codes that Azure Translator does not know. Players cannot pick them: {string.Join(", ", dropped.Select(Shown))}"));
        }

        _droppedCodes = now.DroppedCodes;
        await picks.AnnounceAsync();
    }

    public ValueTask HandleAsync(PlayerChatted e, EventContext context)
    {
        var line = HearAsync(e);
        _work.Add(line);

        return new ValueTask(line);
    }

    private async Task HearAsync(PlayerChatted e)
    {
        var (now, at) = (config.Value, clock.GetTimestamp());

        if (now.ChatConnection is not { } connection || !LineText.HasWords(e.Text)) {
            return;
        }

        var (line, spoken) = (LineText.OneSpaced(e.Text), now.LanguageOf(e.Player));
        var heard = e.HeardBy.Where(id => e.Kind != ChatKind.Whisper || id == e.Target?.Id).Select(players.Find).OfType<IPlayer>()
            .Where(player => Listens(player, e))
            .GroupBy(now.LanguageOf)
            .Where(group => !LineText.SameLanguage(group.Key, spoken))
            .Select(group => new Delivery(e, at, spoken, new LineKey(line, group.Key), group.ToList()))
            .ToList();

        if (heard.Count == 0 || await HiddenAsync(e.Text, heard.SelectMany(delivery => delivery.Listeners)) is not { } hidden) {
            return;
        }

        // Changes of the players that came during the call wait in the queue, so the rest goes behind them.
        _work.Add(InQueueAsync(() => TranslateAsync(connection, heard, hidden)));
    }

    /// <summary>Gives the line to the players who still need its translation: from memory, or else from Azure.</summary>
    /// <param name="hidden">The line as the listeners see it who hide a word of it. They get no translation.</param>
    private async ValueTask TranslateAsync(Connection connection, List<Delivery> heard, Dictionary<PlayerId, string> hidden)
    {
        var (now, speaker, line) = (config.Value, heard[0].Chat.Player.Id, heard[0].Key.Line);
        var known = new List<(Delivery Delivery, Translation? Translation)>();
        var unknown = new List<Delivery>();

        foreach (var delivery in heard.Select(delivery => delivery with { Listeners = delivery.Listeners.Where(player => !hidden.ContainsKey(player.Id) && Needs(player, delivery)).ToList() })) {
            if (delivery.Listeners.Count == 0 || now.ChatConnection != connection) {
                continue;
            }

            if (cache.TryGet(delivery.Key, out var translation)) {
                known.Add((delivery, translation));
            }
            else if (_underWay.TryGetValue(delivery.Key, out var waiting)) {
                waiting.Add(delivery);
            }
            else {
                unknown.Add(delivery);
            }
        }

        // The call goes out first, so the answers from memory do not hold it up.
        if (unknown.Count > 0 && health.Pause == null && budget.Reserve(speaker, line.Length, unknown.Count) is { } reservation) {
            foreach (var delivery in unknown) {
                _underWay[delivery.Key] = [delivery];
            }

            var keys = unknown.Select(delivery => delivery.Key).ToList();
            _work.Run(() => AskAsync(connection, line, keys, reservation, now.Timeout));
        }

        await EndWaitAsync(heard, hidden);
        await Task.WhenAll(known.Select(answer => DeliverAsync(answer.Delivery, answer.Translation)));
    }

    /// <summary>Runs work as a new item of the plugin's queue, behind everything that waits there.</summary>
    /// <returns>A task that ends after the work. An item of the queue must not wait for it.</returns>
    private Task InQueueAsync(Func<ValueTask> work)
    {
        // The queue can be gone after the stop.
        if (sender.IsStopped) {
            return Task.CompletedTask;
        }

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Post(async _ =>
        {
            try {
                await work();
            }
            finally {
                done.SetResult();
            }
        });

        return done.Task;
    }

    private static string Shown(string code) => code.Length < ShortestSecret ? code : $"a text of {code.Length} characters";

    /// <summary>A player or the owner can change all of this while the plugin waits.</summary>
    private bool Needs(IPlayer player, Delivery delivery)
    {
        var (now, speaker, language) = (config.Value, delivery.Chat.Player, delivery.Key.Language);

        // The data of a player is gone after the logout.
        return Listens(player, delivery.Chat) && now.LanguageOf(player) == language && !LineText.SameLanguage(language, speaker.IsOnline ? now.LanguageOf(speaker) : delivery.Spoken);
    }

    private bool Listens(IPlayer player, PlayerChatted chat)
    {
        var now = config.Value;

        return !sender.IsStopped && now.ChatConnection != null && (chat.Kind != ChatKind.Whisper || now.TranslateWhispers)
            && player.Id != chat.Player.Id && player.IsOnline && player.RoomId == chat.RoomId && !player.IsIdle && client.IsReady(player) && player.Data<Choice>().Chat;
    }

    private async Task AskLanguagesAsync(Connection connection)
    {
        if (sender.IsStopped) {
            return;
        }

        var codes = await azure.LanguagesAsync(connection);
        queue.Post(_ =>
        {
            // The owner can set another endpoint while the call runs.
            if (connection.Endpoint != _languagesFrom) {
                return ValueTask.CompletedTask;
            }

            if (codes == null) {
                _languagesFailedAt = clock.GetTimestamp();

                return ValueTask.CompletedTask;
            }

            config.Limit(codes);

            return RefreshAsync();
        });
    }

    private async Task AskAsync(Connection connection, string line, List<LineKey> keys, Reservation reservation, TimeSpan timeout)
    {
        var reply = reservation.TryTake()
            ? await azure.TranslateAsync(connection, line, keys.Select(key => key.Language).ToList(), timeout)
            : TranslateReply.Unsent;
        reservation.Answer(reply);
        await InQueueAsync(() => FinishAsync(connection, keys, reservation, reply));
    }

    private async ValueTask FinishAsync(Connection connection, List<LineKey> keys, Reservation reservation, TranslateReply reply)
    {
        budget.Settle(reservation, reply);

        // An answer to an old key says nothing about the new one.
        if (connection == config.Value.Connection) {
            health.Record(reply);
        }

        var deliveries = new List<Task>();

        foreach (var key in keys) {
            _underWay.Remove(key, out var waiting);

            if (reply.Texts.TryGetValue(key.Language, out var text)) {
                var translation = Translation.Of(key.Line, key.Language, reply.DetectedLanguage, text);
                cache.Add(key, translation);
                deliveries.AddRange(waiting!.Select(delivery => DeliverAsync(delivery, translation)));
            }
            else if (reply.Result == CallResult.Refused && keys.Count == 1) {
                // One bad language refuses a call for several, so only a call for one language says something about the line.
                cache.Add(key, null);
            }
        }

        await Task.WhenAll(deliveries);
    }

    private async Task DeliverAsync(Delivery delivery, Translation? translation)
    {
        var now = config.Value;
        var chat = delivery.Chat;

        if (translation == null || clock.GetElapsedTime(delivery.At) > now.Timeout + Grace) {
            return;
        }

        var listeners = delivery.Listeners.Where(player => Needs(player, delivery)).ToList();

        if (listeners.Count == 0) {
            return;
        }

        FilteredText filtered;

        try {
            filtered = await filter.CheckAsync(translation.Text, chat.Kind == ChatKind.Whisper ? null : chat.RoomId);
        }
        catch (PluginCallException) {
            _filterWarning.Write($"The word filter could not check a translation to {delivery.Key.Language}, so nobody got it. The log shows this at most once a minute.");

            return;
        }

        var text = LineText.Clean(filtered.Text);

        if (filtered.HasBannedWord || !LineText.IsVisible(text) || await HiddenAsync(text, listeners) is not { } hidden) {
            return;
        }

        // The changes that came during the calls go first, as for the line.
        _work.Add(InQueueAsync(() => SendAsync(delivery with { Listeners = listeners }, now.ChatConnection, text, hidden, translation.From)));
    }

    /// <param name="connection">The Azure of the settings when the check of the translation began.</param>
    private async ValueTask SendAsync(Delivery delivery, Connection? connection, string text, Dictionary<PlayerId, string> hidden, string from)
    {
        if (config.Value.ChatConnection != connection) {
            return;
        }

        var chat = delivery.Chat;

        foreach (var player in delivery.Listeners.Where(player => Needs(player, delivery))) {
            // The text can be longer after a word is hidden.
            var shown = LineText.Clean(hidden.GetValueOrDefault(player.Id, text));
            await sender.TrySendAsync(player, new LineMessage(chat.Player.Id, chat.RoomId, chat.Kind, chat.Text, shown, from));
        }
    }

    /// <summary>
    /// Sends the line without a translation to the listeners who hide a word of it. It goes out before any translation of a later line,
    /// so that the client does not put that one in the place of this line when both look the same.
    /// </summary>
    /// <param name="hidden">The line as these listeners see it.</param>
    private async Task EndWaitAsync(List<Delivery> heard, Dictionary<PlayerId, string> hidden)
    {
        foreach (var delivery in heard) {
            var chat = delivery.Chat;

            foreach (var player in delivery.Listeners.Where(player => hidden.ContainsKey(player.Id) && Needs(player, delivery))) {
                await sender.TrySendAsync(player, new LineMessage(chat.Player.Id, chat.RoomId, chat.Kind, hidden[player.Id], "", ""));
            }
        }
    }

    /// <summary>The text as the readers see it who hide a word of it with their own word filter, or null when the hotel does not answer.</summary>
    private async Task<Dictionary<PlayerId, string>?> HiddenAsync(string text, IEnumerable<IPlayer> readers)
    {
        try {
            var answers = await Task.WhenAll(readers.Select(player => player.Id).Chunk(MostReaders).Select(some => filter.HideForAsync(text, some).AsTask()));

            return answers.SelectMany(answer => answer).ToDictionary();
        }
        catch (PluginCallException) {
            _filterWarning.Write("The own word filters of players could not check a line or its translation, so these players got no translation. The log shows this at most once a minute.");

            return null;
        }
    }
}
