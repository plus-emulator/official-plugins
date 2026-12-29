using Plus.Plugin;

namespace Translator;

public enum TranslatorMode
{
    Off,
    Chat,
    Ui,
    Both,
}

[Settings]
public sealed class TranslatorSettings
{
    public TranslatorMode Mode { get; set; } = TranslatorMode.Chat;
    public string AzureKey { get; set; } = "";
    public string AzureRegion { get; set; } = "";
    public string AzureEndpoint { get; set; } = "https://api.cognitive.microsofttranslator.com";

    /// <summary>Language codes, split by commas.</summary>
    public string Languages { get; set; } = "en,da,de,es,fi,fr,it,nl,pt,tr";

    public string HotelLanguage { get; set; } = "en";

    /// <summary>For chat and hotel texts together. Hotel texts use at most half of it. 0 means no limit.</summary>
    public long MonthlyCharacters { get; set; } = 1_900_000;

    /// <summary>0 means no limit.</summary>
    public int CharactersPerMinute { get; set; } = 30_000;

    /// <summary>The characters of one speaker's lines. 0 means no limit.</summary>
    public int PlayerCharactersPerMinute { get; set; } = 600;

    /// <summary>For chat only. 0 means no limit.</summary>
    public long DailyCharacters { get; set; } = 100_000;

    public bool TranslateWhispers { get; set; } = true;

    /// <summary>Kept between 300 and 5000.</summary>
    public int TimeoutMs { get; set; } = 1500;

    /// <summary>Kept between 0 and 200000.</summary>
    public int CacheLines { get; set; } = 20_000;

    public int CacheMinutes { get; set; } = 720;

    /// <summary>The addresses of the text files of the hotel, split by spaces, commas or line breaks.</summary>
    [MaxLength(4000)]
    public string TextFiles { get; set; } = "";

    /// <summary>The characters of hotel texts that go to Azure in one day. 0 means no own limit.</summary>
    public long UiDailyCharacters { get; set; }

    /// <summary>The hashes that one player can ask for in a minute. 0 means no limit.</summary>
    public int PlayerTextsPerMinute { get; set; } = 3_000;

    /// <summary>The characters of hotel texts that go to Azure in one day because one player asked for them. 0 means no limit.</summary>
    public long PlayerTextCharactersPerDay { get; set; } = 50_000;
}
