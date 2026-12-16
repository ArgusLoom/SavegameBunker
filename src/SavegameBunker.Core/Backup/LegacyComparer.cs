namespace SavegameBunker.Core.Backup;

/// <summary>What the legacy comparison reads of a save folder.</summary>
/// <param name="HasSaves">True when save files were found.</param>
/// <param name="LastModified">The newest write time among them, local wall-clock, or null when none was counted.</param>
public sealed record LegacySave(bool HasSaves, DateTime? LastModified);

/// <summary>What the legacy comparison reads of one archive.</summary>
/// <param name="TakenAt">When the archive was taken, local wall-clock, as its file name says.</param>
/// <param name="IsPartial">True when the archive is a <c>-partial</c> one and misses files.</param>
public sealed record LegacyArchive(DateTime TakenAt, bool IsPartial);

/// <summary>
/// v1's mtime verdict as a pure function (BAK-09, legacy baseline): a v1 archive carries no manifest,
/// so its status can only be judged by comparing the newest save write time with the archive's file name
/// time. Both are local wall-clock values, as in v1; see docs/wiki/concepts/wall-clock-comparison.md.
/// </summary>
/// <remarks>
/// There is no tolerance: an archive taken at exactly the save's write time is up to date, and one tick
/// earlier is not (BHV-STATUS-006). The "checking" state of v1 belongs to the UI and is not ported.
/// </remarks>
public static class LegacyComparer
{
    /// <summary>
    /// Compares <paramref name="save"/> with the newest of <paramref name="archives"/>, with v1's
    /// precedence: unreachable root, no saves, no archives, restored-archive hint, newest complete archive,
    /// newest archive of any kind, otherwise changed.
    /// </summary>
    /// <param name="save">The save folder as the scan read it.</param>
    /// <param name="backupRootReachable">False when the backup folder cannot be listed; nothing can be judged then.</param>
    /// <param name="archives">The archives newest first; position 0 is read and the list is never re-sorted.</param>
    /// <param name="restoredArchiveTakenAt">Set right after a restore, naming the archive whose content is now on disk.</param>
    public static StatusVerdict Compare(
        LegacySave save,
        bool backupRootReachable,
        IReadOnlyList<LegacyArchive> archives,
        DateTime? restoredArchiveTakenAt = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(archives);

        if (!backupRootReachable)
        {
            return new StatusVerdict(StatusVerdictKind.BackupFolderNotAvailable, null, null);
        }

        // The listing is newest first; reading position 0 is the only ordering rule, as in v1.
        DateTime? newestTakenAt = archives.Count > 0 ? archives[0].TakenAt : null;

        if (!save.HasSaves || save.LastModified is not { } lastModified)
        {
            return new StatusVerdict(StatusVerdictKind.NoSaveData, newestTakenAt, null);
        }

        if (newestTakenAt is not { } newest)
        {
            return new StatusVerdict(StatusVerdictKind.NeverBackedUp, null, null);
        }

        // A restore leaves older content on disk than the fresh safety backup holds, so when the restored
        // archive is not the newest one the two have diverged, whatever the timestamps say.
        if (restoredArchiveTakenAt is { } restoredAt && restoredAt != newest)
        {
            return new StatusVerdict(StatusVerdictKind.Changed, newest, newest - restoredAt);
        }

        // A partial archive never makes a game up to date, because it misses files.
        DateTime? newestComplete = archives.FirstOrDefault(archive => !archive.IsPartial)?.TakenAt;
        if (newestComplete is { } complete && complete >= lastModified)
        {
            return new StatusVerdict(StatusVerdictKind.UpToDate, complete, null);
        }

        if (newest >= lastModified)
        {
            return new StatusVerdict(StatusVerdictKind.LastBackupPartial, newest, null);
        }

        return new StatusVerdict(StatusVerdictKind.Changed, newest, lastModified - newest);
    }
}
