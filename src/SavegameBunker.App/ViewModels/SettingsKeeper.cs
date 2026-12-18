using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Settings;

#pragma warning disable CA1822 // Red stub: the members read nothing yet.
namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Holds the machine-level settings from the start to the close (APP-09): what the file said when it was read, the window, the last
/// selected game and the games list the player has open now, and the one save at close.
/// </summary>
internal sealed class SettingsKeeper
{
    /// <summary>How long the start waits for the file before it goes on with the defaults (T-07-49).</summary>
    public static readonly TimeSpan LoadBound = TimeSpan.FromMilliseconds(500);

    /// <summary>Creates a keeper over <paramref name="loaded"/>.</summary>
    public SettingsKeeper(SettingsStore store, FileLog log, SettingsLoad loaded)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(loaded);
    }

    /// <summary>True when the file exists and cannot be parsed: it is reported and never written.</summary>
    public bool Unparsable => false;

    /// <summary>The folder that holds <c>settings.json</c>.</summary>
    public string Folder => string.Empty;

    /// <summary>The window as it was left, or null when none is known.</summary>
    public WindowPlacement? Window => null;

    /// <summary>The id of the game selected when the app was last closed, or null.</summary>
    public string? LastGame => null;

    /// <summary>The games list the Settings menu offers to reopen, or null.</summary>
    public string? ReopenOffer => null;

    /// <summary>The games list that is open now, or null before the start has named it.</summary>
    public string? CurrentCatalog => null;

    /// <summary>Reads the file with a bound; the defaults when it runs out.</summary>
    public static Task<SettingsKeeper> LoadAsync(SettingsStore store, FileLog log, TimeSpan bound, TimeProvider clock, CancellationToken cancellationToken) =>
        LoadAsync(store.LoadAsync, store, log, bound, clock, cancellationToken);

    /// <summary>Reads through <paramref name="read"/> with a bound; the defaults when it runs out.</summary>
    internal static Task<SettingsKeeper> LoadAsync(
        Func<CancellationToken, Task<SettingsLoad>> read,
        SettingsStore store,
        FileLog log,
        TimeSpan bound,
        TimeProvider clock,
        CancellationToken cancellationToken) =>
        Task.FromResult(new SettingsKeeper(store, log, new SettingsLoad(SettingsData.Default, false, [])));

    /// <summary>Remembers where the window stands.</summary>
    public void NoteWindow(WindowPlacement? placement) => _ = placement;

    /// <summary>Remembers the selected game.</summary>
    public void NoteGame(string? id) => _ = id;

    /// <summary>Remembers the games list that is open now; the one before it becomes the offer.</summary>
    public void NoteCatalog(string path) => _ = path;

    /// <summary>Writes what changed; true when a write was made and succeeded.</summary>
    public Task<bool> SaveAsync(CancellationToken cancellationToken) => Task.FromResult(false);
}
