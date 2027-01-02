using System.Net;
using System.Text.Json;

namespace Translator;

/// <summary>An address of the setting text_files.</summary>
/// <param name="Shown">The address for the log and the chat, without a query, a user or a password.</param>
/// <param name="Address">Null when the plugin does not read from this address.</param>
public sealed record TextFile(string Shown, Uri? Address)
{
    private const int LargestBytes = 32 * 1024 * 1024;
    private const int LongestShown = 300;

    /// <summary>Room for the longest value that is allowed, with the signs and spaces around it.</summary>
    private const int LargestBuffer = TextFileReader.LongestValue + 64 * 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    // This client is not the one for Azure, so no key can go to the server of a file.
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        MaxResponseDrainSize = 0,
    })
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders = { { "User-Agent", "PlusEMU-Translator" } },
    };

    public static IReadOnlyList<TextFile> ListOf(string addresses) =>
        addresses.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Distinct().Select(Of).ToList();

    // A record writes all its values, and a query can have a password.
    public override string ToString() => Shown;

    /// <summary>Gives each text of the file to <paramref name="found"/>. Returns null, or the reason why the file could not be read to its end.</summary>
    public async Task<string?> ReadAsync(Action<string> found, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(Timeout);

        try {
            using var response = await Http.GetAsync(Address, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            if (response.StatusCode != HttpStatusCode.OK) {
                return $"the server answered with status {(int)response.StatusCode}";
            }

            await using var body = await response.Content.ReadAsStreamAsync(timeout.Token);
            await ReadAsync(body, found, timeout.Token);

            return null;
        }
        catch (OperationCanceledException) {
            return $"it did not arrive within {Timeout.TotalSeconds} seconds";
        }
        catch (TextFileException e) {
            return e.Message;
        }
        catch (JsonException) {
            // The text of the error can repeat a part of the file, so it goes nowhere.
            return "it is not correct JSON";
        }
        catch (Exception) {
            return "the connection failed";
        }
    }

    private static async Task ReadAsync(Stream body, Action<string> found, CancellationToken cancellation)
    {
        var (reader, buffer, filled, total) = (new TextFileReader(found), new byte[64 * 1024], 0, 0);

        while (true) {
            var read = await body.ReadAtLeastAsync(buffer.AsMemory(filled), buffer.Length - filled, false, cancellation);
            filled += read;
            total += read;

            if (total > LargestBytes) {
                throw new TextFileException($"it is larger than {LargestBytes / 1024 / 1024} MB");
            }

            var isLast = filled < buffer.Length;
            var used = reader.Read(buffer.AsSpan(0, filled), isLast);

            if (isLast) {
                return;
            }

            filled -= used;
            buffer.AsSpan(used, filled).CopyTo(buffer);

            if (used > 0) {
                continue;
            }

            if (buffer.Length == LargestBuffer) {
                throw TextFileException.TooLong();
            }

            Array.Resize(ref buffer, Math.Min(2 * buffer.Length, LargestBuffer));
        }
    }

    private static TextFile Of(string address, int index)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Host == "") {
            // Something that is no address can be a key in the wrong setting, so it is not shown.
            return new TextFile($"entry {index + 1}", null);
        }

        var shown = LineText.Cut(uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped), LongestShown);
        var allowed = uri.UserInfo == "" && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);

        return new TextFile(shown, allowed ? uri : null);
    }
}
