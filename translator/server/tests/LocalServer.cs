using System.Net;
using System.Net.Sockets;

namespace Translator.Tests;

/// <summary>An HTTP server on a free local port that hands each request to the test server built on it.</summary>
public sealed class LocalServer : IAsyncDisposable
{
    private readonly HttpListener _listener = new();
    private readonly Func<HttpListenerContext, Task> _answer;
    private Task _loop;

    public LocalServer(Func<HttpListenerContext, Task> answer)
    {
        _answer = answer;
        Url = $"http://127.0.0.1:{FreePort()}";
        _listener.Prefixes.Add($"{Url}/");
        _listener.Start();
        _loop = Task.Run(LoopAsync);
    }

    public string Url { get; }

    /// <summary>Refuses every connection until <see cref="Start"/>.</summary>
    public async Task StopAsync()
    {
        _listener.Stop();
        await LoopEndAsync();
    }

    public void Start()
    {
        _listener.Start();
        _loop = Task.Run(LoopAsync);
    }

    public async ValueTask DisposeAsync()
    {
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

            _ = Task.Run(() => _answer(context));
        }
    }
}
