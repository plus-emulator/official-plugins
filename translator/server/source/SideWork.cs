namespace Translator;

/// <summary>Work that runs beside the plugin's queue, so that it never holds up the chat. Only code on the queue starts it.</summary>
public sealed class SideWork
{
    private volatile Task[] _running = [];

    /// <summary>Ends when the work that was started is done and has handed its results to the queue.</summary>
    public Task IdleAsync() => Task.WhenAll(_running);

    public void Run(Func<Task> work) => _running = [.. _running.Where(task => !task.IsCompleted), Task.Run(work)];
}
