using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Models;
using SavegameBunker.Services;
using SavegameBunker.ViewModels;

namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// Status slice over v1's <c>SaveStatusScanner</c>, <c>BackupComparer</c> and <c>BulkRunRules</c>.
/// Every enum conversion is an explicit switch that throws on an unknown value, so a kind v1 adds
/// later cannot map silently to the wrong neutral one (T-01-27).
/// </summary>
public sealed partial class V1Driver
{
    /// <summary>
    /// Scans and compares the way the status sweep does: scan with the backup folder (so the app's
    /// own archives never count as saves), list archives only when the folder is reachable, then
    /// compare. The scan's free-text <c>Error</c> is not mapped: its <c>PathError</c> kind already
    /// says what the user has to fix, and wording is not part of the contract.
    /// </summary>
    public async Task<StatusOutcome> GetStatusAsync(
        string catalogPath, string gameId, DateTime? restoredArchiveTakenAt = null)
    {
        var context = await LoadGameAsync(catalogPath, gameId);

        return await Task.Run(() =>
        {
            var status = SaveStatusScanner.Scan(context.Game, context.BackupRoot);

            var listable = false;
            IReadOnlyList<BackupArchive> backups = [];
            if (context.BackupRoot is not null && _backup.IsBackupRootReachable(context.BackupRoot))
            {
                listable = _backup.TryListBackups(context.BackupRoot, context.Game, out backups);
            }

            var comparison = BackupComparer.Compare(status, listable, backups, restoredArchiveTakenAt);
            return new StatusOutcome(
                SaveKindOf(status.Kind),
                status.FileCount,
                status.TotalBytes,
                status.LastModified,
                status.Oversized,
                status.SkippedPaths,
                ComparisonKindOf(comparison.Kind),
                comparison.NewestBackupTakenAt);
        });
    }

    public ComparisonResult Compare(
        SaveSnapshot save,
        bool backupRootReachable,
        IReadOnlyList<ArchiveInfo> archives,
        DateTime? restoredArchiveTakenAt = null)
    {
        var v1Save = new SaveStatus(
            V1SaveKindOf(save.Kind), save.FileCount, save.TotalBytes, save.LastModified, save.Oversized, null);
        var v1Archives = archives.Select(a => new BackupArchive(a.FilePath, a.TakenAt, a.SizeBytes)).ToList();

        var comparison = BackupComparer.Compare(v1Save, backupRootReachable, v1Archives, restoredArchiveTakenAt);
        return new ComparisonResult(ComparisonKindOf(comparison.Kind), comparison.NewestBackupTakenAt, comparison.Elapsed);
    }

    public bool NeedsBackup(ComparisonKind kind) => BulkRunRules.NeedsBackup(V1ComparisonKindOf(kind));

    public bool IsOversized(long fileCount, long totalBytes) => SaveStatusScanner.IsOversized(fileCount, totalBytes);

    public IReadOnlyList<string> BulkBackupTargets(IReadOnlyList<BulkRow> rows) =>
        [.. BulkRunRules.ChangedTargets(RowsOf(rows)).Select(row => row.DisplayName)];

    public IReadOnlyList<string> BulkSelectedTargets(IReadOnlyList<BulkRow> rows) =>
        [.. BulkRunRules.SelectedTargets(RowsOf(rows)).Select(row => row.DisplayName)];

    /// <summary>
    /// v1 returns prose only, so the shape is read by matching the message against the one sentence
    /// each shape would produce for these inputs; text that matches none (or two) throws.
    /// </summary>
    public BulkOutcome BulkBackupOutcome(IReadOnlyList<string> targets, IReadOnlyList<string> failed)
    {
        const string allSucceeded = "str_bulkBackup_allSucceeded";
        const string partialFailure = "str_bulkBackup_partialFailure";

        var result = BulkRunRules.BackupOutcome(
            [.. targets.Select(RowNamed)], failed, allSucceeded, partialFailure);

        var rules = new List<MessageRule<BulkOutcomeKind>>
        {
            Rule(BulkOutcomeKind.AllSucceeded, Strings.Format(allSucceeded, targets.Count), "#L70"),
            Rule(BulkOutcomeKind.PartialFailure, Strings.Format(
                partialFailure, targets.Count - failed.Count, targets.Count, string.Join(", ", failed)), "#L71-L72"),
        };
        if (targets.Count > 0)
        {
            rules.Add(Rule(BulkOutcomeKind.SingleSucceeded, Strings.Format("str_bulkBackup_one", targets[0]), "#L69"));
        }

        return Shape(V1MessageMap.Map(rules, result.Message), result, targets, restored: targets.Count - failed.Count, failed, []);
    }

    /// <summary>The restore twin of <see cref="BulkBackupOutcome"/>, with its two extra shapes (cancelled, declined).</summary>
    public BulkOutcome BulkRestoreOutcome(
        IReadOnlyList<string> targets, int restored, IReadOnlyList<string> failed, IReadOnlyList<string> declined)
    {
        var result = BulkRunRules.RestoreOutcome([.. targets.Select(RowNamed)], restored, failed, declined);

        var rules = new List<MessageRule<BulkOutcomeKind>>
        {
            Rule(BulkOutcomeKind.Cancelled, Strings.Get("str_restore_cancelled"), "#L90"),
            Rule(BulkOutcomeKind.PartialFailure, Strings.Format(
                "str_bulkRestoreSelected_partialFailure", restored, targets.Count, string.Join(", ", failed)), "#L93-L94"),
            Rule(BulkOutcomeKind.PartialSkipped, Strings.Format(
                "str_bulkRestoreSelected_partialSkipped", restored, targets.Count, string.Join(", ", declined)), "#L97-L98"),
            Rule(BulkOutcomeKind.AllSucceeded, Strings.Format("str_bulkRestoreSelected_allSucceeded", targets.Count), "#L102"),
        };
        if (targets.Count > 0)
        {
            rules.Add(Rule(BulkOutcomeKind.SingleSucceeded, Strings.Format("str_bulkRestore_one", targets[0]), "#L101"));
        }

        return Shape(V1MessageMap.Map(rules, result.Message), result, targets, restored, failed, declined);
    }

