# Phase 7 Plan Review: grok-4.7

## Verdict
NOT READY. Done exactly as written, criterion 4 is false during an open recovery question and after `RecoveryPending`: the queue is Idle, so Back up stays enabled, and backup never looks at a restore journal. Criterion 5 is false for a settings file that contains a comment or a trailing comma: the plan reads it and the next save rewrites it. The other three criteria are met by the plans, including the 1-second startup target as an owner measurement in 07-14 rather than a failing test.

## Findings

### R-01 [HIGH] Recovery leaves the queue Idle while a journal still owns the save folder
- Where: 07-10 Task 2; 07-09 Task 1; 07-01 Task 2; PA-15
- Evidence: 07-10-PLAN.md:182 ("Between them it asks through `IShellDialogs`"); 07-01-PLAN.md:211 (Idle enables start commands); 05-DECISION-INPUTS.md:171-172 (the recovery question is a `Recovery` queue item so other actions stay disabled); `RestorePlan.Game` exists (`RestorePlan.cs:33`); `AwaitConfirmationAsync` needs a non-null `GameId` (`OperationContracts.cs:165-170`); `RestoreEngine` refuses a new restore when a journal names the target (`RestoreEngine.cs:447-449`); a search of `src/SavegameBunker.Core/Backup` for `Journal` returns no matches; 07-09-PLAN.md:130-132 disables Restore for "no backup, drive offline or folder missing, not yet checked, something runs" and not for `RecoveryPending`
- Problem: The scan operation ends, the dialog is shown, and the queue is Idle, so `CommandGate` enables Back up. Backup does not read journals. The user can archive whatever is at the save path (a folder moved aside, a half-applied swap, or the new tree) and that zip becomes the newest backup. The same hole stays after the failure dialog: 07-09 shows "will ask at the next start" and then leaves Back up enabled for the rest of the session. A later restore of that newest archive puts the torn copy back. An unreadable journal has no `GameId`; a valid or conflicting one does (`JournalEntry.Plan` is set for those, `JournalStore.cs:17`), so PA-15's reason does not apply to the dangerous rows.
- Change: In 07-10 Task 2, keep one `Recovery` operation running across the question. For an assessment whose plan has a `GameId`, ask through `AwaitConfirmationAsync` and call `ExecuteAsync` only with the assessment just shown. For an unreadable journal (no game id), set an explicit gate hold for that one dialog so `CanStart` is false and `CloseFlow` does not take the Idle path. In 07-09 Task 1, when the outcome has `RecoveryPending`, disable Back up and Restore on that row until the next process start, with the "next start" sentence as the tooltip. Narrow PA-15 to the no-game-id case.

### R-02 [MEDIUM] ProbeRoot's action and its access-denied row cannot both be true
- Where: 07-02 Task 3
- Evidence: 07-02-PLAN.md:165 ("access denied never throws and is VolumeOffline"); 07-02-PLAN.md:169 (available if the directory exists, otherwise FolderMissing if `Path.GetPathRoot` exists, otherwise VolumeOffline); `ArchiveStore.IsRootReachable` is `Directory.Exists` inside a catch (`ArchiveStore.cs:198-212`). `Directory.Exists` returns false on access denied and does not throw, so the catch never runs.
- Problem: An executor who follows the action classifies an unreadable folder on a connected volume as FolderMissing. PA-14 then keeps Back up available (`07-01-PLAN.md:133`). An executor who follows the behavior row reports VolumeOffline, and the health check tells the user to reconnect a drive that is present. The new test cannot pass against the algorithm as written.
- Change: Delete the access-denied clause from the behavior row. State that access denied is not observable through `Directory.Exists`, that a thrown `UnauthorizedAccessException` / `IOException` / `ArgumentException` / `NotSupportedException` is VolumeOffline, and that false-without-throw plus an existing root is FolderMissing. Keep PA-14's split (missing folder versus missing volume) as the only App-visible difference.

### R-03 [MEDIUM] A settings file with comments or a trailing comma is rewritten
- Where: 07-04 Task 1
- Evidence: 07-04-PLAN.md:113 ("A file with comments or trailing commas is read; the next save writes it without comments"); REQUIREMENTS.md:113 and APP-09 (an unparsable file is reported and left untouched; the file is comment-free); G11 is the snackbar for a file that could not be read (05-DECISION-INPUTS.md, G11)
- Problem: Default `JsonNode.Parse` rejects comments and trailing commas. The plan opts into reading them and then, on the first close that saves window state, replaces the file and deletes the comments. The user gets no snackbar and no copy of the bytes they had. "Comment-free" is a rule for what the app writes, not a license to rewrite a file the strict parser cannot read.
- Change: Delete that behavior row. Parse with default options. Comments and trailing commas are `Unparsable`: snackbar, `SaveAsync` returns false, bytes unchanged. The app's own saves stay comment-free because it never writes comments.

### R-04 [LOW] The sweep body calls ReportGameCompleted with the wrong shape
- Where: 07-06 Task 2
- Evidence: 07-06-PLAN.md:169 (`ReportGameCompleted(StatusChecked.Of(report))`); `OperationContext.ReportGameCompleted(GameId, GameOutcome)` (`OperationContracts.cs:200`); 07-02-PLAN.md key link already has `ReportGameCompleted(game, StatusChecked.Of(report))`
- Problem: Copied as written, the call does not compile. A "fix" that drops the game id would deliver a completion the bridge cannot apply to a row.
- Change: In the 07-06 action, write `ReportGameCompleted(id, StatusChecked.Of(report))` with the same id passed to `SetCurrentGame`.

### R-05 [LOW] The flush requirement can pass with no failing test
- Where: 07-03 Task 1
- Evidence: 07-03-PLAN.md:110 (if the archive writer has no flush test, "assert the flush by reading the code path in review and say so in the SUMMARY"); `CopyNewAsync` copies and closes with no `FlushToDiskAsync` (`PhysicalFileOperations.cs:129-141`); a search of `tests/` for `Flush(flushToDisk` returns no matches. The acceptance criteria only grep the interface signature.
- Problem: The `<done>` line claims a power cut cannot leave an archive that only looked complete. The verify command stays green if the flush call is never added and the SUMMARY says the code was read.
- Change: Add an acceptance check that fails the task unless `FlushToDiskAsync` is called on the target stream inside `CopyNewAsync` before the handle is disposed (a source grep scoped to that method is enough). Keep the existing "process death is not power loss" wording.

## Planner assumptions to reject or ask the owner about
- PA-15: reject as written. It puts every recovery question between queue operations, which breaks the locked rule in 05-DECISION-INPUTS.md:171-172. Keep a second operation only for a journal with no `GameId`; every other choice stays inside the `Recovery` operation via `AwaitConfirmationAsync`.

## Not checked
- `07-RESEARCH.md` and `07-PATTERNS.md` were not read line by line (the plans' own interface facts were checked against `src/`).
- `06-UI-SPEC.md` was searched, not read through. Contrast ratios in 07-05, the UIA item list in 07-13, and each wiki pitfall page's full checklist were not re-derived.
- No plan was executed and the suite was not run. `StatusChecked : GameOutcome` with an internal constructor does compile and does not trip `OutcomeFactoryTests` (the base constructor is `private protected`, `GameOutcome.cs:15`; the scan flags public and protected constructors only, `OutcomeFactoryTests.cs:18-19`).
