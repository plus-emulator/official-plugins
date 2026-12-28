using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Translator.Tests;

public sealed record AzureCall(string Method, string Path, NameValueCollection Query, NameValueCollection Headers, string Body)
{
    public IReadOnlyList<string> To => Query.GetValues("to") ?? [];

    public IReadOnlyList<string> Texts => JsonNode.Parse(Body)!.AsArray()
        .Select(element => element!.AsObject().Single(property => property.Key.Equals("Text", StringComparison.OrdinalIgnoreCase)).Value!.GetValue<string>())
        .ToList();
}

/// <summary>Azure Translator v3 on a local port, with switches for each answer that the plugin must handle.</summary>
public sealed class FakeAzure : IAsyncDisposable
{
    public const string Key = "4f9c1e7ab25d4c0e9b6a83d1f2c7e590";

    private readonly HttpListener _listener = new();
    private readonly ConcurrentQueue<AzureCall> _calls = new();
    private readonly ConcurrentDictionary<(string Text, string To), string> _translations = new();
    private Task _loop;
    private volatile TaskCompletionSource? _held;

    public FakeAzure()
    {
        var port = FreePort();
        Url = $"http://127.0.0.1:{port}";
        _listener.Prefixes.Add($"{Url}/");
        _listener.Start();
        _loop = Task.Run(LoopAsync);
    }

    public string Url { get; }

    public string ExpectedKey { get; set; } = Key;

    public string DetectedLanguage { get; set; } = "en";

    /// <summary>The codes that <c>/languages</c> lists. A translation to another code is refused with 400036.</summary>
    public List<string> Languages { get; } = ["en", "de", "es", "fi", "fr", "it", "nl", "pt", "tr", "ja", "sr-Cyrl", "zh-Hans"];

    /// <summary>Every answer of translate has this status and an error body, when set.</summary>
    public int? FailWith { get; set; }

    public int? ErrorCode { get; set; }

    /// <summary>The message in every error body.</summary>
    public string ErrorMessage { get; set; } = "Something went wrong.";

    public string? RetryAfter { get; set; }

    /// <summary>Translate closes the connection before the whole answer arrived.</summary>
    public bool Drop { get; set; }

    /// <summary>The body of the next answers of translate with status 200, when set.</summary>
    public string? RawBody { get; set; }

    public string? MeteredUsage { get; set; }

    /// <summary>The translations of an answer are in the opposite order of the asked languages.</summary>
    public bool ReverseOrder { get; set; }

    /// <summary>For an asked code, the code that the answer writes in <c>to</c>.</summary>
    public Dictionary<string, string> AnswerTo { get; } = [];

    /// <summary>Asked codes that an answer leaves out.</summary>
    public HashSet<string> Omit { get; } = [];

    /// <summary>When set, every call answers 302 to the same path at this address.</summary>
    public string? RedirectTo { get; set; }

    public int? FailLanguagesWith { get; set; }

    public bool DropLanguages { get; set; }

    public string? RawLanguagesBody { get; set; }

    public IReadOnlyList<AzureCall> Calls => _calls.ToList();

    public IReadOnlyList<AzureCall> TranslateCalls => _calls.Where(call => call.Path.EndsWith("/translate", StringComparison.Ordinal)).ToList();

    public IReadOnlyList<AzureCall> LanguageCalls => _calls.Where(call => call.Path.EndsWith("/languages", StringComparison.Ordinal)).ToList();

    public void Translate(string text, string to, string translation) => _translations[(text, to)] = translation;

    /// <summary>
    /// Holds the answers of translate until <see cref="Release"/>. The calls that arrive from now on also wait for the returned source,
    /// so a test with two holds can answer them one at a time.
    /// </summary>
    public TaskCompletionSource Hold() => _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Refuses every connection until <see cref="GoOnline"/>.</summary>
    public async Task GoOfflineAsync()
    {
        _listener.Stop();
        await LoopEndAsync();
    }

    public void GoOnline()
    {
        _listener.Start();
        _loop = Task.Run(LoopAsync);
    }

    public void Release()
    {
        var held = _held;
        _held = null;
        held?.TrySetResult();
    }

