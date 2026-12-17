using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>A game whose save folder a candidate backup folder overlaps (CAT-03).</summary>
/// <param name="GameName">The display name of the game.</param>
/// <param name="Relation">Which folder holds which.</param>
internal sealed record FolderOverlap(string GameName, OverlapRelation Relation);

/// <summary>What looking at a typed or picked backup folder found.</summary>
/// <param name="Resolved">The folder as the engine expands it, or null when the text is not a folder path it can use.</param>
/// <param name="Overlap">The first overlap with a save folder, or null. Only an overlap refuses a folder; an unknown layout does not.</param>
internal sealed record FolderProbe(string? Resolved, FolderOverlap? Overlap);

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

    /// <summary>
    /// Replaces the saves of one game with an archive: the question first, then the safety copy and the swap (OD13). Every end,
    /// the cancel of a question included, comes back as a <see cref="RestoreOutcome"/>; nothing is thrown across.
    /// </summary>
    Task<RestoreOutcome> RestoreAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        Action? onSwapBegin,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken);

    /// <summary>
    /// Checks one game right after a restore, naming the archive whose content is now on disk, so the answer is "backed up" and
    /// not "changed" (D-04). <paramref name="restoredArchiveTakenAt"/> is that archive's time.
    /// </summary>
    Task<StatusReport> CheckStatusAfterRestoreAsync(CatalogLoad catalog, GameId game, DateTime restoredArchiveTakenAt, CancellationToken cancellationToken);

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

    /// <summary>What the catalog session holds now: what its last load or save produced. Throws when no catalog was opened.</summary>
    CatalogLoad CurrentCatalog { get; }

    /// <summary>
    /// Writes <paramref name="data"/> through the one catalog writer and returns what it did; a refusal is in the result, nothing is
    /// thrown for it. Call it only inside a queue operation of kind <see cref="OperationKind.CatalogWrite"/>.
    /// </summary>
    Task<CatalogSaveResult> SaveCatalogAsync(CatalogData data, CatalogEdit edit, CancellationToken cancellationToken);

    /// <summary>
    /// Expands <paramref name="folderText"/> as a backup folder of <paramref name="catalog"/> and checks it against every save folder,
    /// as the writer does before it accepts a change of the backup folder. It reads and writes nothing on disk.
    /// </summary>
    Task<FolderProbe> ProbeFolderAsync(CatalogLoad catalog, string folderText, CancellationToken cancellationToken);

    /// <summary>The folder that holds the restore journals; the notice that it cannot be listed names it.</summary>
    string JournalsFolder { get; }

    /// <summary>Lists the journals of interrupted restores (RST-07). Reads the disk: call it off the UI thread.</summary>
    Task<RecoveryScan> ScanRecoveryAsync(CancellationToken cancellationToken);

    /// <summary>Reads one journal and the folders it names and returns what is allowed (RST-08). Reports the bytes read while it proves the safety archive.</summary>
    Task<RecoveryAssessment> AssessRecoveryAsync(JournalEntry entry, IProgress<long>? bytes, CancellationToken cancellationToken);

    /// <summary>Runs the silent action of <paramref name="shown"/>, or <paramref name="choice"/> when the player made one. Only the assessment that was shown is passed.</summary>
    Task<RecoveryOutcome> ExecuteRecoveryAsync(RecoveryAssessment shown, RecoveryChoice? choice, IProgress<long>? bytes, CancellationToken cancellationToken);

    /// <summary>Finds the folders earlier restores left behind, per game (RST-10).</summary>
    Task<IReadOnlyList<GameLeftover>> FindLeftoversAsync(CatalogLoad catalog, CancellationToken cancellationToken);
}
