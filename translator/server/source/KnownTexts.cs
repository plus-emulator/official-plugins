using Plus.Plugin;

namespace Translator;

/// <summary>
/// The texts of the hotel that can be translated: those of the files in the setting text_files and those of the catalogue.
/// Reading and sorting them runs beside the plugin's queue. The number of closings and the last revision change on any thread, under a lock.
/// Every other field changes only on the queue.
/// </summary>
[Schedule("00:01:00")]
public sealed class KnownTexts(CurrentConfig config, ICatalog catalog, KeptAsks kept, IPluginQueue queue, TimeProvider clock, IPluginLog log) : IScheduledJob
{
    private const int MostFiles = 20;
    private static readonly TimeSpan FileLife = TimeSpan.FromDays(1);
    private static readonly TimeSpan FileRetry = TimeSpan.FromMinutes(10);

    private sealed record FailedFile(TextFile File, string Reason);

    /// <summary>What one load found. It never changes, so the queue can use it while the next load runs.</summary>
    /// <param name="Files">A part for each file.</param>
    /// <param name="Closings">The number of closings when the catalogue was read. Its texts are in use only while that is still the number.</param>
    private sealed record Loaded(TextCollection Files, TextIndex Catalogue, int? Closings, IReadOnlyList<FailedFile> Failed)
    {
        public static readonly Loaded Nothing = new(new TextCollection([]), new TextIndex(), null, []);
    }

    private readonly SideWork _loads = new();

    // Null while hotel texts are not translated.
    private IReadOnlyList<TextFile>? _files;
    private volatile Loaded _loaded = Loaded.Nothing;
    private CancellationTokenSource? _loading;

    private readonly Lock _closing = new();

    /// <summary>
    /// Goes up when the plugin sees another revision of the catalogue, and when a call for the catalogue fails. A page can be closed from then
    /// on, so the texts of the catalogue are not used any more, and neither are pages that were asked for earlier.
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

    /// <summary>True while a load runs, and while the catalogue is closed until the next one. False when the catalogue could not be read.</summary>
    public bool IsReading => _files != null && (IsLoading || !IsCatalogueInUse && !IsCatalogueMissing);

    /// <summary>False while a text that is not found can still come, because something is not read.</summary>
    public bool IsComplete => !IsLoading && IsCatalogueInUse && _loaded.Failed.Count == 0;

    /// <summary>True from the time that the catalogue could not be read until the plugin has read it again.</summary>
    public bool IsCatalogueMissing { get; private set; }

    public bool IsCatalogueInUse => IsInUse(_loaded);

    /// <summary>Goes up when texts of the catalogue may not be used any more. What was found before that can be wrong then. Any thread may ask.</summary>
    public int Closings
    {
        get
        {
            lock (_closing) {
                return _closings;
            }
        }
    }

    /// <summary>Goes up when other texts are in use. A text that was not found stays unknown as long as this is the same.</summary>
    public int Loads { get; private set; }

    public int Count => TextsInUse.Count;

    /// <summary>The number of files whose texts are known.</summary>
    public int FileCount => _loaded.Files.Parts.Count;

    /// <summary>The files that are refused or that failed, as <see cref="TextFile.Shown"/>.</summary>
    public IEnumerable<string> UnreadFiles => (_files ?? []).Where(file => file.Address == null || _loaded.Failed.Any(failed => failed.File == file)).Select(file => file.Shown);

    private TextCollection TextsInUse
    {
        get
        {
            var loaded = _loaded;

            return IsInUse(loaded) ? new TextCollection([.. loaded.Files.Parts, loaded.Catalogue]) : loaded.Files;
        }
    }

    private List<TextFile> ReadableFiles => (_files ?? []).Where(file => file.Address != null).ToList();

    /// <summary>Ends when the load that runs beside the plugin's queue is done and has handed its result to it.</summary>
    public Task IdleAsync() => _loads.IdleAsync();

    /// <summary>The text that has this hash and may be used now. Any thread may ask.</summary>
    public string? Find(string hash) => TextsInUse.Find(hash);

