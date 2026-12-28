using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace Translator;

public class TranslatorPlugin : PluginBase
{
    public override void Configure(IPluginBuilder builder) => builder.Services.AddSingleton<Translations>();
}

public static class Permissions
{
    [PermissionKey(Description = "Uses :translator to see the state of chat translation")]
    public const string Status = "translator.status";
}

[Command("translator", Description = "Shows the state of chat translation", Permission = Permissions.Status)]
public sealed class StatusCommand : ICommand
{
    public ValueTask ExecuteAsync(CommandContext context) => ValueTask.CompletedTask;
}
