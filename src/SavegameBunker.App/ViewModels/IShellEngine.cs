using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.ViewModels;

/// <summary>A game whose save folder a candidate backup folder overlaps (CAT-03).</summary>
/// <param name="GameName">The display name of the game.</param>
/// <param name="Relation">Which folder holds which.</param>
internal sealed record FolderOverlap(string GameName, OverlapRelation Relation);

/// <summary>What looking at a typed or picked backup folder found.</summary>
/// <param name="Resolved">The folder as the engine expands it, or null when the text is not a folder path it can use.</param>
/// <param name="Overlap">The first overlap with a save folder, or null. Only an overlap refuses a folder; an unknown layout does not.</param>
/// <param name="UnknownVariable">The <c>%name%</c> in the text that is no known variable, when that is why there is no folder, or null.</param>
internal sealed record FolderProbe(string? Resolved, FolderOverlap? Overlap, string? UnknownVariable = null);

/// <summary>What the folder walk found at a typed or picked save folder.</summary>
internal enum SaveFolderKind
{
    /// <summary>The folder is there and can be read.</summary>
    Found,

    /// <summary>The folder does not exist.</summary>
    Missing,

    /// <summary>The folder is there and its top level cannot be listed.</summary>
    Unreadable,

    /// <summary>The path leads to a file.</summary>
    File,
}

/// <summary>What looking at a typed or picked save folder found (APP-07, G7).</summary>
/// <param name="Resolved">The folder as the engine expands it, or null when the text is not a path it can use.</param>
/// <param name="Kind">Whether the folder is there and readable.</param>
/// <param name="FileCount">How many files the walk saw.</param>
/// <param name="TotalBytes">Their size together.</param>
/// <param name="Overlap">How the folder and the backup folder overlap, or null when they do not.</param>
/// <param name="BackupFolder">The backup-side folder the overlap names, or null.</param>
/// <param name="CannotCheck">True when the overlap check could not finish; the folder is then never offered as usable.</param>
/// <param name="SharedWith">Another game of the list whose save folder is this one, lies in it or holds it, or null.</param>
/// <param name="IsWholeFolder">True when the folder is, or holds, a folder Windows gives to every program: a restore would replace it all.</param>
/// <param name="UnknownVariable">The <c>%name%</c> in the text that is no known variable, when that is why there is no folder, or null.</param>
internal sealed record SaveFolderProbe(
    string? Resolved,
    SaveFolderKind Kind,
    int FileCount,
    long TotalBytes,
    FolderOverlap? Overlap,
    string? BackupFolder,
    bool CannotCheck,
    string? SharedWith = null,
    bool IsWholeFolder = false,
    string? UnknownVariable = null);

