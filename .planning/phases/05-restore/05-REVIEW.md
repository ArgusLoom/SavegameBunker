---
phase: 05-restore
reviewed: 2026-12-16T16:38:40Z
depth: standard
files_reviewed: 36
files_reviewed_list:
  - src/SavegameBunker.App/Properties/Strings.resx
  - src/SavegameBunker.Core/Backup/ArchiveVerifier.cs
  - src/SavegameBunker.Core/Backup/StatusEngine.cs
  - src/SavegameBunker.Core/Backup/StatusVerdict.cs
  - src/SavegameBunker.Core/EngineServices.cs
  - src/SavegameBunker.Core/IO/ArchiveContracts.cs
  - src/SavegameBunker.Core/IO/IFileOperations.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - src/SavegameBunker.Core/Outcomes/GameOutcome.cs
  - src/SavegameBunker.Core/Restore/ActiveRestores.cs
  - src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs
  - src/SavegameBunker.Core/Restore/Crc32.cs
  - src/SavegameBunker.Core/Restore/ExtractionVerifier.cs
  - src/SavegameBunker.Core/Restore/FolderObserver.cs
  - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
  - src/SavegameBunker.Core/Restore/JournalStore.cs
  - src/SavegameBunker.Core/Restore/LeftoverFinder.cs
  - src/SavegameBunker.Core/Restore/LeftoverFolder.cs
  - src/SavegameBunker.Core/Restore/LeftoverScanner.cs
  - src/SavegameBunker.Core/Restore/RecoveryFacts.cs
  - src/SavegameBunker.Core/Restore/RecoveryOutcome.cs
  - src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs
  - src/SavegameBunker.Core/Restore/RestoreEngine.cs
  - src/SavegameBunker.Core/Restore/RestorePlan.cs
  - src/SavegameBunker.Core/Restore/RestorePlanJson.cs
  - src/SavegameBunker.Core/Restore/RestoreRecovery.cs
  - src/SavegameBunker.Core/Restore/RestoreRecoveryTable.cs
  - scripts/skip-allowance.json
  - tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs
  - tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs
  - tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs
  - tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj
  - tests/SavegameBunker.Drill/DrillWorld.cs
  - tests/SavegameBunker.Drill/Program.cs
  - tests/SavegameBunker.Drill/SavegameBunker.Drill.csproj
findings:
  critical: 2
  warning: 8
  info: 5
  total: 15
  necessity: 1
status: issues_found
---

# Phase 5: Code Review Report

**Reviewed:** 2026-12-16T16:38:40Z
**Depth:** standard
**Files Reviewed:** 36
**Status:** issues_found

## Summary

The production restore and recovery code was read against the data-loss paths. The swap order, the
recovery table (all sixteen presence combinations are covered) and the aside-folder coverage check
are sound for the files the walker sees. Two defects remain where the engine acts on incomplete
knowledge: coverage ignores a folder the walker leaves out on purpose and then deletes it, and a
journal that merely cannot be read is treated as one that is not trustworthy, up to a silent delete.

Scope limits: the test files under `tests/SavegameBunker.Core.Tests` (other than the project file)
were not reviewed; only searches and a few excerpts were read. `Strings.Designer.cs` is generated and
was skipped. No build or test was run, as instructed, so every finding comes from reading the code.
The two issues already fixed in `e6a455e` are not repeated.

## Narrative Findings (AI reviewer)

## Critical Issues

### CR-01: A top-level `.savegamebunker` folder in the save folder is deleted with no copy anywhere

**File:** `src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs:34-57`, `src/SavegameBunker.Core/Restore/RestoreEngine.cs:337-355`
**Issue:** `SnapshotWalker` leaves out a root-level `.savegamebunker` entry (any letter case, file or
folder) and only records a `LeftOutFolder` note. The safety copy, the probe, step 16a and the coverage
check all use that walk, so none of them sees the folder. `AsideCoverageCheck` reads
`walk.Snapshot`, ignores `walk.Notes`, and answers `Covered`. The engine then renames the old folder
to trash and `DeleteTree` removes everything, including the left-out content. Startup recovery
(`CleanLeftover`, `FinishRestore`) deletes it through the same check. The restored folder never gets
it back, because extraction refuses that area. This contradicts the stated invariant "no step deletes
a folder that may hold saves the safety copy lacks". The likely content is small (for example a
manifest left by unzipping an archive into the save folder by hand), but the loss is permanent.
**Fix:** Do not report coverage over content that was not compared. In `CheckAsync`, after the walk:

```csharp
if (walk.Notes.Any(note => note.Kind == BackupNoteKind.LeftOutFolder))
{
    return AsideCoverage.NotChecked; // the old folder stays and is named as a leftover
}
```

Add one engine test with `<save>/.savegamebunker/x.dat` that asserts the `-old-` folder survives.

### CR-02: A journal that cannot be read is treated as untrustworthy: silent delete, and no block on a new restore

