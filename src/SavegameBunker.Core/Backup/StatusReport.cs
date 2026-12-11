namespace SavegameBunker.Core.Backup;

/// <summary>What the status check found at the save folder's path.</summary>
public enum SaveFolderState
{
    /// <summary>The folder holds at least one readable file.</summary>
    Found,

    /// <summary>The folder is missing, holds no file, or could not be listed at all.</summary>
    NoSaves,

    /// <summary>The save folder template does not expand to a usable path.</summary>
    PathError,
}

/// <summary>
/// What one metadata-only walk of a game's save folder saw, the first half of a game row (Phase 7 input).
/// </summary>
/// <param name="State">Whether saves were found.</param>
/// <param name="FileCount">How many readable files the walk counted.</param>
/// <param name="TotalBytes">Their combined length.</param>
/// <param name="LastModifiedLocal">The newest last write time of a counted file, local wall-clock, or null when none was counted.</param>
/// <param name="Oversized">True when the set is above <see cref="SaveSetLimits"/>.</param>
/// <param name="Unreadable">
/// The paths the walk could not read, so a row never looks more complete than it is; the root is
/// <c>.</c>.
/// </param>
/// <param name="Notes">What the walk left out on purpose, such as the archive's own <c>.savegamebunker</c> folder.</param>
public sealed record SaveSummary(
    SaveFolderState State,
    long FileCount,
    long TotalBytes,
    DateTime? LastModifiedLocal,
    bool Oversized,
    IReadOnlyList<UnreadablePath> Unreadable,
    IReadOnlyList<BackupNote> Notes);

/// <summary>
/// One game's status: the save summary and the single verdict that the row, the bulk "back up all changed"
/// button and the startup reminder all read, so they cannot disagree (BAK-09, BAK-10, BAK-14). This is the
/// input to Phase 7's row model; no text lives here.
/// </summary>
/// <param name="Save">What the walk saw.</param>
/// <param name="Verdict">The verdict; <see cref="BackupNeed.Of"/> turns it into "needs a backup".</param>
/// <param name="Newest">The newest archive in the listing of any kind, or null when there is none or the folder could not be read.</param>
public sealed record StatusReport(SaveSummary Save, StatusVerdict Verdict, StoredArchive? Newest);
