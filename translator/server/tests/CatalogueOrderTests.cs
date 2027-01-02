using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;
using static Translator.Tests.TextHotels;

namespace Translator.Tests;

/// <summary>
/// A catalogue whose reads a test can hold and fail. It also says which catalogue the plugin may answer from, by these rules: the plugin
/// sees a revision with every answer that has one. Another revision than the newest seen, and a call that fails, close the catalogue.
/// Only pages that were asked for after the last closing, and that have the newest revision seen, open it again.
/// </summary>
public sealed class ScriptedCatalog(ICatalog hotel) : ICatalog
{
    private readonly object _gate = new();
    private readonly Queue<TaskCompletionSource<bool>> _held = new();
    private int _newest;
    private int _closings;
    private (int Revision, int Closings)? _read;
    private int _revisionsToFail;
    private bool _failsNextPages;

    public bool HoldsPages { get; set; }

    public int Failures { get; private set; }

    public int PageReads { get; private set; }

    public int HeldReads
    {
        get
        {
            lock (_gate) {
                return _held.Count;
            }
        }
    }

    /// <summary>The revision whose open pages the plugin may use, or null when it may use none.</summary>
    public int? Usable
    {
        get
        {
            lock (_gate) {
                return _read is { } read && read.Revision == _newest && read.Closings == _closings ? read.Revision : null;
            }
        }
    }

    public void FailNextRevision()
    {
        lock (_gate) {
            _revisionsToFail++;
        }
    }

    public void FailNextPages()
    {
        lock (_gate) {
            _failsNextPages = true;
        }
    }

    public void StopFailing()
    {
        lock (_gate) {
            (_revisionsToFail, _failsNextPages) = (0, false);
        }
    }

    /// <summary>Lets the oldest held read of the pages end, with the pages or with an error.</summary>
    public void Release(bool fails)
    {
        TaskCompletionSource<bool>? held;

        lock (_gate) {
            _held.TryDequeue(out held);
        }

        held?.SetResult(fails);
    }

    public async ValueTask<int> RevisionAsync()
    {
        lock (_gate) {
            if (_revisionsToFail > 0) {
                _revisionsToFail--;
                Close();

                throw new PluginCallException(CallError.RateLimited, "Too many calls.");
            }
        }

        var revision = await hotel.RevisionAsync();

        lock (_gate) {
            See(revision);
        }

        return revision;
    }

    public async ValueTask<CatalogPages> PagesAsync()
    {
        TaskCompletionSource<bool>? held = null;
        bool fails;
        int began;

        lock (_gate) {
            PageReads++;
            (began, fails, _failsNextPages) = (_closings, _failsNextPages, false);

            if (HoldsPages) {
                held = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _held.Enqueue(held);
            }
        }

        // The pages are those of the time of the ask, however late the answer comes.
        var pages = await hotel.PagesAsync();

        if (held != null) {
            fails |= await held.Task;
        }

        lock (_gate) {
            if (fails) {
                Close();

                throw new PluginCallException(CallError.Unavailable, "The catalogue is not available.");
            }

            var isAfterTheLastClosing = began == _closings;
            See(pages.Revision);

            // A newer revision that only these pages show does not make them old.
            if (isAfterTheLastClosing && pages.Revision == _newest) {
                _read = (pages.Revision, _closings);
            }
        }

        return pages;
    }

    private void Close()
    {
        _closings++;
        Failures++;
    }

    private void See(int revision)
    {
        if (revision != _newest) {
            _closings++;
            _newest = Math.Max(_newest, revision);
        }
    }
}

/// <summary>A file with one text and a file that always fails, whose answers a test can hold.</summary>
public sealed class HeldFiles : IAsyncDisposable
{
    private readonly Queue<TaskCompletionSource> _held = new();
    private readonly LocalServer _server;
    private readonly byte[] _body;
    private volatile bool _holds;

    public HeldFiles(string text)
    {
        _body = Encoding.UTF8.GetBytes(HotelJson.Flat(text));
        _server = new LocalServer(AnswerAsync);
    }

    public string Addresses => $"{_server.Url}/good.json {_server.Url}/broken.json";