**File:** `src/SavegameBunker.Core/Restore/JournalStore.cs:186-199` (also `157-161`), `src/SavegameBunker.Core/Restore/RestoreRecoveryTable.cs:181`
**Issue:** `ReadAsync` maps an `IOException` or `UnauthorizedAccessException` (a scanner or backup tool
holding the file, a denied read) to the same result as a parse failure:

- A lone `<id>.json.tmp` becomes `StagingOnly`, which is row RT with the silent action
  `DeleteUnpublishedJournal`. `ExecuteAsync` deletes it without reading it again. A lone tmp that
  parses is a real journal (the publish rename can be lost on power loss, BHV-RESTORE-053), so a
  transient lock at startup can destroy the only record of a half-done swap. The user then gets no
  recovery prompt while the previous saves sit in the `-old-` folder.
- A published `.json` becomes `Invalid`, which `CheckTargetAsync` ignores. A new restore of the same
  folder starts while an interrupted one still owns it, which breaks the RST-06 refusal.

**Fix:** Keep "could not be read" apart from "was read and refused". For example, return an entry with
an `Unreadable` flag and condition `Invalid` (never `StagingOnly`), and make `CheckTargetAsync` answer
`CannotList` (refuse) when any entry is unreadable. Only bytes that were actually read and rejected may
lead to the silent delete. A bounded retry on a sharing violation, as `ArchiveOpener` does, would
remove most transient cases.

## Warnings

### WR-01: The error codes returned after a swap failure state things that did not happen

**File:** `src/SavegameBunker.Core/Restore/RestoreEngine.cs:169, 312-333, 585-616`; `src/SavegameBunker.App/Properties/Strings.resx:207, 227`
**Issue:** The outcome's code is fixed before the engine knows what the recovery decision will do.

- A failed move-in that was rolled back returns `Failed(SwapFailed)` with `RecoveryPending == false`
  and no journal. The text says "See the recovery options the next time the app starts". There are
  none.
- A late write followed by a recreated live folder (row R7) returns
  `FailedPendingRecovery(SavesChangedDuringRestore)`. The text says "the earlier saves were put back".
  They were not; they are in the `-old-` folder, and the user may then delete it as redundant.
