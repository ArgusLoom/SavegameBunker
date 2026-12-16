---
phase: 05-restore
fixed_at: 2026-12-16T17:10:29Z
review_path: .planning/phases/05-restore/05-REVIEW.md
iteration: 1
findings_in_scope: 10
fixed: 10
skipped: 0
status: all_fixed
---

# Phase 5: Code Review Fix Report

**Source review:** `.planning/phases/05-restore/05-REVIEW.md`
**Iteration:** 1
**Branch:** `dev/refactoring`, `bf3b4fd..5021d6a`, not pushed

**Summary:**
- Findings in scope: 10 (CR-01, CR-02, WR-01 to WR-08)
- Fixed: 10
- Skipped: 0
- Out of scope: IN-01 to IN-05

"Requires human verification" marks a logic or state-handling change, or removed code: tests pass, but
the owner should confirm the intent.

## Fixed Issues

### CR-01: A top-level `.savegamebunker` entry in the save folder is deleted with no copy

**Status:** fixed: requires human verification
**Commit:** 7f1e598
**Applied fix:** `AsideCoverageCheck` answers `NotChecked` when the walk left an entry out, so the old
folder stays and is named. Running restore and startup recovery share the check.

### CR-02: A journal that cannot be read is treated as untrustworthy (T-05-33)

**Status:** fixed: requires human verification
**Commit:** 8f89d48
**Applied fix:** `JournalEntry.Unreadable` keeps "not read" apart from "read and refused". An unread
file, tmp or not, is `Invalid` and never `StagingOnly`, so recovery only prompts (`KeepFolders`).
`CheckTargetAsync` answers `CannotList`, so a locked published journal blocks a new restore. A test
covers an unreadable lone tmp through scan, assess and execute.
**Not done:** the bounded retry the review suggested. A transient lock now refuses the restore, and
pressing Restore again clears it.
**Consequence:** one permanently unreadable journal blocks restores of every game until the user
chooses KeepFolders for it. There is no recovery UI before Phase 7.

### WR-01: Error codes after a swap failure state things that did not happen

**Status:** fixed: requires human verification
**Commit:** 91e7e60
**Applied fix:** whatever is left for recovery returns `SwapFailed`, keeping the detail. `SaveFolderInUse`
and `SavesChangedDuringRestore` remain only where their claim holds. The two strings no longer say that
recovery options exist or that earlier saves were put back. The case where a folder appeared before
anything moved keeps `SavesChangedDuringRestore`; the neutral text is now true for it.

### WR-02: Links inside the save folder are removed by a restore and nothing says so

**Status:** fixed: requires human verification
**Commit:** de49789
**Applied fix:** the walk reports `SkippedLinks`, and such a folder is not covered, so the old folder is
kept with the link in it and named. This is the conservative, reversible choice: nothing is deleted.
`SPEC.md` states it under the v2 restore block.
**Product point for the owner:** the restored folder still does not get the link back. The user has to
move it from the old folder by hand, and Phase 7 wording should say so.

### WR-03: A journals folder that cannot be observed reads as "no journals"

**Status:** fixed: requires human verification
**Commit:** 0fafe06
**Applied fix:** `File.GetAttributes` replaces `Directory.Exists`; only not-found is empty. The test uses
a deny ACE and skips off Windows.

### WR-04: A cancel whose cleanup fails returns plain `Cancelled`

**Status:** fixed: requires human verification
**Commit:** 4138ee8
**Applied fix:** `RestoreCancelled.RecoveryPending` is true when the cleanup failed. The UI does not show
it yet (Phase 7).

### WR-05: The prompt carries the caller's archive record

**Status:** fixed
**Commit:** fecdf46
**Applied fix:** `RestorePrompt.Archive` is the record the listing read from disk.

### WR-06: A renamed partial archive is restored as a complete one

**Status:** fixed
**Commit:** 8ea3b22
**Applied fix:** `RestorePrompt.ArchiveIsComplete` comes from the manifest. No restore is refused or
changed, so no promise in `SPEC.md` changes; the warning itself is Phase 7 wording.
**Remaining gap:** the value is null for a legacy archive and for one that could not be read at the
question. A partial archive that becomes readable only after the answer is restored without a warning.
Closing that would need a second question or a refusal, which is a product decision and was not made.

### WR-07: `RestoreRecovery` keeps per-call state on a shared object

**Status:** fixed: requires human verification
**Commit:** 41df617
**Applied fix:** committed flag and leftover path moved into a per-call object.

### WR-08: `IsCancelled` checks on results that are never cancelled

**Status:** fixed: requires human verification (code removed)
**Commit:** 5021d6a
**Applied fix:** both checks removed. Neither verifier constructs a cancelled result.

## Test-first record

- Failing run observed before the fix: CR-01, WR-01, WR-02, WR-03, WR-05, WR-07.
- CR-02: the only red run was a compile error (`Unreadable` did not exist yet).
- WR-04, WR-06: the tests use new members and were not run before the fix.
- WR-08: removal of unreachable code, no new test.

## Verification

Per-fix runs happened in an isolated worktree, since removed. The final gates below ran in the main
checkout at `5021d6a`.

| Gate | Result |
|------|--------|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| `dotnet test SavegameBunker.sln -c Release` | 0 failed: Core 1354 passed / 20 skipped, V2 acceptance 417 / 6, V1 acceptance 348 / 25, App 131 / 8 |
| `scripts/test-linux-leg.ps1` (Docker 29.10.2) | 1684 passed, 113 skipped, 0 failed; V2 progress 315 of 357 |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |

The crash sweeps and the pinned call sequence passed unchanged. No file under
`tests/SavegameBunker.Acceptance` was touched.

---

_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