    public bool Holds
    {
        get => _holds;
        set => _holds = value;
    }

    public int Held
    {
        get
        {
            lock (_held) {
                return _held.Count;
            }
        }
    }

    public void ReleaseOne()
    {
        TaskCompletionSource? held;

        lock (_held) {
            _held.TryDequeue(out held);
        }

        held?.SetResult();
    }

    public async ValueTask DisposeAsync()
    {
        _holds = false;

        while (Held > 0) {
            ReleaseOne();
        }

        await _server.DisposeAsync();
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        try {
            if (_holds) {
                var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                lock (_held) {
                    _held.Enqueue(held);
                }

                await held.Task;
            }

            context.Response.StatusCode = context.Request.Url!.AbsolutePath == "/good.json" ? 200 : 500;
            context.Response.ContentType = "application/json";
            context.Response.ContentLength64 = _body.Length;
            await context.Response.OutputStream.WriteAsync(_body);
            context.Response.Close();
        }
        catch (Exception) {
            // The plugin closed the connection.
        }
    }
}

/// <summary>Takes hotel texts and answers none of them, so that no translation of them is ever saved.</summary>
public sealed class SilentAzure(TimeProvider clock) : AzureTranslator(clock)
{
    public override Task<TranslateReply> TranslateTextsAsync(Connection connection, IReadOnlyList<string> texts, string from, string to, TimeSpan timeout) =>
        Task.FromResult(new TranslateReply(CallResult.Done));
}

public sealed class PluginForManyOrders : TranslatorPlugin
{
    private const string Staff = "catalog.staff";

    public static readonly string[] Colours = ["Red", "Blue", "Green"];

    /// <summary>The caption and the first text of a page, which have saved translations.</summary>
    public static string[] SavedTexts(int page) => [$"{Colours[page]} chairs", $"Sit on the {Colours[page]} one."];

    /// <summary>A text of the page without a saved translation, which goes to Azure when it is asked for.</summary>
    public static string UnsavedText(int page) => $"Look at the {Colours[page]} one.";

    public static CatalogPageInfo[] Pages(IReadOnlySet<int> closed) => Colours
        .Select((_, page) => new CatalogPageInfo(page + 1, -1, SavedTexts(page)[0], [SavedTexts(page)[1], UnsavedText(page)], closed.Contains(page) ? Staff : ""))
        .ToArray();

    public override void Configure(IPluginBuilder builder)
    {
        var clock = (TimeProvider)builder.Services.Last(service => service.ServiceType == typeof(TimeProvider)).ImplementationInstance!;
        var catalogue = (ICatalog)builder.Services.Last(service => service.ServiceType == typeof(ICatalog)).ImplementationInstance!;
        builder.Services.AddSingleton<TimeProvider>(new JumpingClock(clock));
        builder.Services.AddSingleton<ICatalog>(new ScriptedCatalog(catalogue));
        base.Configure(builder);
        builder.Services.AddSingleton<AzureTranslator>(services => new SilentAzure(services.GetRequiredService<TimeProvider>()));
    }

    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(Pages(new HashSet<int>()));

        return base.StartAsync(context, cancellation);
    }
}

/// <summary>
/// Runs catalogue changes, failing and slow reads, file reads, runs of the job and passing time in a random order. After each event, no text
/// of a page that is closed, or that the plugin may not use, is answered with a translation or goes to Azure. Texts of files stay known, and
/// at the end the open texts are known again. A failure names its seed, which gives the same events again.
/// </summary>
public sealed class CatalogueOrderTests
{
    private const int Seeds = 300;
    private const int Events = 30;
    private const string FileText = "Words of a file";

    private static string Translated(string text) => $"[de] {text}";

    [Fact]
    public async Task InEveryOrderNoClosedTextIsAnsweredOrSentAndTheOpenTextsComeBack()
    {
        await using var azure = new FakeAzure();

        await Parallel.ForEachAsync(Enumerable.Range(1, Seeds), new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (seed, _) =>
        {
            var events = new List<string>();

            try {
                await RunAsync(azure, new Random(seed), events);
            }
            catch (Exception e) {
                Assert.Fail($"Seed {seed}: {e.Message}\nEvents: {string.Join(", ", events)}");
            }
        });
    }

