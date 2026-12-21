using System.IO;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Holds the machine-level settings from the start to the close (APP-09): what the file said when it was read, the window, the last
/// selected game and the games list the player has open now, and the one save at close. It reads no setting that chooses which games
/// list loads (OD2): <see cref="ReopenOffer"/> is only something the Settings menu may offer.
/// </summary>
/// <remarks>
/// A file that does not parse is never written (G11), and nothing is written when nothing this class owns changed. The log gets paths,
/// entry names and counts only, never a value of the file.
/// </remarks>
internal sealed class SettingsKeeper
{
    /// <summary>How long the start waits for the file before it goes on with the defaults (T-07-49).</summary>
    public static readonly TimeSpan LoadBound = TimeSpan.FromMilliseconds(500);

    private readonly SettingsStore _store;
    private readonly FileLog _log;
    private readonly SettingsData _loaded;
    private bool _timedOut;
    private WindowPlacement? _window;
    private string? _game;
    private string? _current;
    private string? _offer;

    /// <summary>
    /// Creates a keeper over <paramref name="loaded"/>: the level of the log becomes the level of the file, and every entry that fell
    /// back to its default is named in the log, once each.
    /// </summary>
    public SettingsKeeper(SettingsStore store, FileLog log, SettingsLoad loaded)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(loaded);
        _store = store;
        _log = log;
        _loaded = loaded.Data;
        _window = _loaded.Window;
        _game = _loaded.LastGame;
        _offer = _loaded.LastCatalog;
        Unparsable = loaded.Unparsable;
        log.Level = _loaded.LogLevel;
        foreach (string entry in loaded.InvalidEntries)
        {
            log.Write(LogLevel.Warning, $"settings entry {entry} is invalid, its default is used");
        }

        if (Unparsable)
        {
            log.Write(LogLevel.Warning, $"settings file {store.FilePath} cannot be read, defaults are used and the file is left as it is");
        }
    }

    /// <summary>True when the file exists and cannot be parsed: it is reported and never written.</summary>
    public bool Unparsable { get; }

    /// <summary>The folder that holds <c>settings.json</c>, which the report of an unreadable file opens.</summary>
    public string Folder => Path.GetDirectoryName(_store.FilePath) ?? string.Empty;

    /// <summary>The window as it was left, or null when none is known.</summary>
    public WindowPlacement? Window => _window;

    /// <summary>The id of the game selected when the app was last closed, or null.</summary>
    public string? LastGame => _game;

    /// <summary>The games list the Settings menu offers to reopen, or null. It is never loaded by itself.</summary>
    public string? ReopenOffer => _offer;

    /// <summary>The games list that is open now, or null before the start has named it.</summary>
    public string? CurrentCatalog => _current;

    /// <summary>
    /// Reads the file and goes on with the defaults when it takes longer than <paramref name="bound"/>, because the place of the window
    /// must be known before the window appears and a slow disk must not hold the start (T-07-49).
    /// </summary>
    public static Task<SettingsKeeper> LoadAsync(SettingsStore store, FileLog log, TimeSpan bound, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        return LoadAsync(store.LoadAsync, store, log, bound, clock, cancellationToken);
    }

    /// <summary>Reads through <paramref name="read"/>; a test gives it a read that never ends.</summary>
    internal static async Task<SettingsKeeper> LoadAsync(
        Func<CancellationToken, Task<SettingsLoad>> read,
        SettingsStore store,
        FileLog log,
        TimeSpan bound,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(clock);
        var reading = new CancellationTokenSource();
        Task<SettingsLoad> task = Task.Run(() => read(reading.Token), CancellationToken.None);
        _ = ReleaseAsync(task, reading);
        SettingsLoad load;
        bool timedOut = false;
        try
        {
            load = await task.WaitAsync(bound, clock, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            await reading.CancelAsync().ConfigureAwait(false);
            log.Write(LogLevel.Warning, $"settings file {store.FilePath} did not answer in {(int)bound.TotalMilliseconds} ms, defaults are used");
            load = new SettingsLoad(SettingsData.Default, false, []);
            timedOut = true;
        }

        return new SettingsKeeper(store, log, load) { _timedOut = timedOut };
    }

    /// <summary>Remembers where the window stands.</summary>
    public void NoteWindow(WindowPlacement? placement) => _window = placement;

    /// <summary>Remembers the selected game.</summary>
    public void NoteGame(string? id) => _game = id;

    /// <summary>
    /// Remembers the games list that is open now. When another list was open before, that one becomes the offer, so after Reopen the
    /// list the player came from is one click away.
    /// </summary>
    public void NoteCatalog(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (_current is not null && !SamePath(_current, path))
        {
            _offer = _current;
        }

        _current = path;
    }

    /// <summary>True when two paths name the same file as far as their text tells; no disk is read.</summary>
    internal static bool SamePath(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Writes what changed. False when nothing was written: nothing changed, the file does not parse, or the disk refused; the last two
    /// are named in the log. It never throws, so a settings file that cannot be written never keeps the window open.
    /// </summary>
    public async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        if (Unparsable)
        {
            _log.Write(LogLevel.Info, $"settings not saved, the file {_store.FilePath} cannot be read and was left as it is");
            return false;
        }

        try
        {
            SettingsData loaded = _loaded;
            WindowPlacement? window = _window;
            string? game = _game;
            if (_timedOut)
            {
                // The run went on with defaults the file never held, so the file is read now and only what the run noted replaces its entries.
                SettingsLoad late = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
                loaded = late.Data;
                window ??= loaded.Window;
                game ??= loaded.LastGame;
            }

            SettingsData wanted = loaded with { Window = window, LastGame = game, LastCatalog = _current ?? loaded.LastCatalog };
            if (wanted == loaded)
            {
                return false;
            }

            if (await _store.SaveAsync(wanted, cancellationToken).ConfigureAwait(false))
            {
                _log.Write(LogLevel.Info, $"settings saved to {_store.FilePath}");
                return true;
            }
        }
#pragma warning disable CA1031 // A save that fails for any reason is a log line, never a reason to keep the window open.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            _log.Write(LogLevel.Warning, $"settings not saved, {exception.GetType().Name} at {_store.FilePath}");
            return false;
        }

        _log.Write(LogLevel.Warning, $"settings not saved, the file {_store.FilePath} could not be written");
        return false;
    }

    // The read goes on after its time ran out; its token is released when it ends, and its failure belongs to nobody.
    private static async Task ReleaseAsync(Task task, CancellationTokenSource source)
    {
        try
        {
            await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
        finally
        {
            source.Dispose();
        }
    }

    private static string Normalize(string path) => path.Replace('/', '\\').TrimEnd('\\');
}
