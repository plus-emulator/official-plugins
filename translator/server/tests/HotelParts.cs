using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace Translator.Tests;

/// <summary>The clock of the hotel with a wall clock that a test can set forward or back. The monotonic time does not follow.</summary>
public sealed class ShiftedClock(TimeProvider hotel) : TimeProvider
{
    public TimeSpan Shift { get; set; }

    public override DateTimeOffset GetUtcNow() => hotel.GetUtcNow() + Shift;

    public override TimeZoneInfo LocalTimeZone => hotel.LocalTimeZone;

    public override long TimestampFrequency => hotel.TimestampFrequency;

    public override long GetTimestamp() => hotel.GetTimestamp();
}

public sealed class PluginWithShiftedClock : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (TimeProvider)builder.Services.Last(service => service.ServiceType == typeof(TimeProvider)).ImplementationInstance!;
        builder.Services.AddSingleton<TimeProvider>(new ShiftedClock(hotel));
        base.Configure(builder);
    }
}

/// <summary>The messages of the hotel, with players whom a send cannot reach.</summary>
public sealed class UnreachableClients(IClientMessages hotel) : IClientMessages
{
    public HashSet<PlayerId> Unreachable { get; } = [];

    public bool IsReady(IPlayer player) => hotel.IsReady(player);

    public ValueTask SendAsync(IPlayer player, object message) => Unreachable.Contains(player.Id)
        ? ValueTask.FromException(new PluginCallException(CallError.NotFound, "The player cannot be reached."))
        : hotel.SendAsync(player, message);
}

public sealed class PluginWithUnreachablePlayers : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (IClientMessages)builder.Services.Last(service => service.ServiceType == typeof(IClientMessages)).ImplementationInstance!;
        builder.Services.AddSingleton<IClientMessages>(new UnreachableClients(hotel));
        base.Configure(builder);
    }
}

/// <summary>The word filter of the hotel, which fails for a text with one of these parts, and which a test can watch.</summary>
public sealed class FailingWordFilter(IWordFilter hotel) : IWordFilter
{
    public HashSet<string> Failing { get; } = [];

    /// <summary>The own word filters of the readers fail for a text with one of these parts.</summary>
    public HashSet<string> FailingHide { get; } = [];

    /// <summary>The texts and readers that the plugin asked <see cref="HideForAsync"/> about, in order.</summary>
    public ConcurrentQueue<(string Text, PlayerId[] Readers)> Hides { get; } = new();

    /// <summary>What happens while a check of this text runs.</summary>
    public Func<string, Task> DuringCheck { get; set; } = _ => Task.CompletedTask;

    /// <summary>What happens while the own word filters of readers run on this text.</summary>
    public Func<string, Task> DuringHide { get; set; } = _ => Task.CompletedTask;

    public async ValueTask<FilteredText> CheckAsync(string text, RoomId? room = null)
    {
        await DuringCheck(text);

        return Failing.Any(text.Contains) ? throw new PluginCallException(CallError.RateLimited, "The word filter is busy.") : await hotel.CheckAsync(text, room);
    }

    public async ValueTask<IReadOnlyDictionary<PlayerId, string>> HideForAsync(string text, IReadOnlyCollection<PlayerId> readers)
    {
        Hides.Enqueue((text, [.. readers]));
        await DuringHide(text);

        return FailingHide.Any(text.Contains) ? throw new PluginCallException(CallError.RateLimited, "The word filter is busy.") : await hotel.HideForAsync(text, readers);
    }
}

public sealed class PluginWithFailingWordFilter : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (IWordFilter)builder.Services.Last(service => service.ServiceType == typeof(IWordFilter)).ImplementationInstance!;
        builder.Services.AddSingleton<IWordFilter>(new FailingWordFilter(hotel));
        base.Configure(builder);
    }
}

/// <summary>The calls to Azure, where the call for hotel texts can end with an error that no HTTP answer gives.</summary>
public sealed class FailingAzure(TimeProvider clock) : AzureTranslator(clock)
{
    private int _textCalls;

    public bool Failing { get; set; }

    public int TextCallCount => _textCalls;

    public override Task<TranslateReply> TranslateTextsAsync(Connection connection, IReadOnlyList<string> texts, string from, string to, TimeSpan timeout)
    {
        Interlocked.Increment(ref _textCalls);

        return Failing
            ? Task.FromException<TranslateReply>(new InvalidOperationException("The call for hotel texts failed."))
            : base.TranslateTextsAsync(connection, texts, from, to, timeout);
    }
}

public sealed class PluginWithFailingTextCall : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        base.Configure(builder);
        builder.Services.AddSingleton<AzureTranslator>(services => new FailingAzure(services.GetRequiredService<TimeProvider>()));
    }
}

/// <summary>The queue of the plugin, which can refuse the next piece of work that is handed to it.</summary>
public sealed class FailingQueue(IPluginQueue hotel) : IPluginQueue
{
    private int _failNext;
    private int _failed;

    public int Failed => _failed;

    public void FailNextPost() => Interlocked.Exchange(ref _failNext, 1);

    public void Post(Func<CancellationToken, ValueTask> work)
    {
        if (Interlocked.Exchange(ref _failNext, 0) == 1) {
            Interlocked.Increment(ref _failed);

            throw new InvalidOperationException("The queue failed.");
        }

        hotel.Post(work);
    }
}

public sealed class PluginWithFailingQueue : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (IPluginQueue)builder.Services.Last(service => service.ServiceType == typeof(IPluginQueue)).ImplementationInstance!;
        builder.Services.AddSingleton<IPluginQueue>(new FailingQueue(hotel));
        base.Configure(builder);
    }
}

/// <summary>A plugin that starts with a day that has 99996 characters already.</summary>
public sealed class PluginWithUsedDay : TranslatorPlugin
{
    public const long Used = 99_996;

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var storage = context.Services.GetRequiredService<IStorage>();
        await storage.Table<DayUsageRow>().UpsertAsync(new DayUsageRow { Day = "2026-12-07", Characters = Used });
        await base.StartAsync(context, cancellation);
    }
}
