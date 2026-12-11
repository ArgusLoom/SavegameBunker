using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core.Backup;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public Task<StatusOutcome> GetStatusAsync(string catalogPath, string gameId, DateTime? restoredArchiveTakenAt = null) =>
        Pending.Op<Task<StatusOutcome>>(Slice.Status, nameof(GetStatusAsync));

    public ComparisonResult Compare(
        SaveSnapshot save,
        bool backupRootReachable,
        IReadOnlyList<ArchiveInfo> archives,
        DateTime? restoredArchiveTakenAt = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(archives);

        var verdict = LegacyComparer.Compare(
            new LegacySave(save.Kind == SaveKind.Found, save.LastModified),
            backupRootReachable,
            [.. archives.Select(a => new LegacyArchive(a.TakenAt, a.NameKind == ArchiveNameKind.Partial))],
            restoredArchiveTakenAt);
        return new ComparisonResult(ToComparisonKind(verdict.Kind), verdict.NewestTakenAt, verdict.Elapsed);
    }

    public bool NeedsBackup(ComparisonKind kind) => BackupNeed.Of(ToVerdictKind(kind));

    public bool IsOversized(long fileCount, long totalBytes) => Pending.Op<bool>(Slice.Status, nameof(IsOversized));

    public IReadOnlyList<string> BulkBackupTargets(IReadOnlyList<BulkRow> rows) =>
        Pending.Op<IReadOnlyList<string>>(Slice.Status, nameof(BulkBackupTargets));

    public IReadOnlyList<string> BulkSelectedTargets(IReadOnlyList<BulkRow> rows) =>
        Pending.Op<IReadOnlyList<string>>(Slice.Status, nameof(BulkSelectedTargets));

    public BulkOutcome BulkBackupOutcome(IReadOnlyList<string> targets, IReadOnlyList<string> failed) =>
        Pending.Op<BulkOutcome>(Slice.Status, nameof(BulkBackupOutcome));

    public BulkOutcome BulkRestoreOutcome(
        IReadOnlyList<string> targets, int restored, IReadOnlyList<string> failed, IReadOnlyList<string> declined) =>
        Pending.Op<BulkOutcome>(Slice.Status, nameof(BulkRestoreOutcome));

    private static ComparisonKind ToComparisonKind(StatusVerdictKind kind) => kind switch
    {
        StatusVerdictKind.UpToDate => ComparisonKind.UpToDate,
        StatusVerdictKind.Changed => ComparisonKind.SavesChangedSinceBackup,

        // The driver vocabulary has no "not fully checked" kind; only GetStatusAsync can produce it.
        StatusVerdictKind.NotFullyChecked => ComparisonKind.SavesChangedSinceBackup,
        StatusVerdictKind.LastBackupPartial => ComparisonKind.LastBackupPartial,
        StatusVerdictKind.NeverBackedUp => ComparisonKind.NeverBackedUp,
        StatusVerdictKind.NoSaveData => ComparisonKind.NoSaveData,
        StatusVerdictKind.BackupFolderNotAvailable => ComparisonKind.BackupFolderNotAvailable,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown status verdict kind."),
    };

    private static StatusVerdictKind ToVerdictKind(ComparisonKind kind) => kind switch
    {
        ComparisonKind.UpToDate => StatusVerdictKind.UpToDate,
        ComparisonKind.SavesChangedSinceBackup => StatusVerdictKind.Changed,
        ComparisonKind.NeverBackedUp => StatusVerdictKind.NeverBackedUp,
        ComparisonKind.LastBackupPartial => StatusVerdictKind.LastBackupPartial,
        ComparisonKind.NoSaveData => StatusVerdictKind.NoSaveData,
        ComparisonKind.BackupFolderNotAvailable => StatusVerdictKind.BackupFolderNotAvailable,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown comparison kind."),
    };
}
