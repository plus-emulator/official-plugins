using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace Translator;

public class TranslatorPlugin : PluginBase
{
    private Budget? _budget;
    private KnownTexts? _known;
    private ClientSender? _sender;

    public override void Configure(IPluginBuilder builder) => builder.Services
        .AddSingleton<CurrentConfig>()
        .AddSingleton<AzureTranslator>()
        .AddSingleton<TranslationCache>()
        .AddSingleton<ServiceHealth>()
        .AddSingleton<ClientSender>()
        .AddSingleton<Translations>();

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var translations = context.Services.GetRequiredService<Translations>();
        var known = _known = context.Services.GetRequiredService<KnownTexts>();
        var kept = context.Services.GetRequiredService<KeptAsks>();
        var config = context.Services.GetRequiredService<CurrentConfig>();
        var queue = context.Services.GetRequiredService<IPluginQueue>();
        _sender = context.Services.GetRequiredService<ClientSender>();
        _budget = context.Services.GetRequiredService<Budget>();
        await _budget.LoadAsync();
        await FollowSettingsAsync();
        context.Services.GetRequiredService<ISettings<TranslatorSettings>>().Changed += () => queue.Post(_ => FollowSettingsAsync());

        ValueTask FollowSettingsAsync()
        {
            known.Refresh();

            if (config.Value.TextConnection == null) {
                kept.Clear();
            }

            return translations.RefreshAsync();
        }
    }

    public override ValueTask StopAsync(CancellationToken cancellation)
    {
        // First, because a call that waits for a thread can start at any moment.
        _budget?.GiveBackUnsent();
        _sender?.Stop();
        _known?.Stop();

        return _budget?.StopAsync(cancellation) ?? ValueTask.CompletedTask;
    }
}

public static class Permissions
{
    [PermissionKey(Description = "Uses :translator to see the state of the translations")]
    public const string Status = "translator.status";
}

[Command("translator", Description = "Shows the state of the translations", Permission = Permissions.Status)]
public sealed class StatusCommand(CurrentConfig config, ServiceHealth health, Budget budget, KnownTexts known) : ICommand
{
    private const int LongestWhisper = 512;

    public ValueTask ExecuteAsync(CommandContext context)
    {
        var (now, month, day) = (config.Value, budget.Month, budget.Day);
        context.Reply($"Chat translation: {StateOf(now, now.ChatConnection, true)}. Mode: {now.Mode}. Azure key: {(now.Setup == Setup.NoKey ? "not set" : "set")}.");
        context.Reply(LineText.Cut($"Hotel language: {now.HotelLanguage}. Languages: {string.Join(", ", now.Languages)}.", LongestWhisper));
        context.Reply($"Characters in {month.Month}: {month.Characters} ({Limit(now.MonthlyCharacters)}), in {month.Calls} calls. On {day.Day}: {budget.ChatToday} ({Limit(now.DailyCharacters)}).");
        context.Reply(LineText.Cut($"Hotel texts: {StateOf(now, now.TextConnection, false)}.{(now.TextConnection == null ? "" : KnownNow(now, month, day))}", LongestWhisper));

        return ValueTask.CompletedTask;
    }

    private string KnownNow(Config now, UsageRow month, DayUsageRow day)
    {
        var found = known.IsLoading ? "The texts are being read" : $"{known.Count} texts are known, from {known.FileCount} files{(known.IsCatalogueInUse ? " and the catalogue" : "")}";
        var unread = string.Join(", ", known.IsCatalogueMissing ? known.UnreadFiles.Append("the catalogue") : known.UnreadFiles);
        var ofMonth = now.MonthlyCharacters == 0 ? "no limit" : $"limit {now.TextCharactersPerMonth}";

        return $" {found}. Characters on {day.Day}: {day.TextCharacters} ({Limit(now.UiDailyCharacters)}). In {month.Month}: {month.TextCharacters} ({ofMonth}).{(unread == "" ? "" : $" Not read: {unread}")}";
    }

    private static string Limit(long characters) => characters == 0 ? "no limit" : $"limit {characters}";

    /// <param name="connection">Where these texts go, or null when the mode has them off.</param>
    /// <param name="isChat">False for hotel texts, which have other limits.</param>
    private string StateOf(Config now, Connection? connection, bool isChat) => now switch
    {
        { Setup: Setup.EndpointRefused } => "off, because the endpoint in azure_endpoint is refused. It must be an https address of Azure Translator",
        { Setup: Setup.NoKey } => "off, because azure_key is empty",
        { Setup: Setup.BadKey } => "off, because azure_key or azure_region has a character that cannot be in it",
        _ when connection == null => "off, because of the mode",
        _ when budget.IsMonthUsedUp => $"at the limit in monthly_characters. Until the next month (UTC), only {(isChat ? "lines from memory" : "saved texts")} are translated",
        _ when isChat && budget.IsDayUsedUp => "at the limit in daily_characters. Until the next day (UTC), only lines from memory are translated",
        _ when health.Pause is { } pause => $"paused until {pause.Until:yyyy-MM-dd HH:mm:ss} UTC, because {ReasonOf(pause.Reason)}",
        _ when !isChat && budget.IsTextMonthRefused => "at the limit for hotel texts in monthly_characters. Until the next month (UTC), only saved texts are translated",
        _ when !isChat && budget.IsTextDayRefused => "at the limit in ui_daily_characters. Until the next day (UTC), only saved texts are translated",
        _ => "on",
    };

    private static string ReasonOf(PauseReason reason) => reason switch
    {
        PauseReason.TooManyCalls => "Azure got too many calls",
        PauseReason.NoQuota => "Azure gives this key no more translations. The free plan may be used up",
        PauseReason.KeyRefused => "Azure did not accept the key or the region",
        _ => "Azure did not answer well five times in a row",
    };
}