/// <summary>Where the save folder of one game of the known-games table would be on this PC.</summary>
/// <param name="Game">The table entry.</param>
/// <param name="ResolvedPath">Its save folder as the engine expands it, or null when the template does not expand here.</param>
/// <param name="Exists">Whether that folder is there: the only meaning of "found on this PC".</param>
internal sealed record KnownGamePlace(KnownGame Game, string? ResolvedPath, bool Exists);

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

    /// <summary>Writes the marker a second copy reads to name the games list that is open (CAT-06); a failure only drops the path from that notice.</summary>
    Task RecordOpenCatalogAsync(string path, CancellationToken cancellationToken);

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

    /// <summary>
    /// Deletes one backup of <paramref name="game"/>, and only one the listing of that game holds now: the path has to equal a
    /// listed one, ignoring case. A game the catalog does not hold, or a path that is not listed, is <see cref="ErrorCode.ArchiveNotFound"/>;
    /// an archive folder that cannot be listed is <see cref="ErrorCode.ArchiveUnreadable"/>; a backup folder that cannot be worked out
    /// keeps its own error. In each of these nothing is deleted. It checks no restore journal: that is the caller's rule (D-02). Call it
    /// inside a queued operation of kind <see cref="OperationKind.Delete"/>.
    /// </summary>
    Task<Result<string>> DeleteArchiveAsync(CatalogLoad catalog, GameId game, string archivePath, CancellationToken cancellationToken);

    /// <summary>Expands the backup root of a loaded catalog next to the catalog file.</summary>
    Result<string> ResolveBackupRoot(CatalogLoad load);

    /// <summary>What the backup root is like: not chosen, there, missing on a connected drive, or on a drive that is not connected (PA-14).</summary>
    BackupRootPresence ProbeRoot(string? backupRoot);

    /// <summary>The free bytes of the volume of <paramref name="backupRoot"/> for display, or null when unknown (a share, a drive that is not there).</summary>
    long? FreeSpaceOf(string? backupRoot);

    /// <summary>Checks one game and returns its report; nothing is thrown for a file problem, a cancel throws <see cref="OperationCanceledException"/>.</summary>
    Task<StatusReport> CheckStatusAsync(CatalogLoad catalog, GameId game, CancellationToken cancellationToken);

    /// <summary>
    /// Expands the save folder of every entry of the known-games table and looks whether it is there (APP-13). It reads no
    /// registry and no installation record, and it writes nothing. The work runs on the thread pool.
    /// </summary>
    Task<IReadOnlyList<KnownGamePlace>> ProbeKnownGamesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Looks which games of the known-games table have save data on this PC and are not in <paramref name="catalog"/> yet (APP-13). It
    /// opens no save file and writes nothing. <paramref name="progress"/> is called on the walking threads and has to return at once.
    /// </summary>
    Task<ScanResult> ScanKnownGamesAsync(CatalogLoad catalog, IProgress<ScanProgress>? progress, CancellationToken cancellationToken);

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

    /// <summary>
    /// Looks at <paramref name="folderText"/> as the new save folder of <paramref name="game"/>: expands it, walks it for the count and
    /// size, and checks it against the backup folder of <paramref name="catalog"/> with the candidate in place of the game's own folder,
    /// as the writer does before it accepts the change. A <paramref name="game"/> the list does not hold is checked as one more game,
    /// which is how Add a game asks before the game exists. Reads only; call it off the UI thread.
    /// </summary>
    Task<SaveFolderProbe> ProbeSaveFolderAsync(CatalogLoad catalog, GameId game, string folderText, CancellationToken cancellationToken);

    /// <summary>
    /// Whether <paramref name="saveFolder"/> as the save folder of <paramref name="game"/> overlaps the backup folder: the comparison
    /// <see cref="ProbeSaveFolderAsync"/> makes, without the walk of the folder.
    /// </summary>
    Task<bool> OverlapsBackupFolderAsync(CatalogLoad catalog, GameId game, string saveFolder, CancellationToken cancellationToken);

    /// <summary>
    /// What the new backup folder lacks of the archives the old one holds for <paramref name="games"/>, on resolved paths, and what the old
    /// folder is like (G17). It reads and creates nothing; a failed result names why no copy may be offered. Call it inside a queued operation.
    /// </summary>
    Task<Result<RootComparison>> CompareRootsAsync(string fromRoot, string toRoot, IReadOnlyList<GameId> games, CancellationToken cancellationToken);

    /// <summary>
    /// Copies the archives of <paramref name="games"/> from <paramref name="fromRoot"/> to <paramref name="toRoot"/>. It only adds files to the
    /// new folder and never replaces one; a cancel deletes the staging file of the archive that was running. Call it inside a queued
    /// operation of kind <see cref="OperationKind.Relocation"/> and give it that operation's id.
    /// </summary>
    Task<Result<RelocationReport>> RelocateAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        CancellationToken cancellationToken);

    /// <summary>The portable form of an expanded save folder, with forward slashes and path variables where they apply.</summary>
    string ToSaveTemplate(string absolutePath);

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
