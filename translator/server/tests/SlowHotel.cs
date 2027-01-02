using System.Linq.Expressions;
using Plus.Plugin;

namespace Translator.Tests;

/// <summary>Holds the calls that pass it while <see cref="Holds"/> is true, until <see cref="Release"/>.</summary>
public sealed class Gate
{
    private readonly Queue<TaskCompletionSource> _waiting = new();
    private volatile bool _holds;

    public bool Holds
    {
        get => _holds;
        set => _holds = value;
    }

    public int Waiting
    {
        get
        {
            lock (_waiting) {
                return _waiting.Count;
            }
        }
    }

    public async ValueTask PassAsync()
    {
        TaskCompletionSource held;

        lock (_waiting) {
            if (!_holds) {
                return;
            }

            held = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting.Enqueue(held);
        }

        await held.Task;
    }

    /// <summary>Lets the calls go on that wait now.</summary>
    public void Release()
    {
        TaskCompletionSource[] held;

        lock (_waiting) {
            held = [.. _waiting];
            _waiting.Clear();
        }

        foreach (var call in held) {
            call.SetResult();
        }
    }
}

/// <summary>The places where a test can make the plugin wait for its hotel.</summary>
public sealed class Gates
{
    /// <summary>Reads of saved translations of hotel texts.</summary>
    public Gate Reads { get; } = new();

    /// <summary>Saves of translations of hotel texts.</summary>
    public Gate Saves { get; } = new();

    /// <summary>Messages with hotel texts to a client.</summary>
    public Gate Sends { get; } = new();

    public int Waiting => Reads.Waiting + Saves.Waiting + Sends.Waiting;

    /// <summary>The rows that storage takes and does not keep.</summary>
    public Func<TextRow, bool> Loses { get; set; } = _ => false;

    /// <summary>Called at the moment when the plugin sends hotel texts to a player, before the message is held.</summary>
    public Action<IPlayer, TextsMessage>? Sent { get; set; }

    /// <summary>Called when the plugin asks whether the client of a player is there.</summary>
    public Action ReadyAsked { get; set; } = () => { };

    public void Release()
    {
        Reads.Release();
        Saves.Release();
        Sends.Release();
    }
}

public sealed class GatedStorage(IStorage hotel, Gates gates) : IStorage
{
    public Gates Gates => gates;

    public ITable<TRow> Table<TRow>() where TRow : class, new() =>
        typeof(TRow) == typeof(TextRow) ? (ITable<TRow>)(object)new GatedTexts(hotel.Table<TextRow>(), gates) : hotel.Table<TRow>();

    public ValueTask TransactionAsync(Func<IStorage, ValueTask> work) => hotel.TransactionAsync(work);
}

public sealed class GatedTexts(ITable<TextRow> table, Gates gates) : ITable<TextRow>
{
    public ValueTask<TextRow?> GetAsync(params object[] key) => table.GetAsync(key);

    public async ValueTask<IReadOnlyList<TextRow>> GetManyAsync(IEnumerable<object> keys)
    {
        var wanted = keys.ToList();
        await gates.Reads.PassAsync();

        return await table.GetManyAsync(wanted);
    }

    public ValueTask<IReadOnlyList<TextRow>> RangeAsync<TValue>(Expression<Func<TextRow, TValue>> column, TValue from, TValue to, int limit, bool descending = false) =>
        table.RangeAsync(column, from, to, limit, descending);

    public ValueTask<IReadOnlyList<TextRow>> WhereAsync<TValue>(Expression<Func<TextRow, TValue>> column, TValue value, int limit) => table.WhereAsync(column, value, limit);

    public ValueTask<IReadOnlyList<TextRow>> TopAsync<TValue>(Expression<Func<TextRow, TValue>> column, int count) => table.TopAsync(column, count);

    public ValueTask<long> CountAsync() => table.CountAsync();

    public async ValueTask UpsertAsync(TextRow row)
    {
        await gates.Saves.PassAsync();

        if (!gates.Loses(row)) {
            await table.UpsertAsync(row);
        }
    }

    public ValueTask<long> AddAsync(Expression<Func<TextRow, long>> column, long amount, params object[] key) => table.AddAsync(column, amount, key);

    public ValueTask<bool> DeleteAsync(params object[] key) => table.DeleteAsync(key);
}

public sealed class GatedClients(IClientMessages hotel, Gates gates) : IClientMessages
{
    public bool IsReady(IPlayer player)
    {
        gates.ReadyAsked();

        return hotel.IsReady(player);
    }

    public async ValueTask SendAsync(IPlayer player, object message)
    {
        if (message is TextsMessage texts) {
            gates.Sent?.Invoke(player, texts);
            await gates.Sends.PassAsync();
        }

        await hotel.SendAsync(player, message);
    }
}

/// <summary>The queue of the plugin, which counts what is handed to it.</summary>
public sealed class CountingQueue(IPluginQueue hotel) : IPluginQueue
{
    private int _posts;

    public int Posts => Volatile.Read(ref _posts);

    public void Post(Func<CancellationToken, ValueTask> work)
    {
        hotel.Post(work);
        Interlocked.Increment(ref _posts);
    }
}
