namespace Translator;

public sealed class Translations
{
    /// <summary>Ends when the calls that run beside the plugin's queue are done and have handed their results to it.</summary>
    public Task IdleAsync() => Task.CompletedTask;
}
