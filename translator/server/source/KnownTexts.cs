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
    private static readonly TimeSpan FileRetry = TimeSpan.FromMinutes(10);

    private sealed record FailedFile(TextFile File, string Reason);

    /// <summary>What one load found. It never changes, so the queue can use it while the next load runs.</summary>
    /// <param name="Texts">A part for each file, and then the part of the catalogue.</param>
    /// <param name="Revision">The load of the catalogue that was read, or null when it must be read again.</param>
    private sealed record Loaded(TextCollection Texts, int? Revision, IReadOnlyList<FailedFile> Failed)
    {
        public static readonly Loaded Nothing = new(new TextCollection([new TextIndex()]), null, []);
    }

    private readonly SideWork _loads = new();

    // Null while hotel texts are not translated.
    private IReadOnlyList<TextFile>? _files;
    private Loaded _loaded = Loaded.Nothing;
    private CancellationTokenSource? _loading;
    private long _filesTriedAt;
    private bool _isCatalogueMissing;

    /// <summary>A text that is not found now can still come.</summary>
    public bool IsLoading => _loading != null;

    public int Count => _loaded.Texts.Count;

    /// <summary>The number of files whose texts are known, when no load runs.</summary>
    public int FileCount => (_files ?? []).Count(file => file.Address != null) - _loaded.Failed.Count;

    /// <summary>The files that are refused or that failed, as <see cref="TextFile.Shown"/>.</summary>
    public IEnumerable<string> UnreadFiles => (_files ?? []).Where(file => file.Address == null || _loaded.Failed.Any(failed => failed.File == file)).Select(file => file.Shown);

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
        (_files, _loaded, _loading) = (files, Loaded.Nothing, null);

        if (files == null) {
            return;
        }

        if (now.TextFiles.Count > MostFiles) {
            log.Warning($"The setting text_files has {now.TextFiles.Count} addresses. Only the first {MostFiles} are read.");
        }

        foreach (var file in files.Where(file => file.Address == null)) {
            log.Warning($"The setting text_files has an address that is not read: {file.Shown}. It must start with https://, or with http:// for this server itself, and have no user or password.");
        }

        Load(files.Where(file => file.Address != null).ToList());
    }

    /// <summary>Reads the catalogue again when the hotel loaded a new one, and tries the failed files again.</summary>
    public async ValueTask RunAsync(CancellationToken cancellation)
    {
        if (_files == null || IsLoading) {
            return;
        }

        var isNewCatalogue = await RevisionAsync() is { } revision && revision != _loaded.Revision;
        var failed = clock.GetElapsedTime(_filesTriedAt) >= FileRetry ? _loaded.Failed.Select(failed => failed.File).ToList() : [];

        if (isNewCatalogue || failed.Count > 0) {
            Load(failed);
        }
    }

    private void Load(IReadOnlyList<TextFile> files)
    {
        var (before, loading) = (_loaded, new CancellationTokenSource());
        _loading = loading;
        _loads.Run(async () =>
        {
            var loaded = await LoadAsync(before, files, loading.Token);
            queue.Post(_ =>
            {
                Finish(loading, loaded, files.Count > 0);

                return ValueTask.CompletedTask;
            });
        });
    }

    /// <summary>Reads these files and the catalogue. The catalogue has only the texts that no file has, so it is read again after each new file.</summary>
    private async Task<Loaded> LoadAsync(Loaded before, IReadOnlyList<TextFile> files, CancellationToken cancellation)
    {
        var texts = new TextCollection(before.Texts.Parts.SkipLast(1));
        var failed = before.Failed.Where(earlier => !files.Contains(earlier.File)).ToList();

        foreach (var file in files) {
            texts.Start();

            if (await file.ReadAsync(texts.Add, cancellation) is { } reason) {
                texts.Drop();
                failed.Add(new FailedFile(file, reason));
            }
        }

        return new Loaded(texts, await AddCatalogueAsync(texts, before.Texts.Parts[^1]), failed);
    }

    private void Finish(CancellationTokenSource loading, Loaded loaded, bool triedFiles)
    {
        // The owner can change the settings while a load runs.
        if (loading != _loading) {
            return;
        }

        foreach (var failed in loaded.Failed.Where(failed => _loaded.Failed.All(earlier => earlier.File != failed.File))) {
            log.Warning($"The text file {failed.File.Shown} could not be read: {failed.Reason}. The plugin tries it again about every {FileRetry.TotalMinutes} minutes.");
        }

        if (loaded.Texts.IsFull && !_loaded.Texts.IsFull) {
            log.Warning($"The hotel has more texts than the plugin can hold. The limit is {TextCollection.MostTexts} texts with {TextCollection.MostCharacters} characters. The other texts are not translated.");
        }

        if (triedFiles) {
            _filesTriedAt = clock.GetTimestamp();
        }

        (_loaded, _loading) = (loaded, null);
    }

    private async Task<int?> RevisionAsync()
    {
        try {
            var revision = await catalog.RevisionAsync();
            _isCatalogueMissing = false;

            return revision;
        }
        catch (PluginCallException) {
            if (!_isCatalogueMissing) {
                _isCatalogueMissing = true;
                log.Warning("The catalogue could not be read. Its texts are not translated until it can.");
            }

            return null;
        }
    }

    /// <summary>Adds the part of the catalogue and returns its revision, or null when it must be read again.</summary>
    /// <param name="before">The part that stays when the catalogue cannot be read.</param>
    private async Task<int?> AddCatalogueAsync(TextCollection texts, TextIndex before)
    {
        int? revision = null;

        try {
            revision = await catalog.RevisionAsync();
            var pages = await catalog.PagesAsync();
            texts.Start();

            foreach (var text in pages.Pages.SelectMany(page => page.Texts.Prepend(page.Caption))) {
                texts.Add(text);
            }

            return pages.Revision;
        }
        catch (Exception e) {
            texts.Keep(before);

            // A page that is too large stays too large until the hotel loads another catalogue.
            return e is PluginCallException { Error: CallError.Invalid } ? revision : null;
        }
    }
}
