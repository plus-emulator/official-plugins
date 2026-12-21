using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace HabboRetros.Tests;

/// <param name="ExpiresAt">When the player can vote again. Without it, a day after the vote.</param>
public sealed record FakeVote(string Id, string User, DateTimeOffset VotedAt, string Status = "counted", bool Counted = true, DateTimeOffset? ExpiresAt = null);

public sealed record SeenRequest(string Method, string Path, string Query, string Body, string Authorization);

/// <summary>The HabboRetros API on a local port, with switches for each answer that the plugin must handle.</summary>
public sealed class FakeHabboRetros : IAsyncDisposable
{
    public const string Key = "hrk_live_key_9876";
    public const string Secret = "hrus_test_secret_123";
    public const string Slug = "plushotel";

    private readonly HttpListener _listener = new();
    private readonly ConcurrentDictionary<string, Token> _tokens = new();
    private readonly HashSet<string> _usedVotes = [];
    private readonly ConcurrentQueue<SeenRequest> _seen = new();
    private readonly Task _loop;
    private TaskCompletionSource? _held;
    private SemaphoreSlim? _checkGate;
    private int _holdCount;
    private int _verifies;
    private int _answered;

    public FakeHabboRetros()
    {
        var port = FreePort();
        Url = $"http://127.0.0.1:{port}";
        _listener.Prefixes.Add($"{Url}/");
        _listener.Start();
        _loop = Task.Run(LoopAsync);
    }

    public string Url { get; }

    public string ExpectedKey { get; set; } = Key;

    /// <summary>Every answer has this status code and an error body, when set.</summary>
    public int? FailWith { get; set; }

    /// <summary>The status codes of the next answers of verify, in order. <see cref="FailWith"/> follows when it is empty.</summary>
    public ConcurrentQueue<int> FailNextVerifies { get; } = new();

    public string? RetryAfter { get; set; }

    /// <summary>The <c>Retry-After</c> values of the next answers with 429, in order. <see cref="RetryAfter"/> follows when it is empty.</summary>
    public ConcurrentQueue<string> RetryAfters { get; } = new();

    /// <summary>The message in the error body when <see cref="FailWith"/> is set.</summary>
    public string? FailMessage { get; set; }

    /// <summary>When set, every API call answers 308 to the same path under <c>/moved</c> at this address, such as a move to www.</summary>
    public string? RedirectTo { get; set; }

    public Dictionary<string, JsonObject> CheckReplies { get; } = new(StringComparer.OrdinalIgnoreCase);

    public JsonObject ServerReply { get; set; } = new()
    {
        ["server"] = new JsonObject
        {
            ["slug"] = Slug, ["name"] = "Plus Hotel", ["status"] = "listed", ["url"] = "https://plus.example", ["vote_url"] = $"https://habboretros.com/servers/{Slug}/vote", ["language"] = "en",
        },
        ["rank"] = 4,
        ["overall_rank"] = 9,
        ["average"] = 4.5,
        ["window_days"] = 30,
        ["votes_today"] = 12,
        ["votes_this_month"] = 120,
    };

    public IReadOnlyList<SeenRequest> Requests => _seen.ToList();

    public int VerifyCalls => _seen.Count(request => request.Path == "/api/v2/vote-tokens/verify");

    public int CheckCalls => _seen.Count(request => request.Path == "/api/v2/votes/check");

    /// <summary>The answers that were sent, also those that nobody waited for any more.</summary>
    public int Answered => Volatile.Read(ref _answered);

    /// <summary>Holds the answers of votes/check, in the order they came, until <see cref="ReleaseOneCheck"/> or <see cref="ReleaseChecks"/>.</summary>
    public void HoldChecks() => _checkGate = new SemaphoreSlim(0);

    public void ReleaseOneCheck() => _checkGate?.Release();

    public void ReleaseChecks()
    {
        var gate = _checkGate;
        _checkGate = null;
        gate?.Release(10_000);
    }

    /// <summary>True when a token of the vote was used.</summary>
    public bool WasUsed(string voteId)
    {
        lock (_usedVotes) {
            return _usedVotes.Contains(voteId);
        }
    }

    /// <summary>
    /// A token of a vote. The first verify of any token of the vote consumes the vote: every later verify of a token of the same
    /// vote answers <c>already_used</c>, as on HabboRetros.
    /// </summary>
    public void AddVote(string token, FakeVote vote, bool consumedNow = true) => _tokens[token] = new Token(vote, null, consumedNow);

    /// <summary>A token that HabboRetros refuses with a reason, such as <c>expired</c>.</summary>
    public void AddRefused(string token, string reason, FakeVote? vote = null) => _tokens[token] = new Token(vote, reason, false);

    /// <summary>Holds the answers of verify until this many verifies have arrived, or until <see cref="ReleaseVerifies"/>.</summary>
    public void HoldVerifies(int count)
    {
        _holdCount = count;
        _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void ReleaseVerifies() => _held?.TrySetResult();

    public async ValueTask DisposeAsync()
    {
        _listener.Stop();
        _listener.Close();

        try {
            await _loop;
        }
        catch (Exception) {
            // The listener throws when it stops.
        }
    }

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        return port;
    }

