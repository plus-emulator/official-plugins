using System.Net;
using System.Text;
using System.Text.Json;

namespace Translator;

public enum CallResult
{
    Done,

    /// <summary>Azure does not translate this line. The next line can work.</summary>
    Refused,
    KeyRefused,
    NoQuota,
    TooManyCalls,
    Failed,

    /// <summary>The plugin did not make the call.</summary>
    NotSent,
}

/// <summary>What Azure said to one call. It has no error text of Azure, because that could repeat the key.</summary>
public sealed record TranslateReply(CallResult Result)
{
    /// <summary>For a call that the plugin did not make after all.</summary>
    public static TranslateReply Unsent { get; } = new(CallResult.NotSent) { Unbilled = true };

    public string DetectedLanguage { get; init; } = "";

    /// <summary>The text for each asked language that Azure answered. Empty when the call is not <see cref="CallResult.Done"/>.</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>The answer to each hotel text, in the order in which they were sent. Empty when the call is not <see cref="CallResult.Done"/>.</summary>
    public IReadOnlyList<string> HotelTexts { get; init; } = [];

    public TimeSpan? RetryAfter { get; init; }

    /// <summary>The characters that Azure counted, or null when it did not say.</summary>
    public long? Metered { get; init; }

    /// <summary>Azure did not translate the line, so it does not bill the call.</summary>
    public bool Unbilled { get; init; }
}

