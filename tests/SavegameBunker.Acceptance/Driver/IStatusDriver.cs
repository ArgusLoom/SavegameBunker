namespace SavegameBunker.Acceptance.Driver;

/// <summary>What the status check found in the game's save folder.</summary>
public enum SaveKind
{
    Found,
    NoSaves,
    PathError,
}

/// <summary>How the saves compare with the newest backup, as the status column words it.</summary>
public enum ComparisonKind
{
    UpToDate,
    SavesChangedSinceBackup,
    NeverBackedUp,
    LastBackupPartial,
    NoSaveData,
    BackupFolderNotAvailable,

    /// <summary>
    /// Some of the save folder could not be read, so it is not known to be unchanged. v2 only: v1 compares the newest
    /// write time with the newest archive and has no such verdict, so the V1 driver never returns it.
    /// </summary>
    NotFullyChecked,
}

/// <summary>
/// The status of one game: what its save folder holds and how that compares with its backups.
/// A path error is reported as <see cref="SaveKind.PathError"/> only: the engine's free-text
/// explanation of it is wording, not part of the contract, because the kind already says what the
/// user has to fix.
/// </summary>
/// <param name="SaveKind">Whether saves were found, are absent, or the folder path is unusable.</param>
/// <param name="FileCount">How many save files were counted.</param>
/// <param name="TotalBytes">Their combined size.</param>
/// <param name="LastModified">The newest write time among the counted files, or null when none were counted.</param>
/// <param name="Oversized">True when the save set is big enough that the user is warned.</param>
/// <param name="SkippedPaths">
/// Paths that could not be read while counting, relative to the save folder (<c>"."</c> is the
/// folder itself). The same paths a backup of this folder reports, so status and backup agree about
/// completeness.
/// </param>
/// <param name="Comparison">How the saves compare with the newest backup.</param>
/// <param name="NewestTakenAt">When the newest backup was taken, if any.</param>
public sealed record StatusOutcome(
    SaveKind SaveKind,
    long FileCount,
    long TotalBytes,
    DateTime? LastModified,
    bool Oversized,
    IReadOnlyList<string> SkippedPaths,
    ComparisonKind Comparison,
    DateTime? NewestTakenAt);

/// <summary>
/// A save folder reduced to the facts the comparison reads, so the comparison can be asserted with
/// in-memory values and no filesystem.
/// </summary>
/// <param name="Kind">What the save folder holds.</param>
/// <param name="FileCount">How many files it holds.</param>
/// <param name="TotalBytes">Their combined size.</param>
/// <param name="LastModified">The newest write time among them, null when there is none.</param>
/// <param name="Oversized">Whether the save set is flagged as unusually large.</param>
public sealed record SaveSnapshot(SaveKind Kind, long FileCount, long TotalBytes, DateTime? LastModified, bool Oversized);

/// <summary>
/// The verdict of one comparison. <paramref name="NewestTakenAt"/> is set whenever a backup exists,
/// whatever the verdict: a player with an empty save folder is the one who most needs to see that an
/// older archive exists.
/// </summary>
/// <param name="Kind">The verdict.</param>
/// <param name="NewestTakenAt">When the newest archive was taken, or null when there is none or the folder is unavailable.</param>
/// <param name="Elapsed">How much play the saves hold beyond the newest archive; set only for SavesChangedSinceBackup.</param>
public sealed record ComparisonResult(ComparisonKind Kind, DateTime? NewestTakenAt, TimeSpan? Elapsed);

/// <summary>One game's row as a bulk run sees it.</summary>
/// <param name="Name">The game's display name; unique within one call, because targets are returned by name.</param>
/// <param name="Kind">The row's comparison verdict.</param>
/// <param name="IsBusy">True while the row is already on its own backup or restore.</param>
/// <param name="IsSelected">True when the user ticked the row.</param>
public sealed record BulkRow(string Name, ComparisonKind Kind, bool IsBusy = false, bool IsSelected = false);

/// <summary>The shape of the sentence that closes a bulk run.</summary>
public enum BulkOutcomeKind
{
    /// <summary>One game was handled and it worked; the sentence names it.</summary>
    SingleSucceeded,

    /// <summary>Several games were handled and all worked; the sentence counts them.</summary>
    AllSucceeded,

    /// <summary>At least one game failed; the sentence counts the successes and names the failures.</summary>
    PartialFailure,

    /// <summary>Nothing failed but some games were declined; the sentence never claims "all".</summary>
    PartialSkipped,

    /// <summary>Nothing was restored and nothing failed, so the run reads as cancelled.</summary>
    Cancelled,
}

/// <summary>
/// How a bulk run closed. The wording is not part of the contract; the shape, the success flag and
/// the numbers and names the sentence reports are.
/// </summary>
/// <param name="Kind">The shape of the closing sentence.</param>
/// <param name="Success">Whether the run reads as a success.</param>
/// <param name="Cancelled">Whether the run reads as cancelled rather than failed.</param>
/// <param name="Succeeded">How many games worked.</param>
/// <param name="Attempted">How many games the run covered.</param>
/// <param name="Names">The game named by a single success, the failed games, or the declined games; empty otherwise.</param>
public sealed record BulkOutcome(
    BulkOutcomeKind Kind,
    bool Success,
    bool Cancelled,
    int Succeeded,
    int Attempted,
    IReadOnlyList<string> Names);

/// <summary>The status behaviours of the engine as user-visible outcomes.</summary>
public interface IStatusDriver
{
    /// <summary>
    /// Computes one game's status. <paramref name="restoredArchiveTakenAt"/> is set right after a
    /// restore, when "up to date" must be judged against the archive that was just put back.
    /// </summary>
    Task<StatusOutcome> GetStatusAsync(string catalogPath, string gameId, DateTime? restoredArchiveTakenAt = null);

    /// <summary>
    /// Compares a save folder with a game's archives. A pure truth table with no filesystem: both
    /// engines must give the same verdict for the same inputs. <paramref name="archives"/> are
    /// newest first, as <see cref="IBackupDriver.ListArchivesAsync"/> returns them, and a partial
    /// archive is one whose <see cref="ArchiveInfo.NameKind"/> is <see cref="ArchiveNameKind.Partial"/>
    /// and whose file name says so.
    /// </summary>
    ComparisonResult Compare(
        SaveSnapshot save,
        bool backupRootReachable,
        IReadOnlyList<ArchiveInfo> archives,
        DateTime? restoredArchiveTakenAt = null);

    /// <summary>True when a comparison result means the user should back up now.</summary>
    bool NeedsBackup(ComparisonKind kind);

    /// <summary>True when a save set of this size is flagged as unusually large (strictly above either limit).</summary>
    bool IsOversized(long fileCount, long totalBytes);

    /// <summary>The names of the rows a "back up what changed" run covers, in input order, skipping busy rows.</summary>
    IReadOnlyList<string> BulkBackupTargets(IReadOnlyList<BulkRow> rows);

    /// <summary>The names of the ticked rows that are not busy, in input order, whatever their verdict.</summary>
    IReadOnlyList<string> BulkSelectedTargets(IReadOnlyList<BulkRow> rows);

    /// <summary>How a bulk backup of <paramref name="targets"/> closes, given the games that failed.</summary>
    BulkOutcome BulkBackupOutcome(IReadOnlyList<string> targets, IReadOnlyList<string> failed);

    /// <summary>How a bulk restore of <paramref name="targets"/> closes, given how many worked and which failed or were declined.</summary>
    BulkOutcome BulkRestoreOutcome(
        IReadOnlyList<string> targets, int restored, IReadOnlyList<string> failed, IReadOnlyList<string> declined);
}
