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
        DateTime older = save.AddHours(-1);
        DateTime partial = save.AddHours(1);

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
        AssertOutcome(BulkRunOutcomeKind.SingleSucceeded, 1, 1, ["Alpha"], BulkRunRules.BackupOutcome(["Alpha"], []));
        AssertOutcome(BulkRunOutcomeKind.AllSucceeded, 2, 2, [], BulkRunRules.BackupOutcome(["Alpha", "Beta"], []));
        AssertOutcome(
            BulkRunOutcomeKind.PartialFailure, 1, 3, ["Beta", "Gamma"], BulkRunRules.BackupOutcome(["Alpha", "Beta", "Gamma"], ["Beta", "Gamma"]));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-116")]
    public void A_bulk_restore_is_cancelled_when_nothing_was_restored_and_a_failure_wins_over_a_decline()
    {
        AssertOutcome(BulkRunOutcomeKind.Cancelled, 0, 2, [], BulkRunRules.RestoreOutcome(["Alpha", "Beta"], 0, [], ["Alpha", "Beta"]));
        AssertOutcome(
            BulkRunOutcomeKind.PartialFailure, 1, 3, ["Gamma"], BulkRunRules.RestoreOutcome(["Alpha", "Beta", "Gamma"], 1, ["Gamma"], ["Beta"]));
        AssertOutcome(BulkRunOutcomeKind.PartialSkipped, 1, 2, ["Beta"], BulkRunRules.RestoreOutcome(["Alpha", "Beta"], 1, [], ["Beta"]));
        AssertOutcome(BulkRunOutcomeKind.SingleSucceeded, 1, 1, ["Alpha"], BulkRunRules.RestoreOutcome(["Alpha"], 1, [], []));
        AssertOutcome(BulkRunOutcomeKind.AllSucceeded, 2, 2, [], BulkRunRules.RestoreOutcome(["Alpha", "Beta"], 2, [], []));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-142")]
    public void A_bulk_run_claims_all_only_when_every_target_was_covered()
    {
        // A mid-run cancel: two of three were restored, none failed, none was declined, one was never reached.
        AssertOutcome(BulkRunOutcomeKind.PartialSkipped, 2, 3, [], BulkRunRules.RestoreOutcome(["Alpha", "Beta", "Gamma"], 2, [], []));
        AssertOutcome(BulkRunOutcomeKind.Cancelled, 0, 0, [], BulkRunRules.RestoreOutcome([], 0, [], []));
        AssertOutcome(BulkRunOutcomeKind.Cancelled, 0, 0, [], BulkRunRules.BackupOutcome([], []));
        AssertOutcome(BulkRunOutcomeKind.PartialFailure, 2, 3, ["Gamma"], BulkRunRules.BackupOutcome(["Alpha", "Beta", "Gamma"], ["Gamma"]));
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

    private static void AssertOutcome(BulkRunOutcomeKind kind, int succeeded, int attempted, string[] names, BulkRunOutcome actual)
    {
        Assert.Equal(kind, actual.Kind);
        Assert.Equal(succeeded, actual.Succeeded);
        Assert.Equal(attempted, actual.Attempted);
        Assert.Equal(names, actual.Names);
    }
}
