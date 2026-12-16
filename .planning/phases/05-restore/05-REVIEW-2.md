---
phase: 05-restore
reviewed: 2026-12-16T17:49:24Z
depth: standard
files_reviewed: 19
files_reviewed_list:
  - SPEC.md
  - docs/wiki/behaviors/restore-recovery.md
  - docs/wiki/behaviors/restore-safety-backup.md
  - docs/wiki/behaviors/restore-swap.md
  - src/SavegameBunker.App/Properties/Strings.Designer.cs
  - src/SavegameBunker.App/Properties/Strings.resx
  - src/SavegameBunker.Core/Backup/SnapshotWalker.cs
  - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
  - src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs
  - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
  - src/SavegameBunker.Core/Restore/JournalStore.cs
  - src/SavegameBunker.Core/Restore/RestoreEngine.cs
  - src/SavegameBunker.Core/Restore/RestoreRecovery.cs
  - tests/SavegameBunker.Core.Tests/Restore/RestoreCancelTests.cs
  - tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs
  - tests/SavegameBunker.Core.Tests/Restore/RestoreFailureTests.cs
  - tests/SavegameBunker.Core.Tests/Restore/RestoreLinkTests.cs
  - tests/SavegameBunker.Core.Tests/Restore/RestorePlanJsonTests.cs
  - tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryBehaviorTests.cs
findings:
  critical: 0
  warning: 2
  info: 1
  total: 3
  necessity: 0
status: issues_found
---

# Phase 5: Code Review Report, second pass

**Reviewed:** 2026-12-16T17:49:24Z
**Depth:** standard
**Files Reviewed:** 19
**Status:** issues_found

## Summary

Scope was `git diff bf3b4fd..HEAD -- src tests docs/wiki SPEC.md`: the fixes for `05-REVIEW.md` and
the rename-to-trash recovery change (`8bf5a4f`). No path was found in these changes that deletes save
data. Two defects remain, both in recovery: the CR-01/WR-02 fix lost the "not covered" answer for some
folders, and the CR-02 fix still lets the one offered choice delete a journal that has become readable.

No build or test was run. Every finding comes from reading the code. Finding IDs continue from
`05-REVIEW.md` so they do not collide with the open IN-01 to IN-05.

| Earlier finding | Result |
|-----------------|--------|
| CR-01 | Closed. Introduces WR-09. |
| CR-02 | Silent delete and missing block are closed. Prompted delete path: WR-10. |
| WR-01 | Closed. |
| WR-02 | Closed. Introduces WR-09 (same lines as CR-01). |
| WR-03, WR-04, WR-05, WR-07, WR-08 | Closed. |
| WR-06 | Closed for an archive readable at the question. Remainder: IN-06. |
| `8bf5a4f` | No defect found. A cancel or a running restore still keeps the journal. |

## Narrative Findings (AI reviewer)

## Warnings

### WR-09: The left-out check returns before the comparison, so a folder known to be uncovered reads as `NotChecked`

**File:** `src/SavegameBunker.Core/Restore/AsideCoverageCheck.cs:42-47`; effect at `src/SavegameBunker.Core/Restore/RestoreRecoveryTable.cs:185`
**Issue:** The new early return fires for any link or top-level `.savegamebunker` entry, before the
path, length and hash comparisons. A folder that holds such an entry and also a save the safety copy
lacks now answers `NotChecked` instead of `NotCovered`. Row R3 (MidSwap) withholds `FinishRestore`
only for `NotCovered`. So recovery now offers `FinishRestore` in this case: a game folder with a
junction, a late write after the safety copy, and a crash between move-aside and move-in. Choosing it
makes the older archive live and leaves the newest save in the `-old-` folder. Nothing is deleted, but
the table withholds that choice on purpose. The class remarks also state that a known "uncovered" wins
over "could not be compared".
**Fix:** Apply the left-out condition at the end, as unreadable files already are.

```csharp
bool leftOut = walk.SkippedLinks || walk.Notes.Any(note => note.Kind == BackupNoteKind.LeftOutFolder);

// ... path, length and hash comparisons unchanged, they still return NotCovered ...

return leftOut || hashed.Filled is null || snapshot.Unreadable.Count > 0 ? AsideCoverage.NotChecked : AsideCoverage.Covered;
```

Add one test: an old folder with a link and an extra file must assess as `NotCovered` and must not
offer `FinishRestore`.

### WR-10: `KeepFolders` deletes an unreadable journal without checking whether it can be read now

**File:** `src/SavegameBunker.Core/Restore/RestoreRecovery.cs:195-198, 213, 534-539`; `src/SavegameBunker.Core/Restore/JournalStore.cs:202-206`
**Issue:** An entry with `Unreadable` set has no plan, so its only choice is `KeepFolders`.
`ChangedSince` returns `false` for every planless entry, and `ExecuteAsync` goes straight to
`DeleteJournalAsync`. If a scanner held the file at the scan and released it before the user answered,
a valid journal is deleted. `PutOldBack` and `FinishRestore` are then lost for good. In row R3 the
live folder is missing and the saves stay under the `-old-` name, with nothing left to move them back.
This breaks the contract of `shown`: a difference on the disk must return `StateChanged` with nothing
written. No bounded retry was added, so a short lock is enough to reach this prompt.
**Fix:** Before acting on an unreadable entry, read it again.

```csharp
if (shown.Entry.Unreadable)
{
    JournalListing now = await _journals.ListAsync(ct).ConfigureAwait(false);
    bool stillUnreadable = now.Entries.Any(entry =>
        entry.Unreadable && WindowsPathComparer.Instance.Equals(entry.Path, shown.Entry.Path));
    if (!stillUnreadable)
    {
        return RecoveryOutcome.StateChanged();
    }
}
```

`ListAsync` throws on cancellation, so map that to `RecoveryOutcome.Cancelled()`. Add one test with a
file that fails to open once: assess, execute `KeepFolders`, expect `StateChanged` and the file still
on disk.

## Info

### IN-06: A partial archive that could not be read at the question is still restored unannounced

**File:** `src/SavegameBunker.Core/Restore/RestoreEngine.cs:178-187`
**Issue:** This is the remainder of WR-06, already named in `05-REVIEW-FIX.md`. The second inspection
reads the manifest after the answer, but `IsComplete == false` there is ignored. `ArchiveIsComplete`
is also null both for a legacy archive and for an unread one, so the UI cannot tell them apart. The
safety copy keeps the earlier saves.
**Fix:** Product decision. Either ask again when the second inspection finds a partial archive, or
report it on `RestoreRestored`. Record the choice for Phase 7.

---

_Reviewed: 2026-12-16T17:49:24Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