/// <summary>The calls to Azure Translator v3. It keeps no state, so any thread may use it.</summary>
public class AzureTranslator(TimeProvider clock)
{
    private static readonly TimeSpan ShortestRetry = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LongestRetry = TimeSpan.FromHours(1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // One open connection for the whole process saves the time to connect for each line.
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        ConnectTimeout = Config.LongestTimeout,
        PooledConnectionLifetime = TimeSpan.FromMinutes(30),
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),
        KeepAlivePingDelay = TimeSpan.FromSeconds(30),
        KeepAlivePingTimeout = TimeSpan.FromSeconds(10),
        KeepAlivePingPolicy = HttpKeepAlivePingPolicy.Always,
    })
    {
        Timeout = Timeout.InfiniteTimeSpan,
        MaxResponseContentBufferSize = 1024 * 1024,
    };

    private sealed record Line(Detected? DetectedLanguage, List<Target?>? Translations);
    private sealed record Detected(string? Language);
    private sealed record Target(string? Text, string? To);
    private sealed record LanguageList(Dictionary<string, JsonElement>? Translation);

    /// <summary>Translates a line of chat to several languages.</summary>
    public Task<TranslateReply> TranslateAsync(Connection connection, string line, IReadOnlyCollection<string> languages, TimeSpan timeout) =>
        CallAsync(connection, $"to={string.Join("&to=", languages.Select(Uri.EscapeDataString))}", [line], timeout, body => Read(body, languages));

    /// <summary>Translates hotel texts, as <see cref="HotelText.Prepare"/> writes them, to one language.</summary>
    public virtual Task<TranslateReply> TranslateTextsAsync(Connection connection, IReadOnlyList<string> texts, string from, string to, TimeSpan timeout) =>
        CallAsync(connection, $"from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}&textType=html", texts, timeout, body => ReadTexts(body, texts.Count, to));

    private async Task<TranslateReply> CallAsync(Connection connection, string query, IEnumerable<string> texts, TimeSpan timeout, Func<string, TranslateReply> read)
    {
        try {
            using var request = Request(HttpMethod.Post, $"{connection.Endpoint}/translate?api-version=3.0&{query}");
            request.Headers.Add("Ocp-Apim-Subscription-Key", connection.Key);
            request.Headers.Add("X-ClientTraceId", Guid.NewGuid().ToString());

            if (connection.Region != "") {
                request.Headers.Add("Ocp-Apim-Subscription-Region", connection.Region);
            }

            request.Content = new StringContent(JsonSerializer.Serialize(texts.Select(text => new { Text = text })), Encoding.UTF8, "application/json");
            using var cancel = new CancellationTokenSource(timeout);
            using var response = await Http.SendAsync(request, cancel.Token);
            var result = ResultOf(response.StatusCode);

            return result == CallResult.Done
                ? read(await response.Content.ReadAsStringAsync(cancel.Token)) with { Metered = Metered(response) }
                : new TranslateReply(result) { RetryAfter = RetryAfter(response), Unbilled = IsUnbilled(response.StatusCode) };
        }
        catch (HttpRequestException e) when (e.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError or HttpRequestError.SecureConnectionError) {
            return new TranslateReply(CallResult.Failed) { Unbilled = true };
        }
        catch (Exception) {
            // Players wait for this reply, so every error must end as one. Its text could repeat the key, so it goes nowhere.
            return new TranslateReply(CallResult.Failed);
        }
    }

    /// <summary>The codes that Azure can translate to, or null when the call failed. The call needs no key.</summary>
    public async Task<IReadOnlySet<string>?> LanguagesAsync(Connection connection)
    {
        try {
            using var request = Request(HttpMethod.Get, $"{connection.Endpoint}/languages?api-version=3.0&scope=translation");
            using var cancel = new CancellationTokenSource(Config.LongestTimeout);
            using var response = await Http.SendAsync(request, cancel.Token);

            return response.StatusCode == HttpStatusCode.OK
                && JsonSerializer.Deserialize<LanguageList>(await response.Content.ReadAsStringAsync(cancel.Token), Json) is { Translation: { Count: > 0 } codes }
                    ? codes.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)
                    : null;
        }
        catch (Exception) {
            return null;
        }
    }

    private static HttpRequestMessage Request(HttpMethod method, string address) =>
        new(method, address) { Version = HttpVersion.Version20, VersionPolicy = HttpVersionPolicy.RequestVersionOrLower };

    private static CallResult ResultOf(HttpStatusCode status) => status switch
    {
        HttpStatusCode.OK => CallResult.Done,
        HttpStatusCode.BadRequest => CallResult.Refused,
        HttpStatusCode.Unauthorized => CallResult.KeyRefused,
        HttpStatusCode.Forbidden => CallResult.NoQuota,
        HttpStatusCode.TooManyRequests => CallResult.TooManyCalls,
        _ => CallResult.Failed,
    };

    private static bool IsUnbilled(HttpStatusCode status) => status
        is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.TooManyRequests;

    private static TranslateReply Read(string body, IReadOnlyCollection<string> languages)
    {
        if (JsonSerializer.Deserialize<List<Line?>>(body, Json) is not [{ DetectedLanguage.Language: { } detected, Translations: { } targets }]
            || !LineText.IsLanguageCode(detected)) {
            return new TranslateReply(CallResult.Failed);
        }

        var texts = new Dictionary<string, string>();

        foreach (var language in languages) {
            if (TextTo(language, targets) is { } text) {
                texts[language] = text;
            }
        }

        return texts.Count > 0
            ? new TranslateReply(CallResult.Done) { DetectedLanguage = detected, Texts = texts }
            : new TranslateReply(CallResult.Failed);
    }

    private static TranslateReply ReadTexts(string body, int count, string language)
    {
        var texts = (JsonSerializer.Deserialize<List<Line?>>(body, Json) ?? []).Select(line => TextTo(language, line?.Translations ?? [])).ToList();

        // The place in the list is all that says which answer belongs to which text.
        return texts.Count == count && !texts.Contains(null)
            ? new TranslateReply(CallResult.Done) { HotelTexts = texts.OfType<string>().ToList() }
            : new TranslateReply(CallResult.Failed);
    }

    private static string? TextTo(string language, List<Target?> targets) =>
        targets.Find(target => language.Equals(target?.To, StringComparison.OrdinalIgnoreCase))?.Text;

    private static long? Metered(HttpResponseMessage response) =>
        response.Headers.TryGetValues("X-metered-usage", out var values) && long.TryParse(values.First(), out var metered) && metered >= 0 ? metered : null;

    private TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        var wait = response.Headers.RetryAfter is { } retry ? retry.Delta ?? retry.Date - clock.GetUtcNow() : null;

        return wait < ShortestRetry ? ShortestRetry : wait > LongestRetry ? LongestRetry : wait;
    }
}