    private enum Event
    {
        OpenOrClose,
        Job,
        JobLater,
        FailRevision,
        HoldPages,
        ReleasePages,
        ReleasePagesWithError,
        StopHoldingPages,
        FailPages,
        HoldFiles,
        ReleaseFile,
        StopHoldingFiles,
        DayPasses,
    }

    private sealed class Run(FakeHotel hotel, HeldFiles files)
    {
        // How often each event comes, in the order of Event. Loads last for several events only when reads are held often.
        private static readonly int[] Weights = [4, 1, 2, 2, 3, 2, 1, 1, 1, 3, 4, 1, 1];
        private readonly HashSet<int> _closed = [];

        // The closed pages of each revision. The plugin starts with the second one.
        private readonly Dictionary<int, HashSet<int>> _published = new() { [2] = [] };
        private int _revision = 2;

        private ScriptedCatalog Catalogue => (ScriptedCatalog)hotel.Services.GetRequiredService<ICatalog>();

        private JumpingClock Clock => (JumpingClock)hotel.Services.GetRequiredService<TimeProvider>();

        /// <summary>Runs the queue until no load runs, or the load that runs waits for a held read.</summary>
        private async Task RestAsync()
        {
            var known = hotel.Services.GetRequiredService<KnownTexts>();
            var waited = Stopwatch.StartNew();

            while (true) {
                await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));

