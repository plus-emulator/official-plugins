using Plus.Plugin;

namespace Translator;

public enum Setup
{
    Ready,
    NoKey,
    BadKey,
    EndpointRefused,
}

/// <param name="Endpoint">Without a slash at the end.</param>
/// <param name="Region">Empty for a resource that needs no region.</param>
public sealed record Connection(string Endpoint, string Key, string Region)
{
    // A record writes all its values, and the key must never reach a log line.
    public override string ToString() => Endpoint;
}

/// <summary>The settings of the owner at one moment, checked and kept within their limits.</summary>
public sealed record Config
{
    public static readonly TimeSpan LongestTimeout = TimeSpan.FromSeconds(5);

    public const int LongestCode = 16;

    public required TranslatorMode Mode { get; init; }

    /// <summary>Null when <see cref="Setup"/> is not <see cref="Setup.Ready"/>.</summary>
    public required Connection? Connection { get; init; }

    public required Setup Setup { get; init; }

    /// <summary>The languages that a player can pick.</summary>
    public required IReadOnlyList<string> Languages { get; init; }

    /// <summary>The codes in the settings that are not offered, because they are no language code or Azure does not know them.</summary>
    public required IReadOnlyList<string> DroppedCodes { get; init; }

    public required string HotelLanguage { get; init; }
    public required long MonthlyCharacters { get; init; }

    /// <summary>The characters of chat in a day.</summary>
    public required long DailyCharacters { get; init; }

    /// <summary>The characters of hotel texts in a day.</summary>
    public required long UiDailyCharacters { get; init; }

    public required int CharactersPerMinute { get; init; }
    public required int PlayerCharactersPerMinute { get; init; }

    /// <summary>The hashes of hotel texts that one player can ask for in a minute.</summary>
    public required int PlayerTextsPerMinute { get; init; }

    /// <summary>The characters of hotel texts that go to Azure in a day because of one player.</summary>
    public required long PlayerTextCharactersPerDay { get; init; }

    public required bool TranslateWhispers { get; init; }
    public required TimeSpan Timeout { get; init; }
    public required int CacheLines { get; init; }
    public required TimeSpan CacheTime { get; init; }

    /// <summary>Every address of the setting, also those that the plugin does not read.</summary>
    public required IReadOnlyList<TextFile> TextFiles { get; init; }

    /// <summary>The part of a month that hotel texts can use. The other half is always there for chat.</summary>
    public long TextCharactersPerMonth => MonthlyCharacters == 0 ? long.MaxValue : MonthlyCharacters / 2;

    /// <summary>The part of a minute that hotel texts can use. The other half is always there for chat.</summary>
    public long TextCharactersPerMinute => CharactersPerMinute == 0 ? long.MaxValue : CharactersPerMinute / 2;

    /// <summary>The Azure that translates, or null when nothing is translated.</summary>
    public Connection? ServiceConnection => Mode == TranslatorMode.Off ? null : Connection;

    /// <summary>Where chat goes for translation, or null when chat is not translated.</summary>
    public Connection? ChatConnection => Mode is TranslatorMode.Chat or TranslatorMode.Both ? Connection : null;

    /// <summary>Where hotel texts go for translation, or null when they are not translated.</summary>
    public Connection? TextConnection => Mode is TranslatorMode.Ui or TranslatorMode.Both ? Connection : null;

    /// <param name="valid">The codes that Azure knows, or null when they are not known.</param>
    public static Config From(TranslatorSettings settings, IReadOnlySet<string>? valid)
    {
        var (setup, connection) = Connect(settings);
        var codes = $"{settings.Languages},{settings.HotelLanguage}"
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var languages = codes.Where(code => code.Length <= LongestCode && LineText.IsLanguageCode(code) && valid?.Contains(code) != false).ToList();

        return new Config
        {
            Mode = settings.Mode,
            Connection = connection,
            Setup = setup,
            Languages = languages,
            DroppedCodes = codes.Except(languages).ToList(),
            HotelLanguage = Find(languages, settings.HotelLanguage.Trim()) ?? languages.FirstOrDefault() ?? "",
            MonthlyCharacters = Math.Max(settings.MonthlyCharacters, 0),
            DailyCharacters = Math.Max(settings.DailyCharacters, 0),
            UiDailyCharacters = Math.Max(settings.UiDailyCharacters, 0),
            CharactersPerMinute = Math.Max(settings.CharactersPerMinute, 0),
            PlayerCharactersPerMinute = Math.Max(settings.PlayerCharactersPerMinute, 0),
            PlayerTextsPerMinute = Math.Max(settings.PlayerTextsPerMinute, 0),
            PlayerTextCharactersPerDay = Math.Max(settings.PlayerTextCharactersPerDay, 0),
            TranslateWhispers = settings.TranslateWhispers,
            Timeout = TimeSpan.FromMilliseconds(Math.Clamp(settings.TimeoutMs, 300, (int)LongestTimeout.TotalMilliseconds)),
            CacheLines = Math.Clamp(settings.CacheLines, 0, 200_000),
            CacheTime = TimeSpan.FromMinutes(Math.Max(settings.CacheMinutes, 0)),
            TextFiles = TextFile.ListOf(settings.TextFiles),
        };
    }

    /// <summary>The offered language with this code, ignoring case, or null.</summary>
    public string? Offered(string code) => Find(Languages, code);

    public string LanguageOf(IPlayer player) => Offered(player.Data<Choice>().Language) ?? HotelLanguage;

    private static string? Find(IReadOnlyList<string> languages, string code) =>
        languages.FirstOrDefault(language => language.Equals(code, StringComparison.OrdinalIgnoreCase));

    private static (Setup, Connection?) Connect(TranslatorSettings settings)
    {
        var (key, region) = (settings.AzureKey.Trim(), settings.AzureRegion.Trim());

        if (key == "") {
            return (Setup.NoKey, null);
        }

        if (Endpoint(settings.AzureEndpoint.Trim()) is not { } endpoint) {
            return (Setup.EndpointRefused, null);
        }

        return IsPlainAscii(key) && IsPlainAscii(region) ? (Setup.Ready, new Connection(endpoint, key, region)) : (Setup.BadKey, null);
    }

    /// <summary>The key goes to this address, so only an address of Azure or of this machine is taken.</summary>
    private static string? Endpoint(string address)
    {
        // Uri folds other letters into ASCII ones, so the address itself is checked and not the host that Uri reads.
        if (!IsPlainAscii(address) || !Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.UserInfo != "") {
            return null;
        }

        var azure = uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host.EndsWith(".microsofttranslator.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".cognitiveservices.azure.com", StringComparison.OrdinalIgnoreCase));
        var local = uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;

        return azure || local ? uri.GetLeftPart(UriPartial.Path).TrimEnd('/') : null;
    }

    private static bool IsPlainAscii(string text) => text.All(character => character is > ' ' and < '\u007f');
}

/// <summary>Gives the config that belongs to the settings of this moment. Only code on the plugin's queue uses it.</summary>
public sealed class CurrentConfig(ISettings<TranslatorSettings> settings)
{
    private (TranslatorSettings Settings, Config Config)? _read;
    private IReadOnlySet<string>? _valid;

    public Config Value
    {
        get
        {
            var now = settings.Value;

            if (_read is not { } read || !ReferenceEquals(read.Settings, now)) {
                _read = read = (now, Config.From(now, _valid));
            }

            return read.Config;
        }
    }

    /// <summary>Offers only languages with these codes from now on.</summary>
    public void Limit(IReadOnlySet<string> valid)
    {
        _valid = valid;
        _read = null;
    }
}
