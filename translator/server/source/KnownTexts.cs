using Plus.Plugin;

namespace Translator;

/// <summary>
/// The texts of the hotel that can be translated: those of the files in the setting text_files and those of the catalogue.
/// Reading and sorting them runs beside the plugin's queue. Every field belongs to the queue.
/// </summary>
[Schedule("00:01:00")]
public sealed class KnownTexts(CurrentConfig config, ICatalog catalog, IPluginQueue queue, TimeProvider clock, IPluginLog log) : IScheduledJob
{
    private const int MostFiles = 20;
    private static readonly TimeSpan FileLife = TimeSpan.FromDays(1);
    private static readonly TimeSpan FileRetry = TimeSpan.FromMinutes(10);

    private sealed record FailedFile(TextFile File, string Reason);

    /// <summary>What one load found. It never changes, so the queue can use it while the next load runs.</summary>
    /// <param name="Texts">A part for each file, and then the part of the catalogue.</param>
    /// <param name="IsCatalogueRead">False while the newest catalogue is not read. Then the part of the catalogue is empty.</param>
    private sealed record Loaded(TextCollection Texts, bool IsCatalogueRead, IReadOnlyList<FailedFile> Failed)
    {
        public static readonly Loaded Nothing = new(new TextCollection([new TextIndex()]), false, []);

        public Loaded WithoutCatalogue() => WithCatalogueOf(Nothing);

        public Loaded WithCatalogueOf(Loaded other) =>
            this with { Texts = new TextCollection([.. Texts.Parts.SkipLast(1), other.Texts.Parts[^1]]), IsCatalogueRead = other.IsCatalogueRead };
    }

    private readonly SideWork _loads = new();

    // Null while hotel texts are not translated.
    private IReadOnlyList<TextFile>? _files;
    private Loaded _loaded = Loaded.Nothing;
    private CancellationTokenSource? _loading;

    /// <summary>
    /// Goes up when the plugin sees another revision of the catalogue, and when a call for the catalogue fails. A page can be closed from then
    /// on, so the texts of the catalogue go, and pages that were asked for earlier are not used.
    /// </summary>
    private int _closings;

    /// <summary>The revision that the plugin saw last.</summary>
    private int? _revision;

    /// <summary>The revision with a page that is too large to read. It stays too large until the hotel loads another catalogue.</summary>
    private int? _tooLarge;

    private long _filesReadAt;
    private long _filesTriedAt;
    private bool _isFull;

    public bool IsLoading => _loading != null;

    /// <summary>False while a text that is not found can still come, because something is not read.</summary>
    public bool IsComplete => !IsLoading && _loaded.IsCatalogueRead && _loaded.Failed.Count == 0;

    /// <summary>True from the time that the catalogue could not be read until the plugin has read it again.</summary>
    public bool IsCatalogueMissing { get; private set; }

    public int Count => _loaded.Texts.Count;

    /// <summary>The number of files whose texts are known.</summary>
    public int FileCount => _loaded.Texts.Parts.Count(part => part.File != null);

    /// <summary>The files that are refused or that failed, as <see cref="TextFile.Shown"/>.</summary>
    public IEnumerable<string> UnreadFiles => (_files ?? []).Where(file => file.Address == null || _loaded.Failed.Any(failed => failed.File == file)).Select(file => file.Shown);

    private List<TextFile> ReadableFiles => (_files ?? []).Where(file => file.Address != null).ToList();

    /// <summary>Ends when the load that runs beside the plugin's queue is done and has handed its result to it.</summary>
    public Task IdleAsync() => _loads.IdleAsync();

    public string? Find(string hash) => _loaded.Texts.Find(hash);

    /// <summary>Follows the settings: at the start and after a change of the owner.</summary>
    public void Refresh()
    {
        var now = config.Value;
        var files = now.TextConnection == null ? null : now.TextFiles.Take(MostFiles).ToList();

        if (files == null ? _files == null : _files != null && _files.SequenceEqual(files)) {
            return;
        }

        Stop();
        (_files, _loaded, _isFull) = (files, Loaded.Nothing, false);

        if (files == null) {
            return;
        }

        if (now.TextFiles.Count > MostFiles) {
            log.Warning($"The setting text_files has {now.TextFiles.Count} addresses. Only the first {MostFiles} are read.");
        }

        foreach (var file in files.Where(file => file.Address == null)) {
            log.Warning($"The setting text_files has an address that is not read: {file.Shown}. It must start with https://, or with http:// for this server itself, and have no user or password.");
        }

        Load(ReadableFiles);
    }

