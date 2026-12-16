namespace SavegameBunker.Core.Backup;

/// <summary>
/// The one rule for "this game should be backed up now" (BAK-14), shared by the bulk run, the startup
/// prompt and the space advisory so they cannot drift apart.
/// </summary>
public static class BackupNeed
{
    /// <summary>
    /// True for Changed, NeverBackedUp, LastBackupPartial and NotFullyChecked. The partial case holds even
    /// when an older complete archive exists: the newest archive is what decides. NotFullyChecked counts
    /// because a bulk run must never skip a game whose data was not fully read. UpToDate, NoSaveData and
    /// BackupFolderNotAvailable never need a backup: there is nothing new, nothing to save, or no way to judge.
    /// </summary>
    /// <param name="kind">The row's verdict.</param>
    public static bool Of(StatusVerdictKind kind) =>
        kind is StatusVerdictKind.Changed
            or StatusVerdictKind.NeverBackedUp
            or StatusVerdictKind.LastBackupPartial
            or StatusVerdictKind.NotFullyChecked;
}
