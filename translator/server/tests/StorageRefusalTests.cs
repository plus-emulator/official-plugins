using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>What a test lets storage refuse, and how often the plugin tried to write.</summary>
public sealed class StorageFaults
{
    private readonly List<Type> _writes = [];
    private readonly List<Type> _reads = [];

    /// <summary>The row classes whose reads fail.</summary>
    public HashSet<Type> RefusedReads { get; } = [];

    /// <summary>The row classes whose writes fail.</summary>
    public HashSet<Type> RefusedWrites { get; } = [];

    public CallError Error { get; set; } = CallError.Unavailable;

    /// <summary>This many reads of saved hotel texts from now on fail.</summary>
    public int TextReadsToRefuse { get; set; }

    /// <summary>A read of saved hotel texts fails when it asks for the text of one of these hashes.</summary>
    public HashSet<string> RefusedTexts { get; } = [];

    /// <summary>The reads of this row class, also those that failed.</summary>
    public int ReadsOf<TRow>() => _reads.Count(row => row == typeof(TRow));

    /// <summary>The writes of this row class, also those that failed.</summary>
    public int WritesOf<TRow>() => _writes.Count(row => row == typeof(TRow));

    public ValueTask<T> Read<TRow, T>(Func<ValueTask<T>> read, IEnumerable<object>? keys = null)
    {
        _reads.Add(typeof(TRow));

        if (typeof(TRow) == typeof(TextRow) && TextReadsToRefuse > 0) {
            TextReadsToRefuse--;

            return ValueTask.FromException<T>(Refusal());
        }

        var isRefused = RefusedReads.Contains(typeof(TRow))
            || typeof(TRow) == typeof(TextRow) && (keys?.Any(key => RefusedTexts.Any(hash => $"{key}".Contains(hash))) ?? false);

        return isRefused ? ValueTask.FromException<T>(Refusal()) : read();
    }

    public ValueTask<T> Write<TRow, T>(Func<ValueTask<T>> write)
    {
        _writes.Add(typeof(TRow));

        return RefusedWrites.Contains(typeof(TRow)) ? ValueTask.FromException<T>(Refusal()) : write();
    }

    private PluginCallException Refusal() => new(Error, "Storage refused.");
}

/// <summary>The tables of the plugin, which can refuse.</summary>
public sealed class RefusingStorage(IStorage hotel, StorageFaults faults) : IStorage
{
    public StorageFaults Faults => faults;

    public ITable<TRow> Table<TRow>() where TRow : class, new() => new RefusingTable<TRow>(hotel.Table<TRow>(), faults);

    public ValueTask TransactionAsync(Func<IStorage, ValueTask> work) => hotel.TransactionAsync(inner => work(new RefusingStorage(inner, faults)));
}

public sealed class RefusingTable<TRow>(ITable<TRow> table, StorageFaults faults) : ITable<TRow> where TRow : class, new()
{
    public ValueTask<TRow?> GetAsync(params object[] key) => faults.Read<TRow, TRow?>(() => table.GetAsync(key));

    public ValueTask<IReadOnlyList<TRow>> GetManyAsync(IEnumerable<object> keys)
    {
        var asked = keys.ToList();

        return faults.Read<TRow, IReadOnlyList<TRow>>(() => table.GetManyAsync(asked), asked);
    }

    public ValueTask<IReadOnlyList<TRow>> RangeAsync<TValue>(Expression<Func<TRow, TValue>> column, TValue from, TValue to, int limit, bool descending = false) =>
        faults.Read<TRow, IReadOnlyList<TRow>>(() => table.RangeAsync(column, from, to, limit, descending));

    public ValueTask<IReadOnlyList<TRow>> WhereAsync<TValue>(Expression<Func<TRow, TValue>> column, TValue value, int limit) =>
        faults.Read<TRow, IReadOnlyList<TRow>>(() => table.WhereAsync(column, value, limit));

    public ValueTask<IReadOnlyList<TRow>> TopAsync<TValue>(Expression<Func<TRow, TValue>> column, int count) =>
        faults.Read<TRow, IReadOnlyList<TRow>>(() => table.TopAsync(column, count));

