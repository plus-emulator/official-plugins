namespace Translator;

/// <summary>Work that goes on after the item of the plugin's queue that started it. Only code on the queue starts it.</summary>
public sealed class SideWork
{
    private volatile Task[] _running = [];

    /// <summary>Ends when all work is done, also work that other work started meanwhile.</summary>
    public async Task IdleAsync()
    {
        while (_running.Where(task => !task.IsCompleted).ToList() is { Count: > 0 } running) {
            await Task.WhenAll(running);
        }
    }

    /// <summary>Runs work beside the queue, so that it never holds up the chat.</summary>
    public void Run(Func<Task> work) => Add(Task.Run(work));

    public void Add(Task work) => _running = [.. _running.Where(task => !task.IsCompleted), work];
}
