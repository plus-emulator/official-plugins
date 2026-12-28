using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace Translator.Tests;

/// <summary>The queue of the fake hotel breaks when two calls post at the same time, so they post one at a time.</summary>
public sealed class OneAtATimeQueue(IPluginQueue hotel) : IPluginQueue
{
    private readonly Lock _gate = new();

    public void Post(Func<CancellationToken, ValueTask> work)
    {
        lock (_gate) {
            hotel.Post(work);
        }
    }
}

/// <summary>The plugin as every test starts it.</summary>
public class SteadyPlugin : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (IPluginQueue)builder.Services.Last(service => service.ServiceType == typeof(IPluginQueue)).ImplementationInstance!;
        builder.Services.AddSingleton<IPluginQueue>(new OneAtATimeQueue(hotel));
        base.Configure(builder);
    }
}

/// <summary>The clock of the hotel with a wall clock that a test can set forward or back. The monotonic time does not follow.</summary>
public sealed class ShiftedClock(TimeProvider hotel) : TimeProvider
{
    public TimeSpan Shift { get; set; }

    public override DateTimeOffset GetUtcNow() => hotel.GetUtcNow() + Shift;

    public override TimeZoneInfo LocalTimeZone => hotel.LocalTimeZone;

    public override long TimestampFrequency => hotel.TimestampFrequency;

    public override long GetTimestamp() => hotel.GetTimestamp();
}

public sealed class PluginWithShiftedClock : SteadyPlugin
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

public sealed class PluginWithUnreachablePlayers : SteadyPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (IClientMessages)builder.Services.Last(service => service.ServiceType == typeof(IClientMessages)).ImplementationInstance!;
        builder.Services.AddSingleton<IClientMessages>(new UnreachableClients(hotel));
        base.Configure(builder);
    }
}

/// <summary>The word filter of the hotel, which fails for a text with one of these parts.</summary>
public sealed class FailingWordFilter(IWordFilter hotel) : IWordFilter
{
    public HashSet<string> Failing { get; } = [];

    public ValueTask<FilteredText> CheckAsync(string text, RoomId? room = null) => Failing.Any(text.Contains)
        ? ValueTask.FromException<FilteredText>(new PluginCallException(CallError.RateLimited, "The word filter is busy."))
        : hotel.CheckAsync(text, room);
}

public sealed class PluginWithFailingWordFilter : SteadyPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (IWordFilter)builder.Services.Last(service => service.ServiceType == typeof(IWordFilter)).ImplementationInstance!;
        builder.Services.AddSingleton<IWordFilter>(new FailingWordFilter(hotel));
        base.Configure(builder);
    }
}

/// <summary>A plugin that starts with a day that has 99996 characters already.</summary>
public sealed class PluginWithUsedDay : SteadyPlugin
{
    public const long Used = 99_996;

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        var storage = context.Services.GetRequiredService<IStorage>();
        await storage.Table<DayUsageRow>().UpsertAsync(new DayUsageRow { Day = "2026-12-07", Characters = Used });
        await base.StartAsync(context, cancellation);
    }
}