    public ValueTask<long> CountAsync() => faults.Read<TRow, long>(() => table.CountAsync());

    public async ValueTask UpsertAsync(TRow row) => await faults.Write<TRow, bool>(async () =>
    {
        await table.UpsertAsync(row);

        return true;
    });

    public ValueTask<long> AddAsync(Expression<Func<TRow, long>> column, long amount, params object[] key) =>
        faults.Write<TRow, long>(() => table.AddAsync(column, amount, key));

    public ValueTask<bool> DeleteAsync(params object[] key) => faults.Write<TRow, bool>(() => table.DeleteAsync(key));
}

public sealed class PluginWithRefusingStorage : TranslatorPlugin
{
    public override void Configure(IPluginBuilder builder)
    {
        var hotel = (IStorage)builder.Services.Last(service => service.ServiceType == typeof(IStorage)).ImplementationInstance!;
        builder.Services.AddSingleton<IStorage>(new RefusingStorage(hotel, new StorageFaults()));
        base.Configure(builder);
    }
}

/// <summary>When the count is saved, and what the plugin does while storage refuses.</summary>
public sealed class StorageRefusalTests
{
    private const string Door = "Open the door";
    private const string Window = "Close the window";

    private static StorageFaults FaultsOf(FakeHotel hotel) => ((RefusingStorage)hotel.Services.GetRequiredService<IStorage>()).Faults;

    private static async Task<(FakeHotel Hotel, FakePlayer Frank)> TalkAsync(FakeAzure azure)
    {
        var hotel = await Hotels.StartRecordingFailuresAsync<PluginWithRefusingStorage>(azure);
        var frank = await hotel.JoinAsync("Frank", "en");
        await hotel.JoinAsync("Hans", "de");

        return (hotel, frank);
    }

    private static async Task<(long? Month, long? Day)> SavedCountAsync(FakeHotel hotel) =>
        ((await hotel.Storage.Table<UsageRow>().GetAsync("2026-12"))?.Characters, (await hotel.Storage.Table<DayUsageRow>().GetAsync("2026-12-07"))?.Characters);

    private static void AssertNoError(FakeHotel hotel)
    {
        Assert.Empty(hotel.Failures);
        Assert.DoesNotContain(hotel.Log, line => line.Level == PluginLogLevel.Error);
    }

