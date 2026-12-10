using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public Task<StatusOutcome> GetStatusAsync(string catalogPath, string gameId, DateTime? restoredArchiveTakenAt = null) =>
        Pending.Op<Task<StatusOutcome>>(Slice.Status, nameof(GetStatusAsync));

    public ComparisonResult Compare(
        SaveSnapshot save,
        bool backupRootReachable,
        IReadOnlyList<ArchiveInfo> archives,
        DateTime? restoredArchiveTakenAt = null) =>
        Pending.Op<ComparisonResult>(Slice.Status, nameof(Compare));

    public bool NeedsBackup(ComparisonKind kind) => Pending.Op<bool>(Slice.Status, nameof(NeedsBackup));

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
}
