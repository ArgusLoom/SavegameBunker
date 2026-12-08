---
type: behavior
description: "Which comparison verdicts make a bulk run back a game up, which rows a bulk run covers, and how a bulk backup or restore closes"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/ViewModels/BulkRunRules.cs@v1.0.2
  - tests/SavegameBunker.Tests/BulkRunRulesTests.cs@v1.0.2
  - SPEC.md#2-save-status-and-backup-comparison
---

# Bulk runs

Entries for the pure rules every bulk path shares: the verdicts that mean a game needs a backup, the two ways a bulk run picks
its games, and the sentence that closes a bulk backup or a bulk restore. The start-up reminder, the space advisory and the
bulk coordinator all read the same rule, so a game the status column calls unprotected is the game a bulk run covers. The
tests hold the behaviour; this page maps each ID to its test and does not restate the Given/When/Then. The verdicts
themselves come from [Status comparison](status-comparison.md).

`IStatusDriver.NeedsBackup` is the pure rule over `ComparisonKind`. The target selections take neutral rows (`BulkRow`: a
unique name, a verdict, busy and ticked flags) and return the names of the games a run covers, in input order; a row that is
already on its own backup or restore is left out instead of being claimed twice. The closing sentence is reported as a
`BulkOutcome`: its shape (one game named, all counted, partial failure, declined games named, cancelled), whether it reads as
a success or a cancel, and the counts and names it reports. The wording is not part of the contract. v1 returns prose only, so
the driver reads the shape by matching the message against the one sentence each shape would produce for the same inputs, and
text that matches none of them fails the test.

v1's own tests held five of the six verdicts plus a transient "still checking" row; the driver has no kind for a row that has
not reported yet, so that row has no counterpart. The sixth verdict, a last backup that is partial, is pinned here because
the rule selects it (BHV-STATUS-003 also reads it) and a partial archive never makes a game safe. The doc comment on
`BulkRunRules.NeedsBackup` in v1 still says the rule selects exactly two verdicts, which no longer matches the code.

### BHV-STATUS-032 — Only changed, never-backed-up and last-backup-partial games need a backup
- **Test:** `StatusContract.NeedsBackup_is_true_only_for_changed_never_backed_up_and_last_backup_partial` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.NeedsBackup_is_true_only_for_changed_and_never_backed_up@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): a game that is up to date, has no save data, or cannot be judged must not be swept into a backup run, and one that is unprotected must not be missed.

### BHV-STATUS-033 — The "back up what changed" run keeps input order and skips busy rows
- **Test:** `StatusContract.ChangedTargets_keeps_input_order_and_skips_busy_rows` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.ChangedTargets_keeps_input_order_and_skips_busy_rows@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): a row that went busy after the last sweep settled is not claimed a second time.

### BHV-STATUS-034 — Ticked games are covered whatever their verdict, except busy ones
- **Test:** `StatusContract.SelectedTargets_keeps_input_order_and_skips_busy_rows` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.SelectedTargets_keeps_input_order_and_skips_busy_rows@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#2-save-status-and-backup-comparison): ticking a game is an explicit choice, so its verdict does not filter it.

### BHV-STATUS-035 — A bulk backup of one game names it
- **Test:** `StatusContract.BackupOutcome_names_the_single_game_when_one_target_succeeds` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.BackupOutcome_names_the_single_game_when_one_target_succeeds@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the closing sentence says what the run did.

### BHV-STATUS-036 — A bulk backup of several games counts them
- **Test:** `StatusContract.BackupOutcome_counts_the_games_when_several_targets_succeed` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.BackupOutcome_uses_the_all_succeeded_key_for_several_targets@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): the closing sentence says what the run did.

### BHV-STATUS-037 — A bulk backup with a failure reports how many worked and names the failed games
- **Test:** `StatusContract.BackupOutcome_reports_partial_failure_with_counts_and_names` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.BackupOutcome_reports_partial_failure_with_counts_and_names@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a failed game is named, not folded into a count.

### BHV-STATUS-038 — A bulk restore that restored nothing and failed nothing reads as cancelled
- **Test:** `StatusContract.RestoreOutcome_is_a_cancel_when_nothing_was_restored_and_nothing_failed` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.RestoreOutcome_is_a_cancel_when_nothing_was_restored_and_nothing_failed@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#4-restore): declining every game is not a failure and must not be reported as one.

### BHV-STATUS-039 — A failure in a bulk restore wins over a declined game
- **Test:** `StatusContract.RestoreOutcome_failure_wins_over_declined` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.RestoreOutcome_failure_wins_over_declined@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a run with a failure never closes as a success.

### BHV-STATUS-040 — A bulk restore with declined games names them and never claims all
- **Test:** `StatusContract.RestoreOutcome_names_declined_games_without_claiming_all` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.RestoreOutcome_names_declined_games_without_claiming_all@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#4-restore): the run reports how many games were actually restored, so "all" is never said over a declined game.

### BHV-STATUS-041 — A bulk restore of one game names it, of several counts them
- **Test:** `StatusContract.RestoreOutcome_names_the_single_game_or_counts_all` (acceptance suite)
- **Ported from:** `BulkRunRulesTests.RestoreOutcome_names_the_single_game_or_counts_all@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#4-restore): the closing sentence says what the run did.
