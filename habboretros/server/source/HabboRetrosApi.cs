using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace HabboRetros;

/// <summary>Where and how the plugin talks to HabboRetros.</summary>
public sealed record Connection(string ApiBase, string Slug, string ApiKey, string Secret)
{
    public bool IsComplete => Slug != "" && ApiKey != "" && Secret != "";

    public string Base => ApiBase.TrimEnd('/');
}

public enum ApiFailure
{
    None,
    BadKey,
    Hidden,
    NotFound,
    Invalid,
    RateLimited,
    Unreachable,
}

public sealed record ApiResult<T>(T? Value, ApiFailure Failure, string Message) where T : class
{
    public static ApiResult<T> Failed(ApiFailure failure, string message) => new(null, failure, message);
}

/// <param name="ExpiresAt">When the player can vote again.</param>
/// <param name="User">The value that the vote link was signed for.</param>
/// <param name="Test">A vote of "Send a test vote". HabboRetros keeps nothing of it, and its id is a negative number.</param>
public sealed record ApiVote(string Id, string Status, bool Counted, DateTime? VotedAt, DateTime? ExpiresAt, string User, bool Test = false);

public sealed record VerifyReply(bool Valid, bool ConsumedNow, string Reason, ApiVote? Vote);

/// <param name="VoteId">The id of the vote, when the player voted.</param>
public sealed record CheckReply(bool Voted, DateTime? VotedAt, DateTime? NextVoteAt, string VoteId, string Status);