                if (!known.IsLoading || Catalogue.HeldReads > 0 || files.Held > 0) {
                    return;
                }

                Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "A load neither ends nor waits for a held read.");
                await Task.Delay(1);
            }
        }

        private async Task RunJobAsync()
        {
            await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
            await RestAsync();
        }

        public string Start(Random random)
        {
            (Catalogue.HoldsPages, files.Holds) = (random.Next(2) == 0, random.Next(2) == 0);

            return $"start with pages {(Catalogue.HoldsPages ? "held" : "free")} and files {(files.Holds ? "held" : "free")}";
        }

        public async Task<string> NextAsync(Random random)
        {
            var (what, page) = (Pick(random), random.Next(PluginForManyOrders.Colours.Length));

            switch (what) {
                case Event.OpenOrClose:
                    var opens = _closed.Remove(page);

                    if (!opens) {
                        _closed.Add(page);
                    }

                    hotel.LoadCatalog(PluginForManyOrders.Pages(_closed));
                    _published[++_revision] = [.. _closed];

                    return $"{(opens ? "open" : "close")} {PluginForManyOrders.Colours[page]}";
                case Event.Job:
                    await RunJobAsync();

                    return "job";
                case Event.JobLater:
                    Clock.Jump += TimeSpan.FromMinutes(10);
                    await RunJobAsync();

                    return "job ten minutes later";
                case Event.FailRevision:
                    Catalogue.FailNextRevision();

                    return "fail the next revision call";
                case Event.HoldPages:
                    Catalogue.HoldsPages = true;

                    return "hold the reads of the pages";
                case Event.ReleasePages:
                    Catalogue.Release(false);

                    return "release a read of the pages";
                case Event.ReleasePagesWithError:
                    Catalogue.Release(true);

                    return "release a read of the pages with an error";
                case Event.StopHoldingPages:
                    Catalogue.HoldsPages = false;

                    return "stop holding the pages";
                case Event.FailPages:
                    Catalogue.FailNextPages();

                    return "fail the next read of the pages";
                case Event.HoldFiles:
                    files.Holds = true;

                    return "hold the files";
                case Event.ReleaseFile:
                    files.ReleaseOne();

                    return "release a file";
                case Event.StopHoldingFiles:
                    files.Holds = false;

                    return "stop holding the files";
                default:
                    Clock.Jump += TimeSpan.FromDays(1);

                    return "a day passes";
            }
        }

        private Event Pick(Random random)
        {
            var left = random.Next(Weights.Sum());

            return Enum.GetValues<Event>().First(what => (left -= Weights[(int)what]) < 0);
        }

        /// <summary>Asks for every text that may not be used now, and for the text of the file.</summary>
        public async Task CheckAsync(FakePlayer player)
        {
            await RestAsync();
            var usable = Catalogue.Usable;
            var closed = Enumerable.Range(0, PluginForManyOrders.Colours.Length)
                .Where(page => usable is not { } revision || _published[revision].Contains(page))
                .ToList();
            var texts = closed.SelectMany(page => PluginForManyOrders.SavedTexts(page).Append(PluginForManyOrders.UnsavedText(page))).ToArray();
            var budget = hotel.Services.GetRequiredService<Budget>();
            var (sent, answered) = (budget.Month.TextCharacters, player.TextAnswers().Count);

            await hotel.AskAsync(player, [.. texts, FileText]);
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));

            var answers = player.TextAnswers().Skip(answered).ToList();

            foreach (var text in texts) {
                Assert.True(answers.All(answer => answer.Hash != HashOf(text) || answer.Text == ""), $"The closed text '{text}' was answered.");
            }

            Assert.True(budget.Month.TextCharacters == sent, "A closed text went to Azure.");
            Assert.True(answers.Any(answer => answer.Hash == HashOf(FileText) && answer.Text == Translated(FileText)), "The text of the file was not answered.");
        }

        /// <summary>Lets every read end well, runs the job, and asks for all texts.</summary>
        public async Task EndAsync()
        {
            (Catalogue.HoldsPages, files.Holds) = (false, false);
            Catalogue.StopFailing();

            for (var run = 0; run < 4; run++) {
                while (Catalogue.HeldReads > 0 || files.Held > 0) {
                    Catalogue.Release(false);
                    files.ReleaseOne();
                    await RestAsync();
                }

                await RunJobAsync();
            }

            var player = await hotel.JoinAsync("Greta", "de");
            var pages = Enumerable.Range(0, PluginForManyOrders.Colours.Length).ToList();
            var texts = pages.SelectMany(PluginForManyOrders.SavedTexts).ToArray();
            var answers = await hotel.TranslateTextsAsync(player, texts);

            foreach (var (text, answer) in texts.Zip(answers)) {
                var isClosed = _closed.Any(page => PluginForManyOrders.SavedTexts(page).Contains(text));
                Assert.True(isClosed ? answer is null or "" : answer == Translated(text),
                    $"At the end the {(isClosed ? "closed" : "open")} text '{text}' got the answer '{answer ?? "none"}'.");
            }

            var warnings = hotel.Warnings().Count(warning => warning.Contains("catalogue", StringComparison.OrdinalIgnoreCase));
            Assert.True(warnings <= Catalogue.Failures, $"{warnings} warnings about the catalogue after {Catalogue.Failures} failed calls.");
            // At most one read of the pages for each run of the job, each revision and each failed call. More is a busy loop.
            var most = (int)hotel.Now.TotalMinutes + _revision + Catalogue.Failures;
            Assert.True(Catalogue.PageReads <= most, $"The pages were read {Catalogue.PageReads} times, more than {most}.");
        }
    }

    private static async Task RunAsync(FakeAzure azure, Random random, List<string> events)
    {
        await using var files = new HeldFiles(FileText);
        await using var hotel = await TextHotels.StartAsync<PluginForManyOrders>(azure, files.Addresses, ("monthly_characters", "0"),
            ("characters_per_minute", "0"), ("player_texts_per_minute", "0"), ("player_text_characters_per_day", "0"));

        foreach (var text in Enumerable.Range(0, PluginForManyOrders.Colours.Length).SelectMany(PluginForManyOrders.SavedTexts).Append(FileText)) {
            await hotel.SaveAsync("de", text, Translated(text));
        }

        var player = await hotel.JoinAsync("Hans", "de");
        var run = new Run(hotel, files);
        // Half of the seeds start with slow reads, so that loads that last happen often.
        events.Add(run.Start(random));

        for (var number = 0; number < Events; number++) {
            events.Add(await run.NextAsync(random));
            await run.CheckAsync(player);
        }

        events.Add("the end");
        await run.EndAsync();
    }
}
