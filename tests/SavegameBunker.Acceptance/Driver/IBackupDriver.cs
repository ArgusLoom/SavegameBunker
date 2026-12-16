namespace SavegameBunker.Acceptance.Driver;

/// <summary>
/// Options of one backup request. <see cref="AllowReuse"/> false is "Back up anyway" (OD8): the
/// caller wants a new archive even when the saves are unchanged since the last one.
/// </summary>
public sealed record BackupRequest(bool AllowReuse = true);

/// <summary>Why a backup produced no archive.</summary>
public enum BackupFailureCode
{
    SaveFolderMissing,
    SaveFolderEmpty,
    SaveFolderUnreadable,
    AllFilesUnreadable,
    PathUnresolvable,
    BackupRootUnavailable,
    LayoutOverlap,
    RenameLimitReached,
    VerificationFailed,
    WriteFailed,

    /// <summary>
    /// The catalog itself could not be loaded, so no game could be looked up. v2 only: in v1 a catalog that does not
    /// load is a fixture error of the test, so the V1 driver never returns it.
    /// </summary>
    CatalogUnavailable,
}

/// <summary>What a backup warns about even though it produced an archive.</summary>
public enum BackupWarningKind
{
    /// <summary>A file or folder could not be read and is not in the archive.</summary>
    SkippedPath,

    /// <summary>A folder was left out on purpose, such as the backup folder inside the saves.</summary>
    LeftOutFolder,
}

/// <summary>One warning attached to a backup, with the path it concerns.</summary>
public sealed record BackupWarning(BackupWarningKind Kind, string? Path);

/// <summary>
/// The result of a backup. Warnings are a list so a clean backup and a backup with skipped files
/// never look alike (KNOW-03); <paramref name="Failure"/> is set only when the kind is Failed.
/// </summary>
/// <param name="Subject">
/// What a failure tells the user it is about, so a contract can hold "the message names the folder"
/// without reading prose: the save folder for a missing, empty or unreadable one, the backup folder
/// for an unavailable one, the game's display name for an unresolvable template. Null on success and
/// when a failure names nothing.
/// </param>
public sealed record BackupOutcome(
    OutcomeKind Kind,
    string? ArchivePath,
    ArchiveNameKind? NameKind,
    IReadOnlyList<string> SkippedPaths,
    IReadOnlyList<BackupWarning> Warnings,
    BackupFailureCode? Failure,
    string? Subject = null);

/// <summary>One archive found in a game's backup folder.</summary>
/// <param name="FilePath">The archive file.</param>
/// <param name="TakenAt">When the backup was taken, as the user sees it in the list.</param>
/// <param name="SizeBytes">The archive's size on disk.</param>
/// <param name="NameKind">Whether it is a plain, partial or safety archive.</param>
public sealed record ArchiveInfo(string FilePath, DateTime TakenAt, long SizeBytes, ArchiveNameKind NameKind);

/// <summary>The archives of one game, newest first, because the restore list shows the latest on top.</summary>
/// <param name="Readable">False when the backup folder could not be listed, so "none yet" and "cannot look" differ.</param>
/// <param name="Archives">The archives, newest first.</param>
public sealed record ArchiveListing(bool Readable, IReadOnlyList<ArchiveInfo> Archives);

/// <summary>The result of deleting an archive.</summary>
public sealed record DeleteOutcome(OutcomeKind Kind);

/// <summary>
/// The backup behaviours of the engine as user-visible outcomes. A game is addressed by catalog
/// path plus game id so fixtures stay on disk and V2 can read the same files.
/// </summary>
public interface IBackupDriver
{
    /// <summary>Backs up one game's saves into the catalog's backup folder.</summary>
    Task<BackupOutcome> BackupAsync(
        string catalogPath,
        string gameId,
        BackupRequest request,
        IProgress<long>? progress = null,
        CancellationToken ct = default);

    /// <summary>Lists a game's archives, newest first.</summary>
    Task<ArchiveListing> ListArchivesAsync(string catalogPath, string gameId);

    /// <summary>Deletes one archive file.</summary>
    Task<DeleteOutcome> DeleteArchiveAsync(string archivePath);

    /// <summary>True when the catalog's backup folder is currently reachable.</summary>
    bool IsBackupRootReachable(string catalogPath);

    /// <summary>
    /// The size in bytes of what a backup of the game would archive: the denominator of the progress
    /// bar and the figure the free-space advisory compares against. Zero, never a failure, when the
    /// save folder cannot be resolved or does not exist, because both consumers only display it.
    /// </summary>
    Task<long> ComputeSaveDataSizeAsync(string catalogPath, string gameId);

    /// <summary>
    /// The free space of the volume <paramref name="path"/> lies on, or null when it cannot be known
    /// (an unmounted drive, a UNC path, an empty string, a path with no drive). It only reads: it
    /// never creates the folder it is asked about and never throws.
    /// </summary>
    long? TryGetAvailableFreeSpace(string path);
}