    /// <summary>Follows the settings: at the start and after a change of the owner.</summary>
    public void Refresh()
    {
        var now = config.Value;
        var files = now.TextConnection == null ? null : now.TextFiles.Take(MostFiles).ToList();

        if (files == null ? _files == null : _files != null && _files.SequenceEqual(files)) {
            return;
        }

        Stop();
        (_files, _isFull) = (files, false);
        Use(Loaded.Nothing);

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

    private void Use(Loaded loaded)
    {
        _loaded = loaded;
        Loads++;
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
            var revision = await catalog.RevisionAsync();
            See(revision);
            isCatalogueDue = !IsCatalogueInUse && revision != _tooLarge;
        }
        catch (Exception) {
            Close();
            Miss();
            DropUnwanted();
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
                    WarnOfFailed(loaded.Failed);
                    WarnWhenFull(loaded.Files);
                    Use(loaded);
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
                    DropUnwanted();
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

    /// <summary>A kept ask needs the language of its player at the end of the reading, also when it is handled later.</summary>
    private void DropUnwanted()
    {
        if (!IsReading) {
            kept.Drop(ask => !ask.IsWanted(config.Value));
        }
    }

    /// <summary>Reads the file again. Its earlier texts stay only when it fails.</summary>
    private static async Task<Loaded> ReadAsync(Loaded before, TextFile file, CancellationToken cancellation)
    {
        var texts = new TextCollection(before.Files.Parts.Where(part => part.File != file));
        var failed = before.Failed.Where(earlier => earlier.File != file).ToList();
        texts.Start(file);

        if (await file.ReadAsync(texts.Add, cancellation) is { } reason) {
            texts = before.Files;
            failed.Add(new FailedFile(file, reason));
        }

        return before with { Files = texts, Failed = failed };
    }

    private void WarnOfFailed(IReadOnlyList<FailedFile> files)
    {
        foreach (var failed in files.Where(failed => _loaded.Failed.All(earlier => earlier.File != failed.File))) {
            log.Warning($"The text file {failed.File.Shown} could not be read: {failed.Reason}. The plugin tries it again about every {FileRetry.TotalMinutes} minutes.");
        }
    }

    private void WarnWhenFull(TextCollection texts)
    {
        if (texts.IsFull && !_isFull) {
            _isFull = true;
            log.Warning($"The hotel has more texts than the plugin can hold. The limit is {TextCollection.MostTexts} texts with {TextCollection.MostCharacters} characters. The other texts are not translated.");
        }
    }

    /// <summary>Ends a load that stopped with an unexpected error. All its files count as failed, so they are tried again.</summary>
    private void Fail(IReadOnlyList<TextFile> files, string error)
    {
        log.Warning($"Reading the hotel texts ended with an unexpected error ({error}). The plugin tries it again within about {FileRetry.TotalMinutes} minutes.");
        var failed = files.Except(_loaded.Failed.Select(earlier => earlier.File)).Select(file => new FailedFile(file, "an unexpected error"));
        Use(_loaded with { Failed = [.. _loaded.Failed, .. failed] });
        Close();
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

    private bool IsInUse(Loaded loaded)
    {
        lock (_closing) {
            return loaded.Closings == _closings;
        }
    }

    /// <summary>Takes note of a revision at once, on the thread that got it.</summary>
    /// <returns>The number of closings after it.</returns>
    private int See(int revision)
    {
        lock (_closing) {
            if (revision != _revision) {
                _revision = revision;
                _closings++;
            }

            return _closings;
        }
    }

    /// <summary>The same for the revision of pages. They can be the first to show a newer catalogue, and then only the earlier texts go.</summary>
    /// <param name="closings">The number of closings when the plugin asked for the pages.</param>
    /// <returns>The number of closings that the pages belong to. It is an old one when something closed the catalogue after the ask.</returns>
    private int SeePages(int revision, int closings)
    {
        lock (_closing) {
            return closings == _closings ? See(revision) : closings;
        }
    }

    private void Close()
    {
        lock (_closing) {
            _closings++;
        }
    }

    private void Miss()
    {
        if (!IsCatalogueMissing) {
            log.Warning("The catalogue could not be read. Its texts are not translated until the plugin can read it.");
        }

        IsCatalogueMissing = true;
    }

    /// <summary>Reads the catalogue again and ends the load.</summary>
    /// <param name="files">The files that the load read.</param>
    private async Task ReadCatalogueAsync(CancellationTokenSource loading, Loaded before, IReadOnlyList<TextFile> files)
    {
        int? revision = null;

        try {
            revision = await catalog.RevisionAsync();
            loading.Token.ThrowIfCancellationRequested();
            var closings = See(revision.Value);

            if (revision == _tooLarge) {
                await OnQueueAsync(loading, () => End(files));

                return;
            }

            var pages = await catalog.PagesAsync();
            loading.Token.ThrowIfCancellationRequested();
            closings = SeePages(pages.Revision, closings);
            var texts = new TextCollection(before.Files.Parts);
            texts.Start(null);

            foreach (var text in OpenPages(pages.Pages).SelectMany(page => page.IsSwitchedOn ? page.Texts.Prepend(page.Caption) : [page.Caption])) {
                texts.Add(text);
            }

            await OnQueueAsync(loading, () =>
            {
                Use(before with { Catalogue = texts.Parts[^1], Closings = closings });
                End(files);

                if (IsCatalogueInUse) {
                    WarnWhenFull(texts);
                    IsCatalogueMissing = false;
                }
                else if (pages.Revision != _revision) {
                    Load([]);
                }
            });
        }
        catch (Exception e) when (!loading.IsCancellationRequested) {
            Close();
            await OnQueueAsync(loading, () =>
            {
                _tooLarge = e is PluginCallException { Error: CallError.Invalid } ? revision : _tooLarge;
                Miss();
                End(files);
            });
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
