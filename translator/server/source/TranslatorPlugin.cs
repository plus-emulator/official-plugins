using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace Translator;

public class TranslatorPlugin : PluginBase
{
    private Budget? _budget;

    public override void Configure(IPluginBuilder builder) => builder.Services
        .AddSingleton<CurrentConfig>()
        .AddSingleton<AzureTranslator>()
        .AddSingleton<TranslationCache>()
        .AddSingleton<ServiceHealth>()
        .AddSingleton<Translations>();

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var translations = context.Services.GetRequiredService<Translations>();
        var queue = context.Services.GetRequiredService<IPluginQueue>();
        _budget = context.Services.GetRequiredService<Budget>();
        await _budget.LoadAsync();
        await translations.RefreshAsync();
        context.Services.GetRequiredService<ISettings<TranslatorSettings>>().Changed += () => queue.Post(_ => translations.RefreshAsync());
    }

    public override ValueTask StopAsync(CancellationToken cancellation) => _budget?.SaveAsync() ?? ValueTask.CompletedTask;
}

public static class Permissions
{
    [PermissionKey(Description = "Uses :translator to see the state of chat translation")]
    public const string Status = "translator.status";
}

[Command("translator", Description = "Shows the state of chat translation", Permission = Permissions.Status)]
public sealed class StatusCommand(CurrentConfig config, ServiceHealth health, Budget budget) : ICommand
{
    private const int LongestWhisper = 512;

    public ValueTask ExecuteAsync(CommandContext context)
    {
        var (now, month) = (config.Value, budget.Month);
        var limit = now.MonthlyCharacters == 0 ? "no limit" : $"limit {now.MonthlyCharacters}";
        context.Reply($"Chat translation: {StateOf(now)}. Mode: {now.Mode}. Azure key: {(now.Setup == Setup.NoKey ? "not set" : "set")}.");
        context.Reply(LineText.Cut($"Hotel language: {now.HotelLanguage}. Languages: {string.Join(", ", now.Languages)}.", LongestWhisper));
        context.Reply($"Characters in {month.Month}: {month.Characters} ({limit}), in {month.Calls} calls.");

        return ValueTask.CompletedTask;
    }

    private string StateOf(Config now) => now switch
    {
        { Setup: Setup.EndpointRefused } => "off, because the endpoint in azure_endpoint is refused. It must be an https address of Azure Translator",
        { Setup: Setup.NoKey } => "off, because azure_key is empty",
        { Setup: Setup.BadKey } => "off, because azure_key or azure_region has a character that cannot be in it",
        { ChatConnection: null } => "off, because of the mode",
        _ when health.Pause is { } pause => $"paused until {pause.Until:yyyy-MM-dd HH:mm:ss} UTC, because {ReasonOf(pause.Reason)}",
        _ => "on",
    };

    private static string ReasonOf(PauseReason reason) => reason switch
    {
        PauseReason.TooManyCalls => "Azure got too many calls",
        PauseReason.NoQuota => "Azure gives this key no more translations. The free plan may be used up",
        PauseReason.KeyRefused => "Azure did not accept the key",
        _ => "Azure did not answer well five times in a row",
    };
}
