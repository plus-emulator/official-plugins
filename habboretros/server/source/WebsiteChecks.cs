namespace HabboRetros;

/// <summary>Asks HabboRetros at login whether a player voted on its website.</summary>
public sealed class WebsiteChecks
{
    /// <summary>Done when every check that runs now has ended and handed its answer to the plugin's queue.</summary>
    public Task IdleAsync() => Task.CompletedTask;
}
