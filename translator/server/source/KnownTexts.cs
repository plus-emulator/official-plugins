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
    /// <param name="Revision">The newest load of the catalogue that the plugin knows of, or null when it must be read again.</param>
    /// <param name="IsCatalogueRead">False while that load is not read. Then the part of the catalogue is empty.</param>
    private sealed record Loaded(TextCollection Texts, int? Revision, bool IsCatalogueRead, IReadOnlyList<FailedFile> Failed)
    {
        public static readonly Loaded Nothing = new(new TextCollection([new TextIndex()]), null, false, []);

        /// <summary>The same without the texts of the catalogue, because a page that was open can be closed in a catalogue that is not read.</summary>
        public Loaded WithoutCatalogue(int? revision) =>
            this with { Texts = new TextCollection([.. Texts.Parts.SkipLast(1), new TextIndex()]), Revision = revision, IsCatalogueRead = false };

        public Loaded WithCatalogueOf(Loaded other) =>
            other with { Texts = new TextCollection([.. Texts.Parts.SkipLast(1), other.Texts.Parts[^1]]), Failed = Failed };
    }

    private readonly SideWork _loads = new();

    // Null while hotel texts are not translated.
    private IReadOnlyList<TextFile>? _files;
    private Loaded _loaded = Loaded.Nothing;
    private CancellationTokenSource? _loading;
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

        _loading?.Cancel();
        (_files, _loaded, _loading, _isFull) = (files, Loaded.Nothing, null, false);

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

    /// <summary>Reads the catalogue again when the hotel loaded a new one, reads the files again after a day, and tries the failed files again.</summary>
    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        if (_files == null) {
            return;
        }

        var revision = await RevisionAsync();
        var isNewCatalogue = revision != null && revision != _loaded.Revision;

        if (isNewCatalogue) {
            _loaded = _loaded.WithoutCatalogue(revision);
        }

        if (IsLoading) {
            return;
        }

        var files = clock.GetElapsedTime(_filesReadAt) >= FileLife ? ReadableFiles
            : clock.GetElapsedTime(_filesTriedAt) >= FileRetry ? _loaded.Failed.Select(failed => failed.File).ToList()
            : [];

        if (isNewCatalogue || files.Count > 0) {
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
                // The queue takes over each file at once, so that the memory never has the old and the new texts of all files together.
                foreach (var file in files) {
                    loaded = await ReadAsync(loaded, file, loading.Token);
                    Post(loaded, null);
                }

                // The catalogue has only the texts that no file has, so it is read again after the files.
                Post(await ReadCatalogueAsync(loaded), files);
            }
            catch (Exception e) {
                queue.Post(_ =>
                {
                    Fail(loading, files, e.GetType().Name);

                    return ValueTask.CompletedTask;
                });
            }
        });

        void Post(Loaded next, IReadOnlyList<TextFile>? done) => queue.Post(_ =>
        {
            Take(loading, next, done);

            return ValueTask.CompletedTask;
        });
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

    /// <param name="done">The files that the load read, or null when it still goes on.</param>
    private void Take(CancellationTokenSource loading, Loaded loaded, IReadOnlyList<TextFile>? done)
    {
        // The owner can change the settings while a load runs.
        if (loading != _loading) {
            return;
        }

        foreach (var failed in loaded.Failed.Where(failed => _loaded.Failed.All(earlier => earlier.File != failed.File))) {
            log.Warning($"The text file {failed.File.Shown} could not be read: {failed.Reason}. The plugin tries it again about every {FileRetry.TotalMinutes} minutes.");
        }

        if (loaded.Texts.IsFull && !_isFull) {
            _isFull = true;
            log.Warning($"The hotel has more texts than the plugin can hold. The limit is {TextCollection.MostTexts} texts with {TextCollection.MostCharacters} characters. The other texts are not translated.");
        }

        if (done == null) {
            _loaded = loaded.WithCatalogueOf(_loaded);

            return;
        }

        // Only the end of a load brings texts of the catalogue, and only when the plugin knows of no newer catalogue.
        var isOld = loaded.Revision < _loaded.Revision;
        _loaded = isOld ? loaded.WithCatalogueOf(_loaded) : loaded;
        End(done);

        if (isOld) {
            Load([]);
        }
        else {
            FollowCatalogue();
        }
    }

    /// <summary>Ends a load that stopped with an unexpected error. All its files count as failed, so they are tried again.</summary>
    private void Fail(CancellationTokenSource loading, IReadOnlyList<TextFile> files, string error)
    {
        if (loading != _loading) {
            return;
        }

        log.Warning($"Reading the hotel texts ended with an unexpected error ({error}). The plugin tries it again within about {FileRetry.TotalMinutes} minutes.");
        var failed = files.Except(_loaded.Failed.Select(earlier => earlier.File)).Select(file => new FailedFile(file, "an unexpected error"));
        _loaded = _loaded.WithoutCatalogue(null) with { Failed = [.. _loaded.Failed, .. failed] };
        End(files);
        FollowCatalogue();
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

    private void FollowCatalogue()
    {
        if (!_loaded.IsCatalogueRead && !IsCatalogueMissing) {
            log.Warning("The catalogue could not be read. Its texts are not translated until the plugin can read it.");
        }

        IsCatalogueMissing = !_loaded.IsCatalogueRead;
    }

    private async Task<int?> RevisionAsync()
    {
        try {
            return await catalog.RevisionAsync();
        }
        catch (Exception) {
            // A load that runs reads the catalogue anyway, and must not bring an older one than this.
            _loaded = _loaded.WithoutCatalogue(IsLoading ? _loaded.Revision : null);
            FollowCatalogue();

            return null;
        }
    }

    /// <summary>Reads the catalogue again. When it cannot be read, its earlier texts go too.</summary>
    private async Task<Loaded> ReadCatalogueAsync(Loaded before)
    {
        int? revision = null;

        try {
            revision = await catalog.RevisionAsync();
            var pages = await catalog.PagesAsync();
            var texts = new TextCollection(before.Texts.Parts.SkipLast(1));
            texts.Start(null);

            foreach (var text in OpenPages(pages.Pages).SelectMany(page => page.IsSwitchedOn ? page.Texts.Prepend(page.Caption) : [page.Caption])) {
                texts.Add(text);
            }

            return before with { Texts = texts, Revision = pages.Revision, IsCatalogueRead = true };
        }
        catch (Exception e) {
            // A page that is too large stays too large until the hotel loads another catalogue.
            return before.WithoutCatalogue(e is PluginCallException { Error: CallError.Invalid } ? revision : null);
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
