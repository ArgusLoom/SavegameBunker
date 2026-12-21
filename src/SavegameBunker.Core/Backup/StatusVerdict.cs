namespace SavegameBunker.Core.Backup;

/// <summary>
/// The kinds of status verdict a game row can show. The first six mirror v1's comparison kinds; the
/// seventh, <see cref="NotFullyChecked"/>, is new in v2.
/// </summary>
public enum StatusVerdictKind
{
    /// <summary>A complete archive is at or after the newest save write, or the manifest matches the saves.</summary>
    UpToDate,

    /// <summary>The saves hold changes the newest archive does not.</summary>
    Changed,

    /// <summary>Some save paths could not be read, so "up to date" cannot be claimed (BAK-09).</summary>
    NotFullyChecked,

    /// <summary>Only a partial archive is at or after the newest save write; it is missing files.</summary>
    LastBackupPartial,

    /// <summary>The game has saves but no archive.</summary>
    NeverBackedUp,

    /// <summary>The save folder holds nothing to back up, or its path is unusable.</summary>
    NoSaveData,

    /// <summary>The backup folder cannot be reached, so no comparison can be made.</summary>
    BackupFolderNotAvailable,
}

/// <summary>
/// One game's status verdict. Text for it comes from the App's resources, never from Core.
/// </summary>
/// <remarks>
/// <see cref="StatusVerdictKind.NotFullyChecked"/> has no v1 equivalent (BAK-09: unreadable paths show
/// "not fully checked"), so only the Diff-based status can produce it.
/// </remarks>
/// <param name="Kind">The verdict.</param>
/// <param name="NewestTakenAt">When the newest archive was taken, set whenever one is known.</param>
/// <param name="Elapsed">How much play the saves hold beyond the newest archive; set only for <see cref="StatusVerdictKind.Changed"/>.</param>
/// <param name="MatchedArchive">
/// Set only when the saves equal a complete archive other than the baseline, which is what a restore of an older
/// archive leaves behind (D-04). The verdict is then <see cref="StatusVerdictKind.UpToDate"/> and a view can name the
/// archive; <see cref="NewestTakenAt"/> still names the newest one, so the backup-needed rule is unchanged.
/// </param>
/// <param name="SkippedCount">
/// Set only for <see cref="StatusVerdictKind.LastBackupPartial"/> when the newest archive is a v2 archive whose manifest
/// could be read: how many paths that backup missed (G16). A v1 partial archive has no manifest and so no number, and
/// neither has one whose manifest could not be read; a view then words the verdict without a count.
/// </param>
public sealed record StatusVerdict(
    StatusVerdictKind Kind,
    DateTime? NewestTakenAt,
    TimeSpan? Elapsed,
    StoredArchive? MatchedArchive = null,
    int? SkippedCount = null);