- Line 169 returns the same code when a folder appeared and nothing was ever moved.
- A move-aside failure because the save folder vanished returns `SaveFolderInUse` ("Your saves were
  not changed. Close the game").

**Fix:** Choose the code after the decision: one code for "rolled back, nothing pending", one for
"left for recovery". Keep `SavesChangedDuringRestore` only for the path where `PutOldBackAsync`
succeeded. Make the string text neutral where the state is not known, and let `RecoveryPending` drive
the recovery hint. Phase 7 owns the wording, but not which code is returned.

### WR-02: Links inside the save folder are removed by a restore and nothing says so

**File:** `src/SavegameBunker.Core/Restore/RestoreEngine.cs:337-355`, `src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs:42-48`
**Issue:** The walker skips junctions and symbolic links, so they are not in the safety copy and do
not count for coverage. The swap replaces the folder and `DeleteTree` removes the old links. The link
targets keep their data, but the game no longer sees it: a redirected `profiles` junction is simply
gone after a "successful" restore. A save folder that holds only links reads as
`NothingToProtect` and is replaced the same way.
**Fix:** Either treat a skipped link like CR-01 (not covered, keep the `-old-` folder and name it), or
report the removed links in `RestoreRestored` so the UI can warn. If the loss is accepted, record it
in `SPEC.md` under the v2 restore block.

### WR-03: A journals folder that cannot be observed reads as "no journals"

**File:** `src/SavegameBunker.Core/Restore/JournalStore.cs:106-114`
**Issue:** `Directory.Exists` returns `false` on an access or I/O failure, so `ListAsync` returns
`Readable = true` with no entries. `CheckTargetAsync` then lets a restore start and recovery reports
nothing. `FolderObserver` documents exactly this trap and avoids `Directory.Exists`.
**Fix:** Use `FolderObserver.Observe(Folder)`, or call `File.GetAttributes` and treat only not-found as
empty. Every other failure returns `new JournalListing(false, [])`. Note that the first run has no
`<LocalDataRoot>` parent yet, which must still read as empty.

### WR-04: A cancel whose cleanup fails returns plain `Cancelled` and leaves a blocking journal

**File:** `src/SavegameBunker.Core/Restore/RestoreEngine.cs:94-98, 627-663`
**Issue:** `CleanUpAsync` discards the `bool` from `DiscardAsync`. If a scanner holds a file in the
staging folder during a cancel, the staging folder and journal stay, the outcome is `Cancelled`, and
the next restore of that folder is refused with `RestoreInterrupted`. Recovery only runs at startup, so
the user sees a refusal with no earlier warning. The non-cancel path reports this correctly through
`FailCleanAsync`.
**Fix:** Keep the cleanup result on `Attempt`, and map a cancel with a failed cleanup to
`FailedPendingRecovery` (or give `RestoreCancelled` a `RecoveryPending` flag).

### WR-05: The confirmation prompt carries the caller's archive record, not the one read from disk

**File:** `src/SavegameBunker.Core/Restore/RestoreEngine.cs:125`
**Issue:** `RestoreRequest` documents that only `FullPath` is used and that kind and time are derived
again "so a caller cannot pass a record that lies about the file". The prompt is built from
`request.Archive`, so a stale row can ask the user about one date or kind while the file on disk, and
the journal (`ready.Archive.TakenAt`), say another. This is the question that guards the destructive
step.
**Fix:** `new RestorePrompt(request.Game, ready.Archive, game.SaveFolder, target, ready.LiveNewestWriteUtc)`.

### WR-06: A partial archive whose name was changed is restored as a complete one

**File:** `src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs:198-228`
**Issue:** The inspector never reads `manifest.IsComplete`, and `RestorePrompt` carries no such flag.
The only signal is `StoredArchive.Kind`, which comes from the file name, and a hand-renamed archive is
listed as `Complete` (`ArchiveStore.ToArchive`). The user confirms without knowing that files are
missing from the archive, and the restored folder lacks them. The safety copy keeps the old saves, so
this is recoverable.
**Fix:** Carry `IsComplete` (or the skipped paths) from the inspection into `RestorePrompt`.

### WR-07: `RestoreRecovery` keeps per-call state in instance fields on a shared public object

**File:** `src/SavegameBunker.Core/Restore/RestoreRecovery.cs:56-58, 188-189, 682-697`
**Issue:** `_committed` and `_leftover` live on the single `EngineServices.Recovery` instance. Nothing
enforces "one execute at a time". A second `ExecuteAsync` resets `_committed` while the first is after
its first folder move, so the first can then return `Cancelled` with folders already moved, or report
the other call's leftover path.
**Fix:** Move both fields into a small per-call object passed to the private methods.

### WR-08: Impossible-state guard: `IsCancelled` checks on results that are never cancelled

**File:** `src/SavegameBunker.Core/Restore/RestoreRecovery.cs:438-441, 522-525`
**Category:** necessity
**Issue:** `ArchiveVerifier.VerifyAsync` returns only `Ok` or `Fail` and throws on cancellation (its
own remarks and `Backup/ArchiveVerifier.cs` show no `Result.Cancelled`). `ExtractionVerifier.VerifyAsync`
and `VerifyLegacyAsync` return only `Ok` or `Fail` as well. Neither branch can be taken.
**Fix:** Remove both checks. The `OperationCanceledException` handling already covers cancellation.

## Info

### IN-01: A save folder template with a trailing separator makes the leftover scan look inside the folder

**File:** `src/SavegameBunker.Core/Restore/LeftoverScanner.cs:77-80`
**Issue:** `PathResolver` keeps a trailing separator. `FindSiblings(resolved.Value.SaveFolder, ...)`
then takes the save folder itself as the parent, so v1 leftovers beside a linked save folder are
missed.
**Fix:** Pass `Path.TrimEndingDirectorySeparator(resolved.Value.SaveFolder)` and compare that with
`target`.

### IN-02: The leftover report includes folders that recovery still owns

**File:** `src/SavegameBunker.Core/Restore/LeftoverScanner.cs:90-102`
**Issue:** Only `Valid` entries count as owned. Folders named by `Conflicting` journals, or all of them
when the journals folder is unreadable, are reported as leftovers, although recovery may still act on
them.
**Fix:** Include `Conflicting` entries, and report nothing (or flag the report) when the listing is not
readable.

### IN-03: The open-journal check compares targets for equality only

**File:** `src/SavegameBunker.Core/Restore/JournalStore.cs:157-161`
**Issue:** Nested save folders of two games are allowed. A restore of the outer folder is not blocked
by an interrupted restore of the inner one, and it moves and can delete the inner restore's `-old-` and
staging folders (their files are in the outer safety copy).
**Fix:** Block when either target is the same as or inside the other
(`WindowsPathComparer.IsSameOrInside`).

### IN-04: An archive folder that cannot be listed is reported as "archive not found"

**File:** `src/SavegameBunker.Core/Restore/RestoreEngine.cs:492-493`
**Issue:** `FindInArchiveFolder` ignores `ArchiveListing.Readable`.
**Fix:** Return `ArchiveUnreadable` when the listing is not readable.

### IN-05: The acceptance driver collapses distinct failures and drops `RecoveryPending`

**File:** `tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs:165-206`
**Issue:** `SaveFolderInUse`, `SwapFailed`, `RestoreInterrupted` and `JournalFolderUnavailable` all map
to `SwapFailed`, and `RecoveryPending` is not mapped, so an acceptance row cannot detect WR-01 or a
journal left behind.
**Fix:** Core tests assert both today; either keep that as the deliberate split and say so in the
driver comment, or carry `RecoveryPending` into the contract outcome.

---

_Reviewed: 2026-12-16T16:38:40Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
