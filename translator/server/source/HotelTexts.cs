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
    private const int MostUnanswered = 10_000;

    /// <summary>Storage answers a query with at most 1 MB, and a row can have 24 KB.</summary>
    private const int RowsInQuery = 40;

    /// <summary>A message is split below the 64 KB that a client part can get.</summary>
    private const int LargestMessage = 47_000;

    /// <summary>The JSON around the text of one answer: its hash and the names of the fields.</summary>
    private const int AnswerBytes = 40;

    /// <summary>Nobody waits for a hotel text as for a chat line, so a call gets more time than one for chat.</summary>
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(10);

    /// <param name="From">The language of the hotel.</param>
    private readonly record struct TextKey(string From, string Language, string Hash)
    {
        public string RowId => $"{From}>{Language}:{Hash}".ToLowerInvariant();
    }

    /// <summary>A text on its way to Azure.</summary>
    /// <param name="html">The text as it goes to Azure.</param>
    private sealed class Outgoing(TextKey key, string source, string html)
    {
        public TextKey Key => key;
        public string Source => source;
        public string Html => html;
        public int Characters { get; } = html.EnumerateRunes().Count();
    }

    private readonly SideWork _calls = new();
    private readonly AskLimit _limit = new(clock);
    private readonly RareWarning _saveWarning = new(clock, log);
    private readonly RareWarning _callWarning = new(clock, log);

    // Each text that waits for the next job or for the answer of Azure, with the players who asked for it.
    private readonly Dictionary<TextKey, HashSet<IPlayer>> _waiting = [];
    private readonly List<Outgoing> _next = [];

    // Azure gave an empty answer to these texts. They do not go there again until the plugin starts again.
    private readonly HashSet<TextKey> _unanswered = [];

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

        var hashes = message.Hashes.Take(_limit.Take(player.Id, message.Hashes.Count, now.PlayerTextsPerMinute)).Distinct();
        var answers = new List<TextAnswer>();
        var unanswered = new List<(TextKey Key, string Text)>();

        foreach (var hash in hashes) {
            if (known.Find(hash) is { } text) {
                unanswered.Add((new TextKey(now.HotelLanguage, language, hash), text));
            }
            else if (known.IsComplete) {
                answers.Add(new TextAnswer(hash, ""));
            }
        }

        var saved = await SavedAsync(unanswered.Select(asked => asked.Key.RowId));

        foreach (var (key, text) in unanswered) {
            if (saved.TryGetValue(key.RowId, out var translation)) {
                // The rules can be newer than the row.
                answers.Add(new TextAnswer(key.Hash, HotelText.Check(text, translation) ?? ""));
            }
            else if (_unanswered.Contains(key)) {
                answers.Add(new TextAnswer(key.Hash, ""));
            }
            else if (_waiting.TryGetValue(key, out var players)) {
                players.Add(player);
            }
            else if (health.Pause == null) {
                _waiting[key] = [player];
                _next.Add(new Outgoing(key, text, HotelText.Prepare(text)));
            }
        }

        await SendAsync(player, language, answers);
    }

    /// <summary>Sends the waiting texts to Azure. Texts that no call can take are forgotten, and the client asks for them again.</summary>
    public ValueTask RunAsync(CancellationToken cancellation)
    {
        var now = config.Value;

        foreach (var texts in _next.GroupBy(text => (text.Key.From, text.Key.Language)).SelectMany(InCalls).ToList()) {
            if (now.TextConnection is { } connection
                && texts[0].Key.From == now.HotelLanguage
                && health.Pause == null
                && budget.ReserveTexts(texts.Sum(text => text.Characters)) is { } reservation) {
                _calls.Run(() => AskAsync(connection, texts, reservation));

                continue;
            }

            foreach (var text in texts) {
                _waiting.Remove(text.Key);
            }
        }

        _next.Clear();

        return ValueTask.CompletedTask;
    }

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
            var reply = await azure.TranslateTextsAsync(connection, texts.Select(text => text.Html).ToList(), from, language, CallTimeout);
            var translations = reply.HotelTexts.Select((answer, index) => string.IsNullOrWhiteSpace(answer) ? null : HotelText.Read(texts[index].Source, answer) ?? "").ToList();
            queue.Post(_ => FinishAsync(connection, language, texts, reservation, reply, translations));
        }
        catch (Exception e) {
            // The texts would wait for ever for a call that never finishes.
            queue.Post(_ =>
            {
                _callWarning.Write($"A call for hotel texts ended with an unexpected error ({e.GetType().Name}). The log shows this at most once a minute.");

                return FinishAsync(connection, language, texts, reservation, new TranslateReply(CallResult.Failed), []);
            });
        }
    }

    /// <param name="translations">The translation of each text, with null where Azure gave an empty answer. It has nothing when the call failed.</param>
    private async ValueTask FinishAsync(Connection connection, string language, List<Outgoing> texts, Reservation reservation, TranslateReply reply, List<string?> translations)
    {
        var asked = texts.Select(text => _waiting.Remove(text.Key, out var players) ? players : []).ToList();
        budget.Settle(reservation, reply);

        // An answer to an old key says nothing about the new one.
        if (connection == config.Value.Connection) {
            health.Record(reply);
        }

        var saves = new List<Task>();

        foreach (var (text, translation) in texts.Zip(translations)) {
            if (translation != null) {
                saves.Add(SaveAsync(new TextRow { Id = text.Key.RowId, Text = translation }));
            }
            else if (_unanswered.Count < MostUnanswered) {
                _unanswered.Add(text.Key);
            }
        }

        await Task.WhenAll(saves);
        var answers = translations.SelectMany((translation, index) => asked[index].Select(player => (Player: player, Answer: new TextAnswer(texts[index].Key.Hash, translation ?? ""))));

        foreach (var own in answers.GroupBy(answer => answer.Player, answer => answer.Answer)) {
            await SendAsync(own.Key, language, own);
        }
    }

    private async Task<Dictionary<string, string>> SavedAsync(IEnumerable<string> ids)
    {
        var rows = await Task.WhenAll(ids.Chunk(RowsInQuery).Select(some => storage.Table<TextRow>().GetManyAsync(some).AsTask()));

        return rows.SelectMany(some => some).ToDictionary(row => row.Id, row => row.Text);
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

    /// <summary>Sends the answers in messages that are small enough, when the player still wants this language.</summary>
    private async ValueTask SendAsync(IPlayer player, string language, IEnumerable<TextAnswer> answers)
    {
        var now = config.Value;

        if (now.TextConnection == null || !player.IsOnline || !client.IsReady(player) || now.LanguageOf(player) != language) {
            return;
        }

        var (texts, size) = (new List<TextAnswer>(), 0);

        foreach (var answer in answers) {
            var bytes = AnswerBytes + HotelText.JsonBytes(answer.Text);

            if (texts.Count > 0 && size + bytes > LargestMessage) {
                await sender.TrySendAsync(player, new TextsMessage(language, texts));
                (texts, size) = ([], 0);
            }

            texts.Add(answer);
            size += bytes;
        }

        if (texts.Count > 0) {
            await sender.TrySendAsync(player, new TextsMessage(language, texts));
        }
    }
}