    public async Task WaitForTranslateCallsAsync(int count)
    {
        var clock = Stopwatch.StartNew();

        while (TranslateCalls.Count < count) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Waited too long for call {count} to Azure.");
            await Task.Delay(10);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Release();
        _listener.Stop();
        _listener.Close();
        await LoopEndAsync();
    }

    // A listener that stops while it waits for a request does not always end that wait.
    private async Task LoopEndAsync()
    {
        try {
            await _loop.WaitAsync(TimeSpan.FromSeconds(2));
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
        try {
            var request = context.Request;
            var body = await new StreamReader(request.InputStream, Encoding.UTF8).ReadToEndAsync();
            var call = new AzureCall(request.HttpMethod, request.Url!.AbsolutePath, new NameValueCollection(request.QueryString), new NameValueCollection(request.Headers), body);
            var translate = call.Path.EndsWith("/translate", StringComparison.Ordinal);
            var held = translate ? _held : null;
            _calls.Enqueue(call);

            if (held != null) {
                await held.Task;
            }

            if (RedirectTo != null) {
                context.Response.StatusCode = 302;
                context.Response.RedirectLocation = RedirectTo + request.Url.PathAndQuery;
                context.Response.Close();

                return;
            }

            if (translate ? Drop : DropLanguages) {
                context.Response.ContentLength64 = 100;
                await context.Response.OutputStream.WriteAsync("["u8.ToArray());
                await context.Response.OutputStream.FlushAsync();
                context.Response.Abort();

                return;
            }

            var (status, reply) = translate ? Translation(call) : LanguageList(call);

            if (status == 429 && RetryAfter != null) {
                context.Response.AddHeader("Retry-After", RetryAfter);
            }

            if (status == 200 && translate && MeteredUsage != null) {
                context.Response.AddHeader("X-metered-usage", MeteredUsage);
            }

            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(reply));
            context.Response.Close();
        }
        catch (Exception) {
            // The plugin stopped waiting and closed the connection.
        }
    }

    private (int, string) Translation(AzureCall call)
    {
        if (call.Method != "POST" || call.Query["api-version"] != "3.0" || call.To.Count == 0) {
            return Error(400, 400000);
        }

        if (FailWith is { } status) {
            return Error(status, ErrorCode ?? status * 1000);
        }

        if (call.Headers["Ocp-Apim-Subscription-Key"] != ExpectedKey) {
            return Error(401, 401000);
        }

        if (RawBody != null) {
            return (200, RawBody);
        }

        if (call.To.Any(to => !Languages.Contains(to, StringComparer.OrdinalIgnoreCase))) {
            return Error(400, 400036);
        }

        var results = call.Texts.Select(text =>
        {
            var result = new JsonObject();

            if (call.Query["from"] == null) {
                result["detectedLanguage"] = new JsonObject { ["language"] = DetectedLanguage, ["score"] = 1.0 };
            }

            var asked = call.To.Where(to => !Omit.Contains(to));
            result["translations"] = new JsonArray((ReverseOrder ? asked.Reverse() : asked)
                .Select(to => (JsonNode)new JsonObject { ["text"] = _translations.GetValueOrDefault((text, to), $"[{to}] {text}"), ["to"] = AnswerTo.GetValueOrDefault(to, to) })
                .ToArray());

            return (JsonNode)result;
        });

        return (200, new JsonArray(results.ToArray()).ToJsonString());
    }

    private (int, string) LanguageList(AzureCall call)
    {
        if (call.Method != "GET" || !call.Path.EndsWith("/languages", StringComparison.Ordinal) || call.Query["api-version"] != "3.0") {
            return Error(404, 404000);
        }

        if (FailLanguagesWith is { } status) {
            return Error(status, status * 1000);
        }

        if (RawLanguagesBody != null) {
            return (200, RawLanguagesBody);
        }

        var list = new JsonObject();

        foreach (var code in Languages) {
            list[code] = new JsonObject { ["name"] = code, ["nativeName"] = code, ["dir"] = "ltr" };
        }

        return (200, new JsonObject { ["translation"] = list }.ToJsonString());
    }

    private (int, string) Error(int status, int code) =>
        (status, new JsonObject { ["error"] = new JsonObject { ["code"] = code, ["message"] = ErrorMessage } }.ToJsonString());
}
