using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace Translator.Tests;

/// <summary>A proxy of the machine for the calls to one port. It counts the connections that reach it and closes them.</summary>
public sealed class ProxyTrap : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly int _port;
    private int _connections;

    public ProxyTrap(int port)
    {
        _port = port;
        _listener.Start();
        DefaultProxy.Instance.Traps[port] = new Uri($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}");
        _ = Task.Run(AcceptAsync);
    }

    public int Connections => Volatile.Read(ref _connections);

    public void Dispose()
    {
        DefaultProxy.Instance.Traps.TryRemove(_port, out _);
        _listener.Stop();
    }

    private async Task AcceptAsync()
    {
        try {
            while (true) {
                using var client = await _listener.AcceptTcpClientAsync();
                Interlocked.Increment(ref _connections);
            }
        }
        catch (Exception) {
            // The listener throws when it stops.
        }
    }

    /// <summary>
    /// The default proxy of the test process, as <c>HTTP_PROXY</c> or <c>ALL_PROXY</c> would set it. A client reads it at its first call,
    /// so it is set when the tests load. It leaves every call alone except those to a trapped port.
    /// </summary>
    internal sealed class DefaultProxy : IWebProxy
    {
        public static readonly DefaultProxy Instance = new();

        public ConcurrentDictionary<int, Uri> Traps { get; } = new();

        public ICredentials? Credentials { get; set; }

        public Uri? GetProxy(Uri destination) => Traps.GetValueOrDefault(destination.Port);

        public bool IsBypassed(Uri host) => !Traps.ContainsKey(host.Port);

#pragma warning disable CA2255 // The proxy must be in place before any test makes a call.
        [ModuleInitializer]
        internal static void Install() => HttpClient.DefaultProxy = Instance;
#pragma warning restore CA2255
    }
}
