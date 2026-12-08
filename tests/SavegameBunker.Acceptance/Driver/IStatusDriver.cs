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
}

/// <summary>The status of one game: what its save folder holds and how that compares with its backups.</summary>
/// <param name="SaveKind">Whether saves were found, are absent, or the folder path is unusable.</param>
/// <param name="FileCount">How many save files were counted.</param>
/// <param name="TotalBytes">Their combined size.</param>
/// <param name="Oversized">True when the save set is big enough that the user is warned.</param>
/// <param name="SkippedPaths">Paths that could not be read while counting.</param>
/// <param name="Comparison">How the saves compare with the newest backup.</param>
/// <param name="NewestTakenAt">When the newest backup was taken, if any.</param>
public sealed record StatusOutcome(
    SaveKind SaveKind,
    long FileCount,
    long TotalBytes,
    bool Oversized,
    IReadOnlyList<string> SkippedPaths,
    ComparisonKind Comparison,
    DateTime? NewestTakenAt);

/// <summary>The status behaviours of the engine as user-visible outcomes.</summary>
public interface IStatusDriver
{
    /// <summary>
    /// Computes one game's status. <paramref name="restoredArchiveTakenAt"/> is set right after a
    /// restore, when "up to date" must be judged against the archive that was just put back.
    /// </summary>
    Task<StatusOutcome> GetStatusAsync(string catalogPath, string gameId, DateTime? restoredArchiveTakenAt = null);

    /// <summary>True when a comparison result means the user should back up now.</summary>
    bool NeedsBackup(ComparisonKind kind);
}
