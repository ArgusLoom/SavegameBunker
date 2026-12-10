using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Models;
using SavegameBunker.Services;

namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// Adapts the v1 engine to the neutral driver interfaces. This is the only place v1 knowledge
/// is encoded; contracts never see a v1 type. Each slice lives in its own partial file so the
/// plans that port a slice never edit the same file.
/// </summary>
public sealed partial class V1Driver : IEngineDriver
{
    // One of each, the way the app holds them: restore reuses the backup service for its safety backup.
    private readonly BackupService _backup;
    private readonly RestoreService _restore;

    public V1Driver()
    {
        _backup = new BackupService();
        _restore = new RestoreService(_backup);
    }

    public DriverKind Kind => DriverKind.V1;

    /// <summary>
    /// The machine's real folder values: v1 has no folder seam, so it reads these same sources
    /// (Documents and Saved Games are the two that OneDrive or the user may have relocated).
    /// </summary>
    public KnownFolderValues Folders { get; } = new(
        Documents: NullIfEmpty(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
        SavedGames: KnownFolders.SavedGames,
        AppData: Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        LocalAppData: Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        UserProfile: Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <summary>
    /// Waits until the wall clock has passed the next whole second. v1 names archives to the
    /// second and has no clock seam, so two backups need distinct seconds; this is the only place
    /// a delay is allowed.
    /// </summary>
    public async Task NextBackupMomentAsync()
    {
        var now = DateTime.Now;
        var next = new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), now.Kind).AddSeconds(1);
        while (DateTime.Now < next)
        {
            await Task.Delay(1);
        }
    }

    /// <summary>
    /// Loads the catalog and finds one game in it, the way every v1 operation starts. A missing
    /// game is a fixture error in the test, never an outcome, so it throws.
    /// </summary>
    internal static async Task<V1GameContext> LoadGameAsync(string catalogPath, string gameId)
    {
        var load = await GameCatalog.LoadAsync(catalogPath);
        var game = load.Catalog.Games.FirstOrDefault(g => g.Id == gameId)
            ?? throw new InvalidOperationException($"The catalog '{catalogPath}' has no game with id '{gameId}'.");

        string? backupRoot = null;
        string? backupRootError = null;
        if (GameCatalog.TryResolveBackupRoot(load, out var root, out var error))
        {
            backupRoot = root;
        }
        else
        {
            // Fail closed for every slice that goes through here (backup, listing, size, status, restore):
            // an unusable backup folder must carry one of v1's known path errors, or the driver would be
            // collapsing text it has never seen into "unavailable". Throws UnmappedV1MessageException otherwise.
            _ = V1MessageMap.Map(PathRules, error);
            backupRootError = error;
        }

        return new V1GameContext(game, backupRoot, backupRootError, load);
    }

    private static string? NullIfEmpty(string value) => value.Length > 0 ? value : null;
}

/// <summary>A v1 game with its backup folder resolved, as every slice needs them together.</summary>
/// <param name="Game">The catalog entry.</param>
/// <param name="BackupRoot">The resolved backup folder, or null when it could not be resolved.</param>
/// <param name="BackupRootError">Why it could not be resolved, in v1's own words, or null.</param>
/// <param name="Load">The catalog load the game came from.</param>
internal sealed record V1GameContext(Game Game, string? BackupRoot, string? BackupRootError, CatalogLoad Load);
