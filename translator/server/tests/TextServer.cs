using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Net;
using System.Text;

namespace Translator.Tests;

public sealed record FileRequest(string Path, string Query, NameValueCollection Headers);

/// <summary>One file of the hotel on the local server, with switches for each way a download can go wrong.</summary>
public sealed class HotelFile
{
    public byte[] Body { get; set; } = [];

    public int Status { get; set; } = 200;

    public string? RedirectTo { get; set; }

    /// <summary>The answer has no length up front.</summary>
    public bool Chunked { get; set; }

    /// <summary>The answer waits until this ends.</summary>
    public TaskCompletionSource? Held { get; set; }
}

public sealed class TextServer : IAsyncDisposable
{
    private readonly LocalServer _server;
    private readonly ConcurrentDictionary<string, HotelFile> _files = new();
    private readonly ConcurrentQueue<FileRequest> _requests = new();

    public TextServer() => _server = new LocalServer(AnswerAsync);

    public string Url => _server.Url;

    public IReadOnlyList<FileRequest> Requests => _requests.ToList();

    public int RequestsFor(string path) => _requests.Count(request => request.Path == path);

    public string Address(string path) => Url + path;

    public HotelFile Add(string path, string body) => Add(path, Encoding.UTF8.GetBytes(body));

    public HotelFile Add(string path, byte[] body) => _files[path] = new HotelFile { Body = body };

    /// <summary>A file with these texts as the values of a flat JSON object.</summary>
    public string Texts(string path, params string[] texts)
    {
        Add(path, HotelJson.Flat(texts));

        return Address(path);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var file in _files.Values) {
            file.Held?.TrySetResult();
        }

        await _server.DisposeAsync();
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        try {
            var request = context.Request;
            var path = request.Url!.AbsolutePath;
            _requests.Enqueue(new FileRequest(path, request.Url.Query, new NameValueCollection(request.Headers)));
            var file = _files.GetValueOrDefault(path) ?? new HotelFile { Status = 404 };

            if (file.Held is { } held) {
                await held.Task;
            }

            context.Response.StatusCode = file.RedirectTo != null ? 302 : file.Status;

            if (file.RedirectTo != null) {
                context.Response.RedirectLocation = file.RedirectTo;
                context.Response.Close();

                return;
            }

            context.Response.ContentType = "application/json";

            if (file.Chunked) {
                context.Response.SendChunked = true;
            }
            else {
                context.Response.ContentLength64 = file.Body.Length;
            }

            await context.Response.OutputStream.WriteAsync(file.Body);
            context.Response.Close();
        }
        catch (Exception) {
            // The plugin stopped reading and closed the connection.
        }
    }
}