    /// <summary>Ends the load that runs. What it still hands over is not used.</summary>
    public void Stop()
    {
        _loading?.Cancel();
        _loading = null;
    }

    /// <summary>Reads the catalogue again when the newest one is not read, reads the files again after a day, and tries the failed files again.</summary>
    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        if (_files == null) {
            return;
        }

        var isCatalogueDue = false;

        try {
            See(await catalog.RevisionAsync());
            isCatalogueDue = !_loaded.IsCatalogueRead && _revision != _tooLarge;
        }
        catch (Exception) {
            Miss();
        }

        if (IsLoading) {
            return;
        }

        var files = clock.GetElapsedTime(_filesReadAt) >= FileLife ? ReadableFiles
            : clock.GetElapsedTime(_filesTriedAt) >= FileRetry ? _loaded.Failed.Select(failed => failed.File).ToList()
            : [];

        if (isCatalogueDue || files.Count > 0) {
            Load(files);
        }
    }

    private void Load(IReadOnlyList<TextFile> files)
    {
        var (loaded, loading) = (_loaded, new CancellationTokenSource());
        _loading = loading;
        _loads.Run(async () =>
        {
            try {
                await ReadAllAsync(loading, loaded, files);
            }
            catch (Exception) when (loading.IsCancellationRequested) {
            }
        });
    }

    private async Task ReadAllAsync(CancellationTokenSource loading, Loaded loaded, IReadOnlyList<TextFile> files)
    {
        try {
            // The queue takes over each file at once, so that the memory never has the old and the new texts of all files together.
            foreach (var file in files) {
                loaded = await ReadAsync(loaded, file, loading.Token);
                await OnQueueAsync(loading, () =>
                {
                    WarnOf(loaded);
                    _loaded = loaded.WithCatalogueOf(_loaded);
                });
            }

            // The catalogue has only the texts that no file has, so it is read again after the files.
            await ReadCatalogueAsync(loading, loaded, files);
        }
        catch (Exception e) when (!loading.IsCancellationRequested) {
            await OnQueueAsync(loading, () => Fail(files, e.GetType().Name));
        }
    }

    /// <summary>Lets the queue run a step of the load, and waits for it. The wait ends when the load is cancelled.</summary>
    private Task OnQueueAsync(CancellationTokenSource loading, Action step)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Post(_ =>
        {
            try {
                if (loading == _loading) {
                    step();
                }

                done.SetResult();
            }
            catch (Exception e) {
                done.SetException(e);
            }

            return ValueTask.CompletedTask;
        });

        return done.Task.WaitAsync(loading.Token);
    }

    /// <summary>Reads the file again. Its earlier texts stay only when it fails.</summary>
    private static async Task<Loaded> ReadAsync(Loaded before, TextFile file, CancellationToken cancellation)
    {
        var parts = before.Texts.Parts.SkipLast(1).ToList();
        var texts = new TextCollection(parts.Where(part => part.File != file));
        var failed = before.Failed.Where(earlier => earlier.File != file).ToList();
        texts.Start(file);

        if (await file.ReadAsync(texts.Add, cancellation) is { } reason) {
            texts = new TextCollection(parts);
            failed.Add(new FailedFile(file, reason));
        }

        texts.Keep(before.Texts.Parts[^1]);

        return before with { Texts = texts, Failed = failed };
    }

    private void WarnOf(Loaded loaded)
    {
        foreach (var failed in loaded.Failed.Where(failed => _loaded.Failed.All(earlier => earlier.File != failed.File))) {
            log.Warning($"The text file {failed.File.Shown} could not be read: {failed.Reason}. The plugin tries it again about every {FileRetry.TotalMinutes} minutes.");
        }

        if (loaded.Texts.IsFull && !_isFull) {
            _isFull = true;
            log.Warning($"The hotel has more texts than the plugin can hold. The limit is {TextCollection.MostTexts} texts with {TextCollection.MostCharacters} characters. The other texts are not translated.");
        }
    }

    /// <summary>Ends a load that stopped with an unexpected error. All its files count as failed, so they are tried again.</summary>
    private void Fail(IReadOnlyList<TextFile> files, string error)
    {
        log.Warning($"Reading the hotel texts ended with an unexpected error ({error}). The plugin tries it again within about {FileRetry.TotalMinutes} minutes.");
        var failed = files.Except(_loaded.Failed.Select(earlier => earlier.File)).Select(file => new FailedFile(file, "an unexpected error"));
        _loaded = _loaded with { Failed = [.. _loaded.Failed, .. failed] };
        Miss();
        End(files);
    }

    private void End(IReadOnlyList<TextFile> files)
    {
        _loading = null;

        if (files.Count > 0) {
            _filesTriedAt = clock.GetTimestamp();
        }

        if (files.Count == ReadableFiles.Count) {
            _filesReadAt = clock.GetTimestamp();
        }
    }

    /// <returns>The number of closings after it.</returns>
    private int See(int revision)
    {
        if (revision != _revision) {
            _revision = revision;
            Close();
        }

        return _closings;
    }

    private void Close()
    {
        _closings++;
        _loaded = _loaded.WithoutCatalogue();
    }

    private void Miss()
    {
        Close();

        if (!IsCatalogueMissing) {
            log.Warning("The catalogue could not be read. Its texts are not translated until the plugin can read it.");
        }

        IsCatalogueMissing = true;
    }

    /// <summary>Reads the catalogue again and ends the load.</summary>
    /// <param name="files">The files that the load read.</param>
    private async Task ReadCatalogueAsync(CancellationTokenSource loading, Loaded before, IReadOnlyList<TextFile> files)
    {
        var (revision, closings) = ((int?)null, 0);

        try {
            revision = await catalog.RevisionAsync();
            await OnQueueAsync(loading, () => closings = See(revision.Value));
            var pages = await catalog.PagesAsync();

            // The pages can be the first to show a newer catalogue. Then they are its pages, and only the earlier texts go.
            await OnQueueAsync(loading, () => closings = closings == _closings ? See(pages.Revision) : closings);
            var texts = new TextCollection(before.Texts.Parts.SkipLast(1));
            texts.Start(null);

            foreach (var text in OpenPages(pages.Pages).SelectMany(page => page.IsSwitchedOn ? page.Texts.Prepend(page.Caption) : [page.Caption])) {
                texts.Add(text);
            }

            await OnQueueAsync(loading, () => End(before with { Texts = texts, IsCatalogueRead = true }, pages.Revision, closings, files));
        }
        catch (Exception e) when (!loading.IsCancellationRequested) {
            await OnQueueAsync(loading, () =>
            {
                _tooLarge = e is PluginCallException { Error: CallError.Invalid } ? revision : _tooLarge;
                Miss();
                End(files);
            });
        }
    }

    /// <summary>Ends a load that read the pages. They are used only when nothing closed the catalogue since the plugin asked for them.</summary>
    private void End(Loaded loaded, int revision, int closings, IReadOnlyList<TextFile> files)
    {
        End(files);

        if (closings == _closings) {
            WarnOf(loaded);
            (_loaded, IsCatalogueMissing) = (loaded, false);
        }
        else if (revision != _revision) {
            Load([]);
        }
    }

    /// <summary>
    /// The pages that need no permission and no club level. A page is open only when all pages above it are open and in the list.
    /// A page that is switched off can be one of them: players see its caption and the pages below it.
    /// </summary>
    private static List<CatalogPageInfo> OpenPages(IReadOnlyList<CatalogPageInfo> pages)
    {
        var (below, seen) = (pages.ToLookup(page => page.ParentId), new HashSet<int>());
        var open = OpenBelow(-1).ToList();

        for (var i = 0; i < open.Count; i++) {
            open.AddRange(OpenBelow(open[i].Id));
        }

        return open;

        IEnumerable<CatalogPageInfo> OpenBelow(int parent) => below[parent].Where(page => page.RequiredPermission == "" && page.RequiredClubLevel <= 0 && seen.Add(page.Id));
    }
}
