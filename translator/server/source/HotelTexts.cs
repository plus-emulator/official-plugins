using Plus.Plugin;

namespace Translator;

/// <summary>
/// Translates the texts of the hotel for players who read another language than the hotel has. A player asks with the hash of a text.
/// A text that has no saved translation waits for the next run of the job, which sends the waiting texts to Azure together.
/// The calls run beside the plugin's queue. Every field belongs to the queue.
/// </summary>
[Schedule("00:00:00.250")]
public sealed class HotelTexts(
    CurrentConfig config,
    KnownTexts known,
    KeptAsks kept,
    AzureTranslator azure,
    Budget budget,
    ServiceHealth health,
    IStorage storage,
    IClientMessages client,
    ClientSender sender,
    IPluginQueue queue,
    TimeProvider clock,
    IPluginLog log) : IMessageHandler<TextsAskMessage>, IScheduledJob
{
    private const int MostHashes = 300;
    private const int MostTextsInCall = 100;
    private const int MostCharactersInCall = 10_000;

    /// <summary>The texts without an answer that the plugin remembers.</summary>
    private const int MostWithoutAnswer = 10_000;

    /// <summary>The texts that wait for a call. They have to fit in the memory of the plugin also when the owner sets no limits.</summary>
    private const int MostWaiting = 5_000;

    /// <summary>Storage answers a query with at most 1 MB, and a row can have 24 KB.</summary>
    private const int RowsInQuery = 40;

    /// <summary>A message is split below the 64 KB that a client part can get.</summary>
    private const int LargestMessage = 47_000;

    /// <summary>The JSON around the text of one answer: its hash and the names of the fields.</summary>
    private const int AnswerBytes = 40;

    /// <summary>Nobody waits for a hotel text as for a chat line, so a call gets more time than one for chat.</summary>
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(5);

    /// <param name="From">The language of the hotel.</param>
    private readonly record struct TextKey(string From, string Language, string Hash)
    {
        public string RowId => $"{From}>{Language}:{Hash}".ToLowerInvariant();
    }

    /// <summary>A text on its way to Azure.</summary>
    /// <param name="html">The text as it goes to Azure.</param>
    /// <param name="payer">The first player who asked. The text counts only in the limit of this player.</param>
    /// <param name="at">When the text began to wait, as a timestamp of the clock.</param>
    private sealed class Outgoing(TextKey key, string source, string html, IPlayer payer, long at)
    {
        /// <summary>The players who asked for the text.</summary>
        public List<IPlayer> Players { get; } = [payer];

        public TextCharge? Charge { get; set; }

        public TextKey Key => key;
        public string Source => source;
        public string Html => html;
        public PlayerId Payer => payer.Id;
        public long At => at;
        public int Characters { get; } = html.Length;
    }

    private readonly SideWork _calls = new();
    private readonly AskLimit _limit = new(clock);
    private readonly PlayerDays _days = new(clock);
    private readonly RareWarning _readWarning = new(clock, log);
    private readonly RareWarning _saveWarning = new(clock, log);
    private readonly RareWarning _callWarning = new(clock, log);

    // Each text that waits for a later job or for the answer of Azure.
    private readonly Dictionary<TextKey, Outgoing> _waiting = [];

    // The part of them that no call has yet, in the order of the asks.
    private List<Outgoing> _next = [];

    // The kept asks that can be handled, found once for each load. The ones of a player who has another language now stay here while texts are read.
    private List<TextAsk> _ready = [];
    private (int Loads, bool IsReading) _readyFor;

    // Azure gave an empty answer to these texts. They do not go there again until the plugin starts again.
    private readonly HashSet<TextKey> _withoutAnswer = [];

    /// <summary>Ends when the downloads and calls that run beside the plugin's queue are done and have handed their results to it.</summary>
    public Task IdleAsync() => Task.WhenAll(known.IdleAsync(), _calls.IdleAsync());

    public async ValueTask HandleAsync(TextsAskMessage message, MessageContext context)
    {
        var (now, player) = (config.Value, context.Player);
        var language = now.LanguageOf(player);

        if (now.TextConnection == null
            || LineText.SameLanguage(language, now.HotelLanguage)
            || message.Hashes.Count > MostHashes
            || !message.Hashes.All(TextHash.IsHash)) {
            return;
        }

        var asks = message.Hashes.Take(_limit.Take(player.Id, message.Hashes.Count, now.PlayerTextsPerMinute))
            .Select(hash => new TextAsk(player, now.HotelLanguage, language, hash))
            .ToList();

        // The first player who asked for a text pays for it, so the kept asks go first as soon as their texts are known.
        if (asks.Count == 0 || await AnswerKeptAsync() is not { } handled) {
            return;
        }

        now = config.Value;

        if (now.TextConnection != null) {
            await AnswerAsync(now, asks.Except(handled).Where(ask => IsWanted(ask, now)).ToList());
        }
    }

    /// <summary>A player can log out or pick another language while an ask is kept, and the owner can change the language of the hotel.</summary>
    private static bool IsWanted(TextAsk ask, Config now) => ask.Player.IsOnline && now.HotelLanguage == ask.From && now.LanguageOf(ask.Player) == ask.Language;

    /// <summary>Answers what is saved, and lets the other texts wait for a call.</summary>
    /// <param name="asks">Each of them is for the languages that the hotel and its player have now.</param>
    /// <returns>False when storage refuses. Then no ask is handled.</returns>
    private async ValueTask<bool> AnswerAsync(Config now, IEnumerable<TextAsk> asks)
    {
        var answers = new List<(TextAsk Ask, string? Source, string Text)>();
        var unanswered = new List<(TextAsk Ask, string Text)>();

        foreach (var ask in asks) {
            if (known.Find(ask.Hash) is { } text) {
                unanswered.Add((ask, text));
            }
            else if (known.IsComplete) {
                answers.Add((ask, null, ""));
            }
            else if (known.IsReading) {
                kept.Keep(ask);
            }
        }

        if (await SavedAsync(unanswered.Select(asked => KeyOf(asked.Ask).RowId).Distinct()) is not { } saved) {
            return false;
        }

        // An earlier ask for the same hash can still be kept, and each hash gets one answer.
        foreach (var ask in answers.Select(answer => answer.Ask).Concat(unanswered.Select(asked => asked.Ask))) {
            kept.Remove(ask);
        }

        var ofPlayers = _next.GroupBy(text => text.Payer).ToDictionary(texts => texts.Key, texts => texts.Sum(text => (long)text.Characters));
        var ofAll = ofPlayers.Values.Sum();

        foreach (var (ask, text) in unanswered) {
            var (key, player) = (KeyOf(ask), ask.Player);

            if (saved.TryGetValue(key.RowId, out var translation)) {
                // The rules can be newer than the row.
                answers.Add((ask, text, HotelText.Check(text, translation) ?? ""));
            }
            else if (_withoutAnswer.Contains(key)) {
                answers.Add((ask, text, ""));
            }
            else if (_waiting.TryGetValue(key, out var waiting)) {
                if (!waiting.Players.Contains(player)) {
                    waiting.Players.Add(player);
                }
            }
            else if (health.Pause == null && _next.Count < MostWaiting) {
                var ofPlayer = ofPlayers.GetValueOrDefault(player.Id);
                var outgoing = new Outgoing(key, text, HotelText.Prepare(text), player, clock.GetTimestamp());

                if (CanGo(outgoing, ofPlayer, now) && budget.FitsTextLimits(ofAll + outgoing.Characters)) {
                    _waiting[key] = outgoing;
                    _next.Add(outgoing);
                    ofPlayers[player.Id] = ofPlayer + outgoing.Characters;
                    ofAll += outgoing.Characters;
                }
            }
        }

        foreach (var own in answers.GroupBy(answer => (answer.Ask.Player, answer.Ask.From, answer.Ask.Language), answer => (answer.Source, new TextAnswer(answer.Ask.Hash, answer.Text)))) {
            await SendAsync(own.Key.Player, own.Key.From, own.Key.Language, own);
        }

        return true;
    }

    private static TextKey KeyOf(TextAsk ask) => new(ask.From, ask.Language, ask.Hash);

    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        if (!known.IsReading) {
            await AnswerKeptAsync();
        }

        SendWaiting();
    }

    /// <summary>Handles the kept asks whose texts are known by now, and all of them when nothing is read any more.</summary>
    /// <returns>The handled asks, or null when storage refuses. Then the others stay kept for a later try.</returns>
    private async ValueTask<IReadOnlyList<TextAsk>?> AnswerKeptAsync()
    {
        if (kept.Count == 0) {
            _ready = [];

            return [];
        }

        var state = (known.Loads, known.IsReading);

        if (state != _readyFor) {
            _ready = kept.For(hash => !state.IsReading || known.Find(hash) != null);
            _readyFor = state;
        }

        var handled = new List<TextAsk>();

        while (true) {
            var now = config.Value;
            var asks = now.TextConnection == null ? [] : _ready.Where(ask => kept.Has(ask) && IsWanted(ask, now)).Take(MostHashes).ToList();

            if (asks.Count == 0) {
                break;
            }

            if (!await AnswerAsync(now, asks)) {
                return null;
            }

            _ready.RemoveAll(asks.ToHashSet().Contains);
            handled.AddRange(asks);
        }

        if (!state.IsReading) {
            kept.Clear();
        }

        return handled;
    }

    /// <summary>
    /// Sends the waiting texts to Azure. A text that does not fit in this minute stays for a later run, but not for ever.
    /// Other texts that no call can take are forgotten, and the client asks for them again.
    /// </summary>
    private void SendWaiting()
    {
        var now = config.Value;
        var connection = health.Pause == null && !sender.IsStopped ? now.TextConnection : null;
        var (ready, later, room) = (new List<Outgoing>(), new List<Outgoing>(), budget.TextRoom);

        foreach (var text in _next) {
            if (connection == null || text.Key.From != now.HotelLanguage || !CanGo(text, 0, now)) {
                Forget(text);
            }
            else if (text.Characters <= room && !IsKnown(text.Key.Hash, text.Source)) {
                Forget(text);
            }
            else if (text.Characters <= room) {
                text.Charge = _days.Take(text.Payer, text.Characters);
                room -= text.Characters;
                ready.Add(text);
            }
            else if (clock.GetElapsedTime(text.At) < LongestWait) {
                later.Add(text);
            }
            else {
                Forget(text);
            }
        }

        _next = later;

        foreach (var texts in ready.GroupBy(text => text.Key.Language).SelectMany(InCalls)) {
            if (budget.ReserveTexts(texts.Sum(text => text.Characters)) is { } reservation) {
                _calls.Run(() => AskAsync(connection!, texts, reservation));
            }
            else {
                texts.ForEach(GiveBack);
                texts.ForEach(Forget);
            }
        }
    }

    /// <summary>False for a text that is too long for any minute, or that does not fit in the day of its player.</summary>
    /// <param name="waiting">The characters of the texts that go before it because of the same player.</param>
    private bool CanGo(Outgoing text, long waiting, Config now) =>
        text.Characters <= now.TextCharactersPerMinute && _days.Fits(text.Payer, waiting + text.Characters, now.PlayerTextCharactersPerDay);

    /// <summary>False when the texts of the hotel changed since the ask, for example because the page of the text was closed.</summary>
    /// <param name="source">The text that had this hash, or null when there was none.</param>
    private bool IsKnown(string hash, string? source) => known.Find(hash) is { } text ? text == source : source == null && known.IsComplete;

    /// <summary>The items whose text is known, all at the same moment: when the catalogue closes during the check, it starts again.</summary>
    private List<T> KnownOf<T>(IReadOnlyCollection<T> items, Func<T, (string Hash, string? Source)> text)
    {
        while (true) {
            var closings = known.Closings;
            var found = items.Where(item => IsKnown(text(item).Hash, text(item).Source)).ToList();

            if (closings == known.Closings) {
                return found;
            }
        }
    }

    private void GiveBack(Outgoing text) => _days.GiveBack(text.Charge!);

    private void Forget(Outgoing text) => _waiting.Remove(text.Key);

    private static IEnumerable<List<Outgoing>> InCalls(IEnumerable<Outgoing> texts)
    {
        var (call, characters) = (new List<Outgoing>(), 0);

        foreach (var text in texts) {
            if (call.Count == MostTextsInCall || call.Count > 0 && characters + text.Characters > MostCharactersInCall) {
                yield return call;
                (call, characters) = ([], 0);
            }

            call.Add(text);
            characters += text.Characters;
        }

        yield return call;
    }

    private async Task AskAsync(Connection connection, List<Outgoing> texts, Reservation reservation)
    {
        var (from, language, _) = texts[0].Key;

        try {
            // A page can be closed since the job started this call. The clients ask again for the other texts.
            var html = texts.Select(text => text.Html).ToList();
            var reply = reservation.TryTake() && KnownOf(texts, text => (text.Key.Hash, text.Source)).Count == texts.Count
                ? await azure.TranslateTextsAsync(connection, html, from, language, CallTimeout)
                : TranslateReply.Unsent;
            reservation.Answer(reply);
            var translations = reply.HotelTexts.Select((answer, index) => string.IsNullOrWhiteSpace(answer) ? null : HotelText.Read(texts[index].Source, answer) ?? "").ToList();
            queue.Post(_ => FinishAsync(connection, from, language, texts, reservation, reply, translations));
        }
        catch (Exception e) {
            // The texts would wait for ever for a call that never finishes.
            reservation.Answer(new TranslateReply(CallResult.Failed));
            queue.Post(_ =>
            {
                _callWarning.Write($"A call for hotel texts ended with an unexpected error ({e.GetType().Name}). The log shows this at most once a minute.");

                return FinishAsync(connection, from, language, texts, reservation, new TranslateReply(CallResult.Failed), []);
            });
        }
    }

    /// <param name="translations">The translation of each text, with null where Azure gave an empty answer. It has nothing when the call failed.</param>
    private async ValueTask FinishAsync(Connection connection, string from, string language, List<Outgoing> texts, Reservation reservation, TranslateReply reply, List<string?> translations)
    {
        texts.ForEach(Forget);
        budget.Settle(reservation, reply);

        if (reply.Unbilled) {
            texts.ForEach(GiveBack);
        }

        // An answer to an old key says nothing about the new one.
        if (connection == config.Value.Connection) {
            health.Record(reply);
        }

        var saves = new List<Task>();

        foreach (var (text, translation) in texts.Zip(translations)) {
            if (translation != null) {
                saves.Add(SaveAsync(new TextRow { Id = text.Key.RowId, Text = translation }));
            }
            else if (_withoutAnswer.Count < MostWithoutAnswer) {
                _withoutAnswer.Add(text.Key);
            }
        }

        await Task.WhenAll(saves);
        var answers = texts.Zip(translations, (text, translation) => (text.Players, Own: ((string?)text.Source, new TextAnswer(text.Key.Hash, translation ?? ""))))
            .SelectMany(answer => answer.Players.Select(player => (Player: player, answer.Own)));

        foreach (var own in answers.GroupBy(answer => answer.Player, answer => answer.Own)) {
            await SendAsync(own.Key, from, language, own);
        }
    }

    /// <summary>The saved translations, or null when storage refuses. Without them, a text that is saved would go to Azure again.</summary>
    private async Task<Dictionary<string, string>?> SavedAsync(IEnumerable<string> ids)
    {
        try {
            var rows = await Task.WhenAll(ids.Chunk(RowsInQuery).Select(some => storage.Table<TextRow>().GetManyAsync(some).AsTask()));

            return rows.SelectMany(some => some).ToDictionary(row => row.Id, row => row.Text);
        }
        catch (PluginCallException) {
            _readWarning.Write("The saved translations of hotel texts could not be read, so players get no answer for now. The log shows this at most once a minute.");

            return null;
        }
    }

    private async Task SaveAsync(TextRow row)
    {
        try {
            await storage.Table<TextRow>().UpsertAsync(row);
        }
        catch (PluginCallException) {
            _saveWarning.Write("A translation of a hotel text could not be saved, so the text can go to Azure again. The log shows this at most once a minute.");
        }
    }

    /// <summary>
    /// Sends the answers in messages that are small enough, when the hotel still has the language that they come from and the player still wants this one.
    /// An answer is left out when its text is not known any more just before its message goes out.
    /// </summary>
    /// <param name="from">The language of the hotel when the texts were asked for.</param>
    private async ValueTask SendAsync(IPlayer player, string from, string language, IEnumerable<(string? Source, TextAnswer Answer)> answers)
    {
        var now = config.Value;

        if (now.TextConnection == null || now.HotelLanguage != from || !player.IsOnline || !client.IsReady(player) || now.LanguageOf(player) != language) {
            return;
        }

        var (next, size) = (new List<(string? Source, TextAnswer Answer)>(), 0);

        foreach (var answer in answers) {
            var bytes = AnswerBytes + HotelText.JsonBytes(answer.Answer.Text);

            if (size + bytes > LargestMessage) {
                await SendNextAsync();
                (next, size) = ([], 0);
            }

            next.Add(answer);
            size += bytes;
        }

        await SendNextAsync();

        async ValueTask SendNextAsync()
        {
            var texts = KnownOf(next, answer => (answer.Answer.Hash, answer.Source));

            if (texts.Count > 0) {
                await sender.TrySendAsync(player, new TextsMessage(from, language, texts.ConvertAll(answer => answer.Answer)));
            }
        }
    }
}