    /// <summary>One exact bulk sentence; <paramref name="lines"/> is the <c>#Lx</c> anchor of the line that composes it.</summary>
    private static MessageRule<BulkOutcomeKind> Rule(BulkOutcomeKind kind, string message, string lines) =>
        new(kind, message, null, "src/SavegameBunker/ViewModels/BulkRunRules.cs" + lines + "@v1.0.2");

    /// <summary>
    /// Fills the numbers and names a shape reports from the inputs the sentence was composed from,
    /// which the message has just been proved to match.
    /// </summary>
    private static BulkOutcome Shape(
        BulkOutcomeKind kind,
        OperationResult result,
        IReadOnlyList<string> targets,
        int restored,
        IReadOnlyList<string> failed,
        IReadOnlyList<string> declined) =>
        kind switch
        {
            BulkOutcomeKind.SingleSucceeded => new(kind, result.Success, result.Cancelled, 1, 1, [targets[0]]),
            BulkOutcomeKind.AllSucceeded => new(kind, result.Success, result.Cancelled, targets.Count, targets.Count, []),
            BulkOutcomeKind.PartialFailure => new(kind, result.Success, result.Cancelled, restored, targets.Count, failed),
            BulkOutcomeKind.PartialSkipped => new(kind, result.Success, result.Cancelled, restored, targets.Count, declined),
            BulkOutcomeKind.Cancelled => new(kind, result.Success, result.Cancelled, 0, targets.Count, []),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown bulk outcome kind."),
        };

    private static GameRowViewModel RowNamed(string name) =>
        new(new Game { Id = name, DisplayName = name, SaveDirTemplate = "%APPDATA%/x" });

    private static List<GameRowViewModel> RowsOf(IReadOnlyList<BulkRow> rows)
    {
        var result = new List<GameRowViewModel>();
        foreach (var spec in rows)
        {
            var row = RowNamed(spec.Name);
            row.ApplyBackupComparison(spec.Kind switch
            {
                ComparisonKind.UpToDate => BackupComparison.UpToDate(new DateTime(2026, 1, 1, 12, 0, 0)),
                ComparisonKind.SavesChangedSinceBackup => BackupComparison.SavesChangedSinceBackup(
                    new DateTime(2026, 1, 1, 12, 0, 0), TimeSpan.FromHours(2)),
                ComparisonKind.NeverBackedUp => BackupComparison.NeverBackedUp(),
                ComparisonKind.LastBackupPartial => BackupComparison.LastBackupPartial(new DateTime(2026, 1, 1, 12, 0, 0)),
                ComparisonKind.NoSaveData => BackupComparison.NoSaveData(null),
                ComparisonKind.BackupFolderNotAvailable => BackupComparison.FolderNotAvailable(),
                _ => throw new ArgumentOutOfRangeException(nameof(rows), spec.Kind, "Unknown comparison kind."),
            });
            row.IsBusy = spec.IsBusy;
            row.IsSelected = spec.IsSelected;
            result.Add(row);
        }

        return result;
    }

    private static SaveKind SaveKindOf(SaveStatusKind kind) => kind switch
    {
        SaveStatusKind.Found => SaveKind.Found,
        SaveStatusKind.NoSaves => SaveKind.NoSaves,
        SaveStatusKind.PathError => SaveKind.PathError,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A scan never reports this kind."),
    };

    private static SaveStatusKind V1SaveKindOf(SaveKind kind) => kind switch
    {
        SaveKind.Found => SaveStatusKind.Found,
        SaveKind.NoSaves => SaveStatusKind.NoSaves,
        SaveKind.PathError => SaveStatusKind.PathError,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown save kind."),
    };

    private static ComparisonKind ComparisonKindOf(BackupComparisonKind kind) => kind switch
    {
        BackupComparisonKind.UpToDate => ComparisonKind.UpToDate,
        BackupComparisonKind.SavesChangedSinceBackup => ComparisonKind.SavesChangedSinceBackup,
        BackupComparisonKind.NeverBackedUp => ComparisonKind.NeverBackedUp,
        BackupComparisonKind.LastBackupPartial => ComparisonKind.LastBackupPartial,
        BackupComparisonKind.NoSaveData => ComparisonKind.NoSaveData,
        BackupComparisonKind.BackupFolderNotAvailable => ComparisonKind.BackupFolderNotAvailable,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A finished comparison never reports this kind."),
    };

    private static BackupComparisonKind V1ComparisonKindOf(ComparisonKind kind) => kind switch
    {
        ComparisonKind.UpToDate => BackupComparisonKind.UpToDate,
        ComparisonKind.SavesChangedSinceBackup => BackupComparisonKind.SavesChangedSinceBackup,
        ComparisonKind.NeverBackedUp => BackupComparisonKind.NeverBackedUp,
        ComparisonKind.LastBackupPartial => BackupComparisonKind.LastBackupPartial,
        ComparisonKind.NoSaveData => BackupComparisonKind.NoSaveData,
        ComparisonKind.BackupFolderNotAvailable => BackupComparisonKind.BackupFolderNotAvailable,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown comparison kind."),
    };
}
