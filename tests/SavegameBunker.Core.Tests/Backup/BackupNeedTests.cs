using SavegameBunker.Core.Backup;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// BAK-14: the one "needs a backup" rule and the bulk-run rules built on it. The acceptance vocabulary has
/// no "not fully checked" kind, so that case, and the newest-partial adjacency, are proven here.
/// </summary>
public sealed class BackupNeedTests
{
    private static BulkCandidate Row(string name, StatusVerdictKind verdict, bool busy = false, bool selected = false) =>
        new(name, verdict, busy, selected);

    [Theory]
    [Trait("Behavior", "BHV-STATUS-111")]
    [InlineData(StatusVerdictKind.Changed, true)]
    [InlineData(StatusVerdictKind.NeverBackedUp, true)]
    [InlineData(StatusVerdictKind.LastBackupPartial, true)]
    [InlineData(StatusVerdictKind.NotFullyChecked, true)]
    [InlineData(StatusVerdictKind.UpToDate, false)]
    [InlineData(StatusVerdictKind.NoSaveData, false)]
    [InlineData(StatusVerdictKind.BackupFolderNotAvailable, false)]
    public void A_game_needs_a_backup_when_it_changed_was_never_backed_up_has_a_partial_newest_or_was_not_fully_checked(
        StatusVerdictKind kind, bool expected)
    {
        Assert.Equal(expected, BackupNeed.Of(kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-112")]
    public void A_newest_partial_archive_needs_a_backup_even_when_an_older_complete_archive_exists()
    {
        DateTime save = new(2026, 12, 10, 12, 0, 0);
        DateTime older = save.AddHours(1);
        DateTime partial = save.AddHours(2);

        StatusVerdict verdict = LegacyComparer.Compare(
            new LegacySave(true, save), true, [new LegacyArchive(partial, true), new LegacyArchive(older, false)]);

        Assert.Equal(StatusVerdictKind.LastBackupPartial, verdict.Kind);
        Assert.True(BackupNeed.Of(verdict.Kind));
        BulkCandidate row = Row("Alpha", verdict.Kind);
        Assert.Equal(["Alpha"], BulkRunRules.ChangedTargets([row]).Select(r => r.Name));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-113")]
    public void Changed_targets_keep_row_order_include_not_fully_checked_and_drop_busy_and_unneeded_rows()
    {
        BulkCandidate[] rows =
        [
            Row("Zulu", StatusVerdictKind.Changed),
            Row("Busy", StatusVerdictKind.Changed, busy: true),
            Row("Fine", StatusVerdictKind.UpToDate),
            Row("Unread", StatusVerdictKind.NotFullyChecked),
            Row("Empty", StatusVerdictKind.NoSaveData),
            Row("Offline", StatusVerdictKind.BackupFolderNotAvailable),
            Row("Alpha", StatusVerdictKind.NeverBackedUp),
            Row("Partial", StatusVerdictKind.LastBackupPartial),
        ];

        Assert.Equal(["Zulu", "Unread", "Alpha", "Partial"], BulkRunRules.ChangedTargets(rows).Select(r => r.Name));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-114")]
    public void Selected_targets_keep_row_order_and_drop_busy_rows_whatever_the_verdict()
    {
        BulkCandidate[] rows =
        [
            Row("Zulu", StatusVerdictKind.UpToDate, selected: true),
            Row("Skip", StatusVerdictKind.Changed),
            Row("Busy", StatusVerdictKind.Changed, busy: true, selected: true),
            Row("Alpha", StatusVerdictKind.NoSaveData, selected: true),
        ];

        Assert.Equal(["Zulu", "Alpha"], BulkRunRules.SelectedTargets(rows).Select(r => r.Name));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-115")]
    public void A_bulk_backup_closes_as_single_all_or_partial_failure()
    {
        Assert.Equal(new BulkRunOutcome(BulkRunOutcomeKind.SingleSucceeded, 1, 1, ["Alpha"]), Normalize(BulkRunRules.BackupOutcome(["Alpha"], [])));
        Assert.Equal(new BulkRunOutcome(BulkRunOutcomeKind.AllSucceeded, 2, 2, []), Normalize(BulkRunRules.BackupOutcome(["Alpha", "Beta"], [])));
        Assert.Equal(
            new BulkRunOutcome(BulkRunOutcomeKind.PartialFailure, 1, 3, ["Beta", "Gamma"]),
            Normalize(BulkRunRules.BackupOutcome(["Alpha", "Beta", "Gamma"], ["Beta", "Gamma"])));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-116")]
    public void A_bulk_restore_is_cancelled_when_nothing_was_restored_and_a_failure_wins_over_a_decline()
    {
        Assert.Equal(BulkRunOutcomeKind.Cancelled, BulkRunRules.RestoreOutcome(["Alpha", "Beta"], 0, [], ["Alpha", "Beta"]).Kind);
        Assert.Equal(
            new BulkRunOutcome(BulkRunOutcomeKind.PartialFailure, 1, 3, ["Gamma"]),
            Normalize(BulkRunRules.RestoreOutcome(["Alpha", "Beta", "Gamma"], 1, ["Gamma"], ["Beta"])));
        Assert.Equal(
            new BulkRunOutcome(BulkRunOutcomeKind.PartialSkipped, 1, 2, ["Beta"]),
            Normalize(BulkRunRules.RestoreOutcome(["Alpha", "Beta"], 1, [], ["Beta"])));
        Assert.Equal(new BulkRunOutcome(BulkRunOutcomeKind.SingleSucceeded, 1, 1, ["Alpha"]), Normalize(BulkRunRules.RestoreOutcome(["Alpha"], 1, [], [])));
        Assert.Equal(new BulkRunOutcome(BulkRunOutcomeKind.AllSucceeded, 2, 2, []), Normalize(BulkRunRules.RestoreOutcome(["Alpha", "Beta"], 2, [], [])));
    }

    [Theory]
    [Trait("Behavior", "BHV-STATUS-117")]
    [InlineData(20_000, 0, false)]
    [InlineData(20_001, 0, true)]
    [InlineData(0, 5L * 1024 * 1024 * 1024, false)]
    [InlineData(0, 5L * 1024 * 1024 * 1024 + 1, true)]
    public void A_save_set_is_oversized_only_strictly_above_either_limit(long files, long bytes, bool expected)
    {
        Assert.Equal(expected, SaveSetLimits.IsOversized(files, bytes));
    }

    // Records compare their lists by reference, so the names are copied into a plain array first.
    private static BulkRunOutcome Normalize(BulkRunOutcome outcome) => outcome with { Names = [.. outcome.Names] };
}
