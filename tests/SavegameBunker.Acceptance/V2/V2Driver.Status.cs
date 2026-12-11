using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core.Backup;
using CoreBackup = SavegameBunker.Core.Backup;
using CoreDomain = SavegameBunker.Core.Domain;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public async Task<StatusOutcome> GetStatusAsync(string catalogPath, string gameId, DateTime? restoredArchiveTakenAt = null)
    {
        var load = await OpenCatalogAsync(catalogPath);
        var report = await _engine.Status.CheckAsync(load, CoreDomain.GameId.Create(gameId)!, restoredArchiveTakenAt, CancellationToken.None);
        var save = report.Save;
        var kind = save.State switch
        {
            CoreBackup.SaveFolderState.Found => SaveKind.Found,
            CoreBackup.SaveFolderState.NoSaves => SaveKind.NoSaves,
            CoreBackup.SaveFolderState.PathError => SaveKind.PathError,
            _ => throw new ArgumentOutOfRangeException(nameof(catalogPath), save.State, "Unknown save folder state."),
        };
        return new StatusOutcome(
            kind,
            save.FileCount,
            save.TotalBytes,
            save.LastModifiedLocal,
            save.Oversized,
            [.. save.Unreadable.Select(path => path.RelativePath)],
            ToComparisonKind(report.Verdict.Kind),
            report.Newest?.TakenAt);
    }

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

    public bool IsOversized(long fileCount, long totalBytes) => SaveSetLimits.IsOversized(fileCount, totalBytes);

    public IReadOnlyList<string> BulkBackupTargets(IReadOnlyList<BulkRow> rows) =>
        [.. BulkRunRules.ChangedTargets(CandidatesOf(rows)).Select(row => row.Name)];

    public IReadOnlyList<string> BulkSelectedTargets(IReadOnlyList<BulkRow> rows) =>
        [.. BulkRunRules.SelectedTargets(CandidatesOf(rows)).Select(row => row.Name)];

    public BulkOutcome BulkBackupOutcome(IReadOnlyList<string> targets, IReadOnlyList<string> failed) =>
        ToBulkOutcome(BulkRunRules.BackupOutcome(targets, failed));

    public BulkOutcome BulkRestoreOutcome(
        IReadOnlyList<string> targets, int restored, IReadOnlyList<string> failed, IReadOnlyList<string> declined) =>
        ToBulkOutcome(BulkRunRules.RestoreOutcome(targets, restored, failed, declined));

    private static List<BulkCandidate> CandidatesOf(IReadOnlyList<BulkRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return [.. rows.Select(row => new BulkCandidate(row.Name, ToVerdictKind(row.Kind), row.IsBusy, row.IsSelected))];
    }

    /// <summary>Success and Cancelled follow from the kind, as V1Driver derives them from v1's result: only a failure or a cancel is not a success.</summary>
    private static BulkOutcome ToBulkOutcome(BulkRunOutcome outcome)
    {
        var kind = outcome.Kind switch
        {
            BulkRunOutcomeKind.SingleSucceeded => BulkOutcomeKind.SingleSucceeded,
            BulkRunOutcomeKind.AllSucceeded => BulkOutcomeKind.AllSucceeded,
            BulkRunOutcomeKind.PartialFailure => BulkOutcomeKind.PartialFailure,
            BulkRunOutcomeKind.PartialSkipped => BulkOutcomeKind.PartialSkipped,
            BulkRunOutcomeKind.Cancelled => BulkOutcomeKind.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Kind, "Unknown bulk outcome kind."),
        };
        var success = kind is not (BulkOutcomeKind.PartialFailure or BulkOutcomeKind.Cancelled);
        return new BulkOutcome(kind, success, kind == BulkOutcomeKind.Cancelled, outcome.Succeeded, outcome.Attempted, outcome.Names);
    }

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