    [Fact]
    public async Task TheCountIsSavedWithinASecondOfACall()
    {
        await using var azure = new FakeAzure();
        var (hotel, frank) = await TalkAsync(azure);
        await using var _ = hotel;

        await hotel.ChatAsync(frank, "Hello");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));

        Assert.Equal((5, 5), await SavedCountAsync(hotel));
        Assert.Equal((5, 1), await hotel.UsageAsync());
    }

    [Fact]
    public async Task TheCountIsSavedOnlyAfterAChange()
    {
        await using var azure = new FakeAzure();
        var (hotel, frank) = await TalkAsync(azure);
        await using var _ = hotel;
        var faults = FaultsOf(hotel);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(5));
        Assert.Equal((0, 0), (faults.WritesOf<UsageRow>(), faults.WritesOf<DayUsageRow>()));

        await hotel.ChatAsync(frank, "Hello");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(10));
        Assert.Equal((1, 1), (faults.WritesOf<UsageRow>(), faults.WritesOf<DayUsageRow>()));

        await hotel.ChatAsync(frank, "World");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(10));
        Assert.Equal((2, 2), (faults.WritesOf<UsageRow>(), faults.WritesOf<DayUsageRow>()));
    }

    [Theory]
    [InlineData(CallError.Unavailable)]
    [InlineData(CallError.RateLimited)]
    public async Task ACountThatStorageRefusesIsKeptAndSavedWhenStorageComesBack(CallError error)
    {
        await using var azure = new FakeAzure();
        var (hotel, frank) = await TalkAsync(azure);
        await using var _ = hotel;
        var faults = FaultsOf(hotel);
        faults.Error = error;
        faults.RefusedWrites.UnionWith([typeof(UsageRow), typeof(DayUsageRow)]);

        await hotel.ChatAsync(frank, "Hello");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(50));

        Assert.Single(hotel.Warnings());
        Assert.Equal((null, null), await SavedCountAsync(hotel));
        AssertNoError(hotel);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(2, hotel.Warnings().Count());
        AssertNoError(hotel);

        await hotel.ChatAsync(frank, "World");
        faults.RefusedWrites.Clear();
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(1));

        Assert.Equal((10, 10), await SavedCountAsync(hotel));
        Assert.Equal((10, 2), await hotel.UsageAsync());
        Assert.Equal(2, hotel.Warnings().Count());
        AssertNoError(hotel);
    }

    [Fact]
    public async Task ACountThatStorageRefusedIsSavedWhenThePluginStops()
    {
        await using var azure = new FakeAzure();
        var (hotel, frank) = await TalkAsync(azure);
        await using var _ = hotel;
        var faults = FaultsOf(hotel);
        faults.RefusedWrites.UnionWith([typeof(UsageRow), typeof(DayUsageRow)]);
        await hotel.ChatAsync(frank, "Hello");
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(2));

        faults.RefusedWrites.Clear();
        await hotel.StopAsync();

        Assert.Equal((5, 5), await SavedCountAsync(hotel));
        AssertNoError(hotel);
    }

    private static async Task<(FakeHotel Hotel, FakePlayer Hans)> ReadTextsAsync(FakeAzure azure, TextServer files)
    {
        var hotel = await TextHotels.StartAsync<PluginWithRefusingStorage>(azure, files.Texts("/texts.json", Door, Window));
        await hotel.SaveAsync("de", Door, "Öffne die Tür");

        return (hotel, await hotel.JoinAsync("Hans", "de"));
    }

    [Theory]
    [InlineData(CallError.Unavailable)]
    [InlineData(CallError.RateLimited)]
    [InlineData(CallError.Invalid)]
    public async Task WhileTheSavedTextsCannotBeReadThereIsNoAnswerAndNoCall(CallError error)
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var (hotel, hans) = await ReadTextsAsync(azure, files);
        await using var _ = hotel;
        var faults = FaultsOf(hotel);
        faults.Error = error;
        faults.RefusedReads.Add(typeof(TextRow));

        var answers = await hotel.TranslateTextsAsync(hans, Door, Window);

        Assert.Equal([null, null], answers);
        Assert.Empty(hans.TextAnswers());
        Assert.Empty(azure.TranslateCalls);
        Assert.Empty(hotel.Failures);

        faults.RefusedReads.Clear();
        // Nothing of the refused ask waits for a later call.
        await hotel.PassMinutesAsync(2);
        Assert.Empty(azure.TranslateCalls);
        Assert.Equal(["Öffne die Tür", $"[de] {Window}"], await hotel.TranslateTextsAsync(hans, Door, Window));
        Assert.Equal([Window], azure.SentTexts());
    }

    [Fact]
    public async Task ARefusedReadOfTheSavedTextsGivesAtMostOneWarningAMinute()
    {
        await using var azure = new FakeAzure();
        await using var files = new TextServer();
        var (hotel, hans) = await ReadTextsAsync(azure, files);
        await using var _ = hotel;
        FaultsOf(hotel).RefusedReads.Add(typeof(TextRow));

        await hotel.TranslateTextsAsync(hans, Door);
        await hotel.TranslateTextsAsync(hans, Window);
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(50));
        await hotel.TranslateTextsAsync(hans, Door);

        var warning = Assert.Single(hotel.Warnings());
        Assert.DoesNotContain(Door, warning);
        Assert.DoesNotContain(Window, warning);

        await hotel.AdvanceAsync(TimeSpan.FromSeconds(11));
        await hotel.TranslateTextsAsync(hans, Door);

        Assert.Equal(2, hotel.Warnings().Count());
        Assert.Empty(hotel.Failures);
    }
}