/// <summary>
/// The HTTP calls to HabboRetros. Every answer is parsed here into a typed record, so the rest of the plugin never reads JSON
/// of HabboRetros. After a 429 it makes no call until the time of <c>Retry-After</c> has passed.
/// </summary>
public sealed class HabboRetrosApi(TimeProvider clock)
{
    /// <summary>Verify answers the client part, which waits 5 seconds, so the call to HabboRetros gets less.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan DefaultRetry = TimeSpan.FromSeconds(60);
    private static readonly string[] TrustedHosts = ["habboretros.com", "www.habboretros.com"];
    private const int MostRedirects = 3;

    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectTimeout = Timeout,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders = { UserAgent = { new ProductInfoHeaderValue("PlusEMU-HabboRetros-Plugin", "1.0") } },
    };

    // The website checks call from another thread than the plugin's queue.
    private readonly Lock _lock = new();
    private DateTimeOffset _blockedUntil;

    /// <summary>The last failure, for <c>:habboretros status</c>. Empty after a call that worked.</summary>
    public string LastError { get; private set; } = "";

    public async Task<ApiResult<VerifyReply>> VerifyAsync(Connection connection, string token)
    {
        var answer = await SendAsync(connection, connection.ApiKey, HttpMethod.Post, "/api/v2/vote-tokens/verify", JsonSerializer.Serialize(new { token }), Timeout);

        return answer.Json is not { } json ? ApiResult<VerifyReply>.Failed(answer.Failure, answer.Message) : Parse(json, ReadVerify);
    }

    public async Task<ApiResult<CheckReply>> CheckAsync(Connection connection, string user)
    {
        var answer = await SendAsync(connection, connection.ApiKey, HttpMethod.Get, $"/api/v2/votes/check?user={Uri.EscapeDataString(user)}", null, CheckTimeout);

        return answer.Json is not { } json
            ? ApiResult<CheckReply>.Failed(answer.Failure, answer.Message)
            : Parse(json, root => new CheckReply(Bool(root, "voted"), Time(root, "voted_at"), Time(root, "next_vote_at"), Id(root, "vote_id"), Text(root, "status")));
    }

    public async Task<ApiResult<ServerInfo>> ServerAsync(Connection connection, string apiKey)
    {
        var answer = await SendAsync(connection, apiKey, HttpMethod.Get, "/api/v2/server", null, Timeout);

        return answer.Json is not { } json ? ApiResult<ServerInfo>.Failed(answer.Failure, answer.Message) : Parse(json, ReadServer);
    }

    private static VerifyReply ReadVerify(JsonElement root)
    {
        ApiVote? vote = null;

        if (root.TryGetProperty("vote", out var found) && found.ValueKind == JsonValueKind.Object) {
            vote = new ApiVote(Id(found, "id"), Text(found, "status"), Bool(found, "counted"), Time(found, "voted_at"), Time(found, "expires_at"), Text(found, "user"), Bool(root, "test"));
        }

        return new VerifyReply(Bool(root, "valid"), Bool(root, "consumed_now"), Text(root, "reason"), vote);
    }

    private static ServerInfo ReadServer(JsonElement root)
    {
        var server = root.TryGetProperty("server", out var found) && found.ValueKind == JsonValueKind.Object ? found : default;

        return new ServerInfo(
            server.ValueKind == JsonValueKind.Object ? Text(server, "name") : "",
            server.ValueKind == JsonValueKind.Object ? Text(server, "slug") : "",
            server.ValueKind == JsonValueKind.Object ? Text(server, "status") : "",
            Number(root, "rank"),
            Number(root, "votes_today"),
            Number(root, "votes_this_month"));
    }

    private ApiResult<T> Parse<T>(JsonElement json, Func<JsonElement, T> read) where T : class
    {
        if (json.ValueKind != JsonValueKind.Object) {
            LastError = "HabboRetros sent an answer that is not a JSON object.";

            return ApiResult<T>.Failed(ApiFailure.Unreachable, LastError);
        }

        return new ApiResult<T>(read(json), ApiFailure.None, "");
    }

    private sealed record Raw(JsonElement? Json, ApiFailure Failure, string Message);

    /// <summary>
    /// Sends one call. .NET drops the API key on a redirect, so the plugin follows a redirect itself, and only to HabboRetros
    /// or to the host of <c>api_base</c>. The time limit covers the redirects too.
    /// </summary>
    private async Task<Raw> SendAsync(Connection connection, string apiKey, HttpMethod method, string path, string? json, TimeSpan timeout)
    {
        lock (_lock) {
            if (clock.GetUtcNow() < _blockedUntil) {
                return new Raw(null, ApiFailure.RateLimited, "HabboRetros asked to wait before the next call.");
            }
        }

        using var cancel = new CancellationTokenSource(timeout);
        var url = new Uri(connection.Base + path);

        try {
            for (var hop = 0; ; hop++) {
                using var request = new HttpRequestMessage(method, url) { Content = json == null ? null : new StringContent(json, Encoding.UTF8, "application/json") };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                using var response = await Http.SendAsync(request, cancel.Token);

                if (IsRedirect(response.StatusCode) && response.Headers.Location is { } location) {
                    var next = location.IsAbsoluteUri ? location : new Uri(url, location);

                    if (hop >= MostRedirects || !MayFollow(next, connection)) {
                        return Failed(ApiFailure.Unreachable, $"HabboRetros sent the call on to {next.GetLeftPart(UriPartial.Authority)}. The plugin sends the API key only to HabboRetros.");
                    }

                    url = next;
                    continue;
                }

                return await ReadAsync(response, cancel.Token);
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) {
            return Failed(ApiFailure.Unreachable, e is OperationCanceledException ? "HabboRetros did not answer in time." : "HabboRetros cannot be reached.");
        }
    }

    private async Task<Raw> ReadAsync(HttpResponseMessage response, CancellationToken cancel)
    {
        var text = await response.Content.ReadAsStringAsync(cancel);
        JsonElement? json = null;

        try {
            json = JsonDocument.Parse(text).RootElement.Clone();
        }
        catch (JsonException) {
            // A proxy error page is HTML. The status code still says what happened.
        }

        if (response.IsSuccessStatusCode) {
            LastError = "";

            return json == null ? Failed(ApiFailure.Unreachable, "HabboRetros sent an answer that is not JSON.") : new Raw(json, ApiFailure.None, "");
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests) {
            var until = clock.GetUtcNow() + RetryAfter(response);

            lock (_lock) {
                if (until > _blockedUntil) {
                    _blockedUntil = until;
                }
            }
        }

        return Failed(Failure(response.StatusCode), MessageOf(response.StatusCode));
    }

    /// <summary>A fixed text per status. The error text of HabboRetros never reaches the owner, because it could repeat a secret.</summary>
    private static string MessageOf(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => "Invalid API key.",
        HttpStatusCode.Forbidden => "HabboRetros removed this server or banned its owner.",
        HttpStatusCode.NotFound => "HabboRetros does not know this address.",
        HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest => "HabboRetros refused the request.",
        HttpStatusCode.TooManyRequests => "HabboRetros asked to wait before the next call.",
        _ => $"HabboRetros answered {(int)status}.",
    };

    private static bool IsRedirect(HttpStatusCode status) => (int)status is 301 or 302 or 303 or 307 or 308;

    private static bool MayFollow(Uri next, Connection connection)
    {
        var home = new Uri(connection.Base);

        return (next.Scheme == Uri.UriSchemeHttps && next.IsDefaultPort && TrustedHosts.Contains(next.Host))
            || (next.Scheme == home.Scheme && next.Host == home.Host && next.Port == home.Port);
    }

    private Raw Failed(ApiFailure failure, string message)
    {
        LastError = message;

        return new Raw(null, failure, message);
    }

    private static ApiFailure Failure(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => ApiFailure.BadKey,
        HttpStatusCode.Forbidden => ApiFailure.Hidden,
        HttpStatusCode.NotFound => ApiFailure.NotFound,
        HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest => ApiFailure.Invalid,
        HttpStatusCode.TooManyRequests => ApiFailure.RateLimited,
        _ => ApiFailure.Unreachable,
    };

    private TimeSpan RetryAfter(HttpResponseMessage response)
    {
        var retry = response.Headers.RetryAfter;

        if (retry?.Delta is { } delta) {
            return delta;
        }

        if (retry?.Date is { } date) {
            return date - clock.GetUtcNow();
        }

        return DefaultRetry;
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    /// <summary>A vote id, which HabboRetros may send as a number or as a text.</summary>
    private static string Id(JsonElement element, string name) => element.TryGetProperty(name, out var raw) ? raw.ValueKind switch
    {
        JsonValueKind.String => raw.GetString() ?? "",
        JsonValueKind.Number => raw.GetRawText(),
        _ => "",
    } : "";

    private static bool Bool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static int Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;

    private static DateTime? Time(JsonElement element, string name) =>
        DateTimeOffset.TryParse(Text(element, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) ? time.UtcDateTime : null;
}
