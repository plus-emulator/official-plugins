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
public sealed class ScriptedCatalog(ICatalog hotel, IPluginQueue queue) : ICatalog
{
    private readonly object _gate = new();
    private readonly Queue<TaskCompletionSource<(bool Fails, bool Newest)>> _held = new();
    private readonly Queue<TaskCompletionSource<bool>> _heldRevisions = new();
    private int _newest;
    private int _closings;
    private (int Revision, int Closings)? _read;
    private int _revisionsToFail;
    private bool _failsNextPages;
    private int _undelivered;

    /// <summary>The answers to calls of loads that the test does not hold and that the queue has not delivered.</summary>
    public int Undelivered => Volatile.Read(ref _undelivered);

    public bool HoldsPages { get; set; }

    /// <summary>Runs on the queue before an answer that can close the catalogue reaches the plugin there.</summary>
    public Action BeforeClosingOnTheQueue { get; set; } = () => { };

    /// <summary>Holds the revision calls of loads. The job calls on the plugin's queue, so its call cannot be held.</summary>
    public bool HoldsRevisions { get; set; }

    public int HeldRevisions
    {
        get
        {
            lock (_gate) {
                return _heldRevisions.Count;
            }
        }
    }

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

    /// <summary>Lets the oldest held read of the pages end, with an error, or with the pages of the ask or those of now.</summary>
    public void Release(bool fails, bool newest = false)
    {
        TaskCompletionSource<(bool, bool)>? held;

        lock (_gate) {
            _held.TryDequeue(out held);
        }

        held?.SetResult((fails, newest));
    }

    public void ReleaseRevision(bool fails)
    {
        TaskCompletionSource<bool>? held;

        lock (_gate) {
            _heldRevisions.TryDequeue(out held);
        }

        held?.SetResult(fails);
    }

