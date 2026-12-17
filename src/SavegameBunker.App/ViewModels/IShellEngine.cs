using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The one seam between the view models and Core. A view model depends on this interface and never on
/// <c>EngineServices</c>, so the tests drive the same view models over a fake engine that has a real
/// <see cref="OperationQueue"/> and gates it holds open, and over the real engine through its adapter.
/// </summary>
/// <remarks>Members are added when a view model first calls them, not before.</remarks>
internal interface IShellEngine
{
    /// <summary>The single-slot queue; its state is the UI state (E1) and the bridge observes it.</summary>
    OperationQueue Queue { get; }

    /// <summary>Opens the catalog at <paramref name="path"/> and returns what the load produced; never throws for a file problem.</summary>
    Task<CatalogLoad> LoadCatalogAsync(string path, CancellationToken cancellationToken);

    /// <summary>Runs <c>EnsureBackup</c> for one game; the result carries every failure, nothing is thrown across.</summary>
    Task<EnsureBackupResult> BackUpAsync(EnsureBackupRequest request, IProgress<OperationProgress>? progress, CancellationToken cancellationToken);

    /// <summary>Lists a game's archives under <paramref name="backupRoot"/>, newest first.</summary>
    ArchiveListing ListArchives(string? backupRoot, GameId game);

    /// <summary>Expands the backup root of a loaded catalog next to the catalog file.</summary>
    Result<string> ResolveBackupRoot(CatalogLoad load);

    /// <summary>What the backup root is like: not chosen, there, missing on a connected drive, or on a drive that is not connected (PA-14).</summary>
    BackupRootPresence ProbeRoot(string? backupRoot);

    /// <summary>The free bytes of the volume of <paramref name="backupRoot"/> for display, or null when unknown (a share, a drive that is not there).</summary>
    long? FreeSpaceOf(string? backupRoot);

    /// <summary>Checks one game and returns its report; nothing is thrown for a file problem, a cancel throws <see cref="OperationCanceledException"/>.</summary>
    Task<StatusReport> CheckStatusAsync(CatalogLoad catalog, GameId game, CancellationToken cancellationToken);

    /// <summary>Expands a save folder template as the engine does, or null when it does not expand on this PC.</summary>
    string? ResolveSaveFolder(string template);
}