    private async Task LoopAsync()
    {
        while (_listener.IsListening) {
            HttpListenerContext context;

            try {
                context = await _listener.GetContextAsync();
            }
            catch (Exception) {
                return;
            }

            _ = Task.Run(() => AnswerAsync(context));
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        var request = context.Request;
        var body = await new StreamReader(request.InputStream, Encoding.UTF8).ReadToEndAsync();
        var path = request.Url!.AbsolutePath;
        _seen.Enqueue(new SeenRequest(request.HttpMethod, path, request.Url.Query, body, request.Headers["Authorization"] ?? ""));

        if (path.StartsWith("/moved/", StringComparison.Ordinal)) {
            path = path["/moved".Length..];
        }
        else if (RedirectTo != null) {
            context.Response.StatusCode = 308;
            context.Response.RedirectLocation = $"{RedirectTo}/moved{path}{request.Url.Query}";
            context.Response.Close();

            return;
        }

        var (status, reply) = await ReplyAsync(request, path, body);

        if (status == 429 && (RetryAfters.TryDequeue(out var next) ? next : RetryAfter) is { } retry) {
            context.Response.AddHeader("Retry-After", retry);
        }

        var bytes = Encoding.UTF8.GetBytes(reply.ToJsonString());

        try {
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
        catch (Exception) {
            // The plugin stopped waiting and closed the connection.
        }

        Interlocked.Increment(ref _answered);
    }

    private async Task<(int Status, JsonNode Reply)> ReplyAsync(HttpListenerRequest request, string path, string body)
    {
        if (path == "/api/v2/vote-tokens/verify" && _held is { } held) {
            if (Interlocked.Increment(ref _verifies) >= _holdCount) {
                held.TrySetResult();
            }

            await held.Task;
        }

        if (path == "/api/v2/votes/check" && _checkGate is { } gate) {
            await gate.WaitAsync();
        }

        if ((path == "/api/v2/vote-tokens/verify" && FailNextVerifies.TryDequeue(out var next) ? next : FailWith) is { } failure) {
            return (failure, Error(failure == 429 ? "rate_limited" : "server_error", FailMessage ?? (failure == 429 ? "Too many requests." : "Something went wrong.")));
        }

        if (request.Headers["Authorization"] != $"Bearer {ExpectedKey}") {
            return (401, Error("unauthorized", "Invalid API key."));
        }

        switch (request.HttpMethod, path) {
            case ("POST", "/api/v2/vote-tokens/verify"):
                return (200, Verify(body));
            case ("GET", "/api/v2/votes/check"):
                return Check(request.QueryString["user"] ?? "");
            case ("GET", "/api/v2/server"):
                return (200, JsonNode.Parse(ServerReply.ToJsonString())!);
            default:
                return (404, Error("not_found", "Not found."));
        }
    }

    /// <summary>
    /// The shapes of HabboRetros: a used token is still valid with <c>already_used</c>, and a rejected vote is valid with
    /// <c>vote_rejected</c> and never <c>consumed_now</c>.
    /// </summary>
    private JsonNode Verify(string body)
    {
        var token = JsonNode.Parse(body)?["token"]?.GetValue<string>() ?? "";

        if (!_tokens.TryGetValue(token, out var known)) {
            return Verdict(false, false, "invalid", null);
        }

        if (known.Reason != null) {
            return Verdict(known.Reason is "already_used" or "vote_rejected", false, known.Reason, known.Vote);
        }

        if (known.Vote is { Status: "rejected" }) {
            return Verdict(true, false, "vote_rejected", known.Vote);
        }

        lock (_usedVotes) {
            if (known.Vote != null && !_usedVotes.Add(known.Vote.Id)) {
                return Verdict(true, false, "already_used", known.Vote);
            }
        }

        return Verdict(true, known.ConsumedNow, null, known.Vote);
    }

    private (int, JsonNode) Check(string user)
    {
        var parts = user.Split('.');

        if (parts is not ["v1", var payload, var signature] || signature != Sign($"v1.{payload}")) {
            return (422, Error("invalid_user", "The signed user is not valid."));
        }

        var claims = JsonNode.Parse(Convert.FromBase64String(Pad(payload.Replace('-', '+').Replace('_', '/'))))!;

        if (claims["h"]?.GetValue<string>() != Slug) {
            return (422, Error("invalid_user", "The signed user is for another server."));
        }

        var name = claims["u"]!.GetValue<string>();

        return (200, CheckReplies.TryGetValue(name, out var reply)
            ? JsonNode.Parse(reply.ToJsonString())!
            : new JsonObject { ["voted"] = false, ["status"] = null, ["vote_id"] = null, ["voted_at"] = null, ["next_vote_at"] = null });
    }

    private static JsonNode Verdict(bool valid, bool consumedNow, string? reason, FakeVote? vote) => new JsonObject
    {
        ["valid"] = valid,
        ["consumed_now"] = consumedNow,
        ["reason"] = reason,
        ["vote"] = vote == null ? null : new JsonObject
        {
            ["id"] = long.TryParse(vote.Id, out var number) ? JsonValue.Create(number) : JsonValue.Create(vote.Id),
            ["status"] = vote.Status,
            ["counted"] = vote.Counted,
            ["voted_at"] = vote.VotedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["expires_at"] = (vote.ExpiresAt ?? vote.VotedAt.AddHours(24)).ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["user"] = vote.User,
        },
    };

    private static JsonNode Error(string code, string message) => new JsonObject
    {
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message, ["fields"] = new JsonObject() },
    };

    private static string Sign(string text) =>
        Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.ASCII.GetBytes(text))).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Pad(string text) => text + new string('=', (4 - text.Length % 4) % 4);

    private sealed class Token(FakeVote? vote, string? reason, bool consumedNow)
    {
        public FakeVote? Vote { get; } = vote;
        public string? Reason { get; } = reason;
        public bool ConsumedNow { get; } = consumedNow;
    }
}