    public async ValueTask<int> RevisionAsync()
    {
        TaskCompletionSource<bool>? held = null;
        var isOfTheJob = IsCallOfTheJob();

        lock (_gate) {
            if (HoldsRevisions && !isOfTheJob) {
                held = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _heldRevisions.Enqueue(held);
            }
        }

        var fails = false;

        if (isOfTheJob) {
            BeforeClosingOnTheQueue();
        }

        if (held != null) {
            fails = await held.Task;
        }
        else if (!isOfTheJob) {
            await InQueueAsync();
        }

        lock (_gate) {
            if (!fails && _revisionsToFail > 0) {
                _revisionsToFail--;
                fails = true;
            }

            if (fails) {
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

    private static bool IsCallOfTheJob() => new StackTrace().GetFrames().Any(frame => frame.GetMethod() is { DeclaringType: { } type } method
        && (type == typeof(KnownTexts) && method.Name == nameof(KnownTexts.RunAsync)
            || type.DeclaringType == typeof(KnownTexts) && type.Name.Contains($"<{nameof(KnownTexts.RunAsync)}>")));

    public async ValueTask<CatalogPages> PagesAsync()
    {
        TaskCompletionSource<(bool Fails, bool Newest)>? held = null;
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

        var pages = await hotel.PagesAsync();

        if (held == null) {
            await InQueueAsync();
        }
        else {
            var released = await held.Task;
            fails |= released.Fails;
            pages = released.Newest ? await hotel.PagesAsync() : pages;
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

    // An answer that the test does not hold arrives within a step of the queue, so that it never races a message that goes out.
    private Task InQueueAsync()
    {
        var delivered = new TaskCompletionSource();
        Interlocked.Increment(ref _undelivered);
        queue.Post(_ =>
        {
            // Without a context, the plugin takes the answer on this thread before the step ends.
            var context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);

            try {
                BeforeClosingOnTheQueue();
                Interlocked.Decrement(ref _undelivered);
                delivered.SetResult();
            }
            finally {
                SynchronizationContext.SetSynchronizationContext(context);
            }

            return ValueTask.CompletedTask;
        });

        return delivered.Task;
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

/// <summary>Translates hotel texts, and holds each answer until the test hands it over.</summary>
public sealed class HeldAzure(TimeProvider clock) : AzureTranslator(clock)
{
    private readonly List<TaskCompletionSource> _held = [];
    private int _entered;

    /// <summary>Called with the texts of each call at the time of the call.</summary>
    public Action<IReadOnlyList<string>> Called { get; set; } = _ => { };

    public int Entered => Volatile.Read(ref _entered);

    public int Held
    {
        get
        {
            lock (_held) {
                return _held.Count;
            }
        }
    }

    public void Release()
    {
        TaskCompletionSource[] held;

        lock (_held) {
            held = [.. _held];
            _held.Clear();
        }

        foreach (var call in held) {
            call.SetResult();
        }
    }

    public override async Task<TranslateReply> TranslateTextsAsync(Connection connection, IReadOnlyList<string> texts, string from, string to, TimeSpan timeout)
    {
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Called(texts);

        lock (_held) {
            _held.Add(held);
        }

        Interlocked.Increment(ref _entered);
        await held.Task;

        return new TranslateReply(CallResult.Done) { HotelTexts = texts.Select(text => $"[{to}] {text}").ToList() };
    }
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
        T Of<T>() => (T)builder.Services.Last(service => service.ServiceType == typeof(T)).ImplementationInstance!;

        var gates = new Gates { Loses = row => row.Text.Contains("Look at the") };
        var (clock, catalogue, queue, storage, client) = (Of<TimeProvider>(), Of<ICatalog>(), Of<IPluginQueue>(), Of<IStorage>(), Of<IClientMessages>());
        builder.Services.AddSingleton(gates);
        builder.Services.AddSingleton<TimeProvider>(new JumpingClock(clock));
        builder.Services.AddSingleton<ICatalog>(new ScriptedCatalog(catalogue, queue));
        builder.Services.AddSingleton<IPluginQueue>(new CountingQueue(queue));
        builder.Services.AddSingleton<IStorage>(new GatedStorage(storage, gates));
        builder.Services.AddSingleton<IClientMessages>(new GatedClients(client, gates));
        base.Configure(builder);
        builder.Services.AddSingleton<AzureTranslator>(services => new HeldAzure(services.GetRequiredService<TimeProvider>()));
    }

    public override ValueTask StartAsync(IPluginContext context, CancellationToken cancellation)
    {
        context.Services.GetRequiredService<FakeHotel>().LoadCatalog(Pages(new HashSet<int>()));

        return base.StartAsync(context, cancellation);
    }
}

/// <summary>
/// Runs catalogue changes, failing and slow calls, slow storage and messages, asks of players, runs of the job and passing time in a random
/// order. No text of a page that is closed, or that the plugin may not use, goes to Azure or goes out to a player, judged at the moment of
/// the call and of the message. Texts of files stay known, the state names the catalogue only while it is in use, and at the end the open
/// texts are known again. A failure names its seed, which gives the same events again.
/// </summary>
public sealed class CatalogueOrderTests
{
    private const int Seeds = 300;
    private const int Events = 40;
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
        Ask,
        AnswerAzure,
        FailRevision,
        HoldRevisions,
        ReleaseRevision,
        ReleaseRevisionWithError,
        HoldPages,
        ReleasePages,
        ReleaseNewestPages,
        ReleasePagesWithError,
        FailPages,
        HoldFiles,
        ReleaseFile,
        HoldReads,
        HoldSaves,
        HoldSends,
        Unblock,
        StopHolding,
        DayPasses,
    }

    private sealed class Run
    {
        // How often each event comes, in the order of Event. Loads and answers last for several events only when calls are held often.
        private static readonly int[] Weights = [5, 1, 3, 4, 3, 1, 3, 4, 1, 2, 2, 1, 1, 1, 2, 3, 3, 2, 2, 0, 1, 1];

        // While a step waits for storage or a message, the queue runs nothing, and only these can happen.
        private static readonly int[] WeightsWhileBlocked = [4, 0, 0, 0, 2, 1, 0, 5, 1, 0, 2, 1, 1, 1, 0, 2, 0, 0, 0, 3, 0, 0];

        private readonly FakeHotel _hotel;
        private readonly HeldFiles _files;
        private readonly List<FakePlayer> _askers = [];
        private readonly FakePlayer _staff;
        private readonly HashSet<int> _closed = [];
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _violations = new();

        // The closed pages of each revision. The plugin starts with the second one.
        private readonly Dictionary<int, HashSet<int>> _published = new() { [2] = [] };
        private int _revision = 2;

        // A step of the plugin's queue that waits for storage or for a message to go out.
        private Task? _step;

        private Run(FakeHotel hotel, HeldFiles files, FakePlayer staff)
        {
            (_hotel, _files, _staff) = (hotel, files, staff);
            Gates.Sent = CheckMessage;
            Azure.Called = CheckCall;
            var budget = hotel.Services.GetRequiredService<Budget>();
            // A closing on the queue must not come between the last check of a call and its begin, which is on another thread. A call
            // that the plugin counted and then did not make never begins, so this wait ends after a while.
            Catalogue.BeforeClosingOnTheQueue = () => SpinWait.SpinUntil(() => Azure.Entered >= budget.Month.Calls, TimeSpan.FromMilliseconds(100));
        }

        private ScriptedCatalog Catalogue => (ScriptedCatalog)_hotel.Services.GetRequiredService<ICatalog>();

        private JumpingClock Clock => (JumpingClock)_hotel.Services.GetRequiredService<TimeProvider>();

        private Gates Gates => _hotel.Services.GetRequiredService<Gates>();

        private HeldAzure Azure => (HeldAzure)_hotel.Services.GetRequiredService<AzureTranslator>();

        private CountingQueue Queue => (CountingQueue)_hotel.Services.GetRequiredService<IPluginQueue>();

        private int HeldByLoad => Catalogue.HeldReads + Catalogue.HeldRevisions + _files.Held;

        private static IEnumerable<int> Pages => Enumerable.Range(0, PluginForManyOrders.Colours.Length);

        private static string[] AllTexts => [.. Pages.SelectMany(page => PluginForManyOrders.SavedTexts(page).Append(PluginForManyOrders.UnsavedText(page)))];

        public static async Task<Run> StartAsync(FakeHotel hotel, HeldFiles files, Random random)
        {
            var run = new Run(hotel, files, await hotel.StaffAsync());
            run._askers.Add(await hotel.JoinAsync("Hans", "de"));
            run._askers.Add(await hotel.JoinAsync("Luca", "de"));

            // Half of the seeds start with each kind of call held, so that long waits happen often.
            (run.Catalogue.HoldsPages, run.Catalogue.HoldsRevisions, run._files.Holds) = (random.Next(2) == 0, random.Next(2) == 0, random.Next(2) == 0);
            (run.Gates.Reads.Holds, run.Gates.Saves.Holds, run.Gates.Sends.Holds) = (random.Next(2) == 0, random.Next(2) == 0, random.Next(2) == 0);

            return run;
        }

        private static int PageOf(string text) => Pages.FirstOrDefault(page => text.Contains(PluginForManyOrders.Colours[page]), -1);

        private bool IsOpen(int? revision, int page) => revision is { } known && !_published[known].Contains(page);

        private void CheckMessage(IPlayer player, TextsMessage message)
        {
            var usable = Catalogue.Usable;

            foreach (var answer in message.Texts) {
                if (AllTexts.FirstOrDefault(text => HashOf(text) == answer.Hash) is not { } text) {
                    continue;
                }

                if (usable == null) {
                    _violations.Enqueue($"'{text}' got the answer '{answer.Text}' while the catalogue may not be used.");
                }
                else if (answer.Text != "" && !IsOpen(usable, PageOf(text))) {
                    _violations.Enqueue($"The closed text '{text}' was answered.");
                }
            }
        }

        private void CheckCall(IReadOnlyList<string> texts)
        {
            var usable = Catalogue.Usable;

            foreach (var text in texts.Where(text => PageOf(text) >= 0)) {
                if (!IsOpen(usable, PageOf(text))) {
                    _violations.Enqueue($"The closed text '{text}' went to Azure.");
                }
            }
        }

        /// <summary>
        /// Runs the queue until nothing more happens without the test: no load runs, or the load that runs waits for a held call, or a step
        /// of the queue waits for storage or a message.
        /// </summary>
        private async Task SettleAsync()
        {
            var known = _hotel.Services.GetRequiredService<KnownTexts>();
            var budget = _hotel.Services.GetRequiredService<Budget>();
            var waited = Stopwatch.StartNew();

            while (true) {
                if (_step is { IsCompleted: true }) {
                    await _step;
                    _step = null;
                }

                if (_step == null) {
                    await StartStepAsync(() => _hotel.PublishAsync(new RoomLoaded(Hotels.Garden)));
                }

                // A call that the plugin counted is on its way to Azure.
                if (Azure.Entered == budget.Month.Calls
                    && (_step != null ? Gates.Waiting > 0 : !known.IsLoading || HeldByLoad > 0)) {
                    return;
                }

                Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "The plugin neither ends its work nor waits for a held call.");
                await Task.Delay(1);
            }
        }

        private async Task StartStepAsync(Func<Task> start)
        {
            var step = start();

            if (step.IsCompleted) {
                await step;
            }
            else {
                _step = step;
            }
        }

        private async Task DriveAsync(Func<Task> start)
        {
            await StartStepAsync(start);
            await SettleAsync();
        }

        /// <summary>Lets the next run of the jobs send the texts that wait.</summary>
        private async Task SendWaitingTextsAsync()
        {
            if (_step == null) {
                await DriveAsync(() => _hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250)));
            }
        }

        /// <summary>Hands a held call its answer, and waits until the plugin has it.</summary>
        private async Task AnswerAsync(int held, Action release, Func<bool> hasArrived)
        {
            if (held == 0) {
                return;
            }

            var posts = Queue.Posts;
            release();
            var waited = Stopwatch.StartNew();

            while (!hasArrived() && Queue.Posts < posts + held) {
                Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "The plugin did not go on after an answer.");
                await Task.Delay(1);
            }

            if (_step == null) {
                await SettleAsync();
            }
        }

        // A load goes on to its next call, or it hands something to the queue.
        private Task AnswerLoadAsync(int held, Action release) => AnswerAsync(Math.Min(held, 1), release, () => HeldByLoad > 0 || Catalogue.Undelivered > 0);

        public async Task<string> NextAsync(Random random)
        {
            var (what, page) = (Pick(random, _step == null ? Weights : WeightsWhileBlocked), random.Next(PluginForManyOrders.Colours.Length));
            var name = what.ToString();

            switch (what) {
                case Event.OpenOrClose:
                    if (!_closed.Remove(page)) {
                        _closed.Add(page);
                    }

                    _hotel.LoadCatalog(PluginForManyOrders.Pages(_closed));
                    _published[++_revision] = [.. _closed];
                    name = $"{(_closed.Contains(page) ? "close" : "open")} {PluginForManyOrders.Colours[page]}";
                    break;
                case Event.Job:
                    await DriveAsync(() => _hotel.AdvanceAsync(TimeSpan.FromMinutes(1)));
                    break;
                case Event.JobLater:
                    Clock.Jump += TimeSpan.FromMinutes(10);
                    await DriveAsync(() => _hotel.AdvanceAsync(TimeSpan.FromMinutes(1)));
                    break;
                case Event.Ask:
                    var asker = _askers[page % _askers.Count];
                    name = $"{asker.Name} asks";
                    await DriveAsync(() => _hotel.AskAsync(asker, [.. AllTexts, FileText]));
                    await SendWaitingTextsAsync();
                    break;
                case Event.AnswerAzure:
                    var calls = Azure.Held;
                    await AnswerAsync(calls, Azure.Release, () => false);
                    break;
                case Event.FailRevision:
                    Catalogue.FailNextRevision();
                    break;
                case Event.HoldRevisions:
                    Catalogue.HoldsRevisions = true;
                    break;
                case Event.ReleaseRevision:
                case Event.ReleaseRevisionWithError:
                    await AnswerLoadAsync(Catalogue.HeldRevisions, () => Catalogue.ReleaseRevision(what == Event.ReleaseRevisionWithError));
                    break;
                case Event.HoldPages:
                    Catalogue.HoldsPages = true;
                    break;
                case Event.ReleasePages:
                case Event.ReleaseNewestPages:
                case Event.ReleasePagesWithError:
                    await AnswerLoadAsync(Catalogue.HeldReads,
                        () => Catalogue.Release(what == Event.ReleasePagesWithError, what == Event.ReleaseNewestPages));
                    break;
                case Event.FailPages:
                    Catalogue.FailNextPages();
                    break;
                case Event.HoldFiles:
                    _files.Holds = true;
                    break;
                case Event.ReleaseFile:
                    await AnswerLoadAsync(_files.Held, _files.ReleaseOne);
                    break;
                case Event.HoldReads:
                    Gates.Reads.Holds = true;
                    break;
                case Event.HoldSaves:
                    Gates.Saves.Holds = true;
                    break;
                case Event.HoldSends:
                    Gates.Sends.Holds = true;
                    break;
                case Event.Unblock:
                    Gates.Release();
                    await SettleAsync();
                    await SendWaitingTextsAsync();
                    break;
                case Event.StopHolding:
                    (Catalogue.HoldsPages, Catalogue.HoldsRevisions, _files.Holds) = (false, false, false);
                    (Gates.Reads.Holds, Gates.Saves.Holds, Gates.Sends.Holds) = (false, false, false);
                    break;
                default:
                    Clock.Jump += TimeSpan.FromDays(1);
                    break;
            }

            return name;
        }

        private static Event Pick(Random random, int[] weights)
        {
            var left = random.Next(weights.Sum());

            return Enum.GetValues<Event>().First(what => (left -= weights[(int)what]) < 0);
        }

        private void AssertNoViolation() => Assert.True(_violations.IsEmpty, string.Join(' ', _violations));

        /// <summary>
        /// While the queue runs: asks for every text that may not be used now and for the text of the file, and reads the state. Storage and
        /// messages do not wait for this.
        /// </summary>
        public async Task CheckAsync()
        {
            AssertNoViolation();

            if (_step != null) {
                return;
            }

            var held = (Gates.Reads.Holds, Gates.Saves.Holds, Gates.Sends.Holds);
            (Gates.Reads.Holds, Gates.Saves.Holds, Gates.Sends.Holds) = (false, false, false);
            var player = _askers[0];
            var usable = Catalogue.Usable;
            var texts = Pages.Where(page => !IsOpen(usable, page))
                .SelectMany(page => PluginForManyOrders.SavedTexts(page).Append(PluginForManyOrders.UnsavedText(page)))
                .ToArray();
            var answered = player.TextAnswers().Count;

            await DriveAsync(() => _hotel.AskAsync(player, [.. texts, FileText]));
            await SendWaitingTextsAsync();

            var answers = player.TextAnswers().Skip(answered).ToList();
            Assert.True(answers.Any(answer => answer.Hash == HashOf(FileText) && answer.Text == Translated(FileText)), "The text of the file was not answered.");
            var status = await _hotel.StatusAsync(_staff);
            Assert.True(Catalogue.Usable != null || !status.Contains("and the catalogue"), $"The state names a catalogue that may not be used: {status}");
            AssertNoViolation();

            (Gates.Reads.Holds, Gates.Saves.Holds, Gates.Sends.Holds) = held;
        }

        /// <summary>Lets every call end well, runs the job, and asks for all texts.</summary>
        public async Task EndAsync()
        {
            (Catalogue.HoldsPages, Catalogue.HoldsRevisions, _files.Holds) = (false, false, false);
            (Gates.Reads.Holds, Gates.Saves.Holds, Gates.Sends.Holds) = (false, false, false);
            Catalogue.StopFailing();

            for (var run = 0; run < 4; run++) {
                while (Gates.Waiting > 0 || HeldByLoad > 0 || Azure.Held > 0) {
                    Gates.Release();
                    await SettleAsync();
                    await AnswerAsync(Azure.Held, Azure.Release, () => false);
                    await AnswerLoadAsync(Catalogue.HeldRevisions, () => Catalogue.ReleaseRevision(false));
                    await AnswerLoadAsync(Catalogue.HeldReads, () => Catalogue.Release(false));
                    await AnswerLoadAsync(_files.Held, _files.ReleaseOne);
                    await SettleAsync();
                }

                await DriveAsync(() => _hotel.AdvanceAsync(TimeSpan.FromMinutes(1)));
            }

            var player = await _hotel.JoinAsync("Greta", "de");
            var texts = Pages.SelectMany(PluginForManyOrders.SavedTexts).ToArray();
            var answers = await _hotel.TranslateTextsAsync(player, texts);

            foreach (var (text, answer) in texts.Zip(answers)) {
                var isClosed = _closed.Contains(PageOf(text));
                Assert.True(isClosed ? answer is null or "" : answer == Translated(text),
                    $"At the end the {(isClosed ? "closed" : "open")} text '{text}' got the answer '{answer ?? "none"}'.");
            }

            AssertNoViolation();
            var warnings = _hotel.Warnings().Count(warning => warning.Contains("catalogue", StringComparison.OrdinalIgnoreCase));
            Assert.True(warnings <= Catalogue.Failures, $"{warnings} warnings about the catalogue after {Catalogue.Failures} failed calls.");
            // At most one read of the pages for each run of the job, each revision and each failed call. More is a busy loop.
            var most = (int)_hotel.Now.TotalMinutes + _revision + Catalogue.Failures;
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

        var run = await Run.StartAsync(hotel, files, random);

        for (var number = 0; number < Events; number++) {
            events.Add(await run.NextAsync(random));
            await run.CheckAsync();
        }

        events.Add("the end");
        await run.EndAsync();
    }
}
