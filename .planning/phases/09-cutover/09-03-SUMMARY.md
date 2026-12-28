---
phase: 09-cutover
plan: 03
subsystem: backup
tags: [status, manifest, v1-compatibility, recovery, relocation, acceptance, wiki]

requires:
  - phase: 09-cutover
    provides: the v1-over-v2 fixtures (09-01) and the recognition of a stale manifest in the restore inspector (09-02)
provides:
  - a status check that compares saves only with a list of files that fits its own ZIP (BHV-STATUS-152)
  - tests for recovery, reuse and relocation of a v1 backup with a stale manifest (BHV-RESTORE-160, BHV-BACKUP-359 and 360)
  - the acceptance row of MILESTONE-CONTEXT section 5 case 1 on restore (BHV-RESTORE-161)
  - no commit of the v2 branch named in a tracked document outside .planning
affects: [09-13 (owner checkpoint and 09-UAT.md, history decision)]

actuals:
  tokens: 48975
  basis: touched
  tasks: 3
  commits: 5
commits: 5
plan_head_before: c9dd40ed551d6674621c8a01205d5196694747cb
plan_head_after: 9b87c685791db9af124edebbc020f0a0c4ce9fc6

tech-stack:
  added: []
  patterns:
    - "The restore inspector's entry reading and v1 recognition are shared with the status read through RestoreArchiveInspector.ListMismatch"

key-files:
  modified:
    - src/SavegameBunker.Core/Backup/ArchiveStore.cs
    - src/SavegameBunker.Core/Backup/StatusEngine.cs
    - src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs
    - tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ReuseTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveRelocatorTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryBehaviorTests.cs
    - tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs
    - tests/SavegameBunker.Acceptance/Fixtures/README.md
    - SPEC.md
    - docs/DECISIONS.md
    - docs/wiki/

key-decisions:
  - "The status reads a manifest only when it fits its ZIP (names, spelling, count, lengths, folder entries) and the archive is not recognised as a v1 backup with a stale list; otherwise it counts as a manifest that cannot be read (D-04)"
  - "A branch-only hash in wiki sources is replaced by the plan summary or review document that records the same work (D-08); 18b69dd became 05-REVIEWS.md"

requirements-completed: [REL-03, REL-04]

coverage:
  - id: D1
    description: "The status never reads backed up because of a list that does not fit its archive; an older fitting archive may answer"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs#Behavior=BHV-STATUS-152 (8 passed)"
        status: pass
    human_judgment: false
  - id: D2
    description: "An interrupted restore of such a backup is finished by recovery; a changed staging folder is refused and the old saves can be put back"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreRecoveryBehaviorTests.cs#Behavior=BHV-RESTORE-160 (2 passed)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Such an archive is never reused, and a change of the backup folder leaves it in the old folder and names it"
    requirement: REL-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests#Behavior=BHV-BACKUP-359 (2 passed), BHV-BACKUP-360 (1 passed)"
        status: pass
    human_judgment: false
  - id: D4
    description: "A newest backup with a matching manifest and a corrupt payload is never the safety copy, on backup and on restore, on both drivers"
    requirement: REL-03
    verification:
      - kind: e2e
        ref: "tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs#Behavior=BHV-RESTORE-161 (V1 1 passed, V2 1 passed)"
        status: pass
    human_judgment: false
  - id: D5
    description: "No tracked document outside .planning names a commit that exists only on dev/refactoring"
    requirement: REL-04
    verification:
      - kind: other
        ref: "Task 3 verify command of 09-03-PLAN.md (count 0, wiki lint 0 errors)"
        status: pass
    human_judgment: false

duration: 14min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 03: what surrounds D-04, the section 5 case on restore, and the branch hashes Summary

**The status now passes over a backup whose list of files does not fit it, so saves that no archive holds no longer read "backed up"; recovery, reuse, relocation and the corrupt-payload case each have a test.**

## Performance

- **Duration:** about 14 min
- **Completed:** 2026-12-28T20:44:00Z
- **Tasks:** 3
- **Files:** 25

## Accomplishments

- `ArchiveStore.ReadFittingManifestAsync` opens the archive once and reads the central directory and the manifest entry, no payload entry. `FindBaselineAsync` and `FindOlderMatchAsync` use it. `ReadManifestAsync`, reuse and the skipped count are unchanged.
- The recognition of 09-02 is one method, used by the inspection and by `RestoreArchiveInspector.ListMismatch`.
- **The recovery did not need to change.** It inspects the journal's archive again and gets the same verdict.
- Relocation needed no change: the copy of a stale archive fails verification (`VerificationFailed`, cause `ArchiveCorrupt`).
- 18 branch-only hash occurrences in 11 files replaced; hashes of commits on `main` and CI run numbers stay.

## Task Commits

1. **Task 1: D-04 in recovery, status, reuse and relocation** - `b4519d6` (test, red), `e6a3458` (fix), `c2650b6` (test)
2. **Task 2: the section 5 case on restore** - `4b674b7` (test)
3. **Task 3: no branch-only hash** - `9b87c68` (docs)

## Red run and mutation

- Status tests before the change: 6 of 8 failed. Quoted: `Expected: NotFullyChecked` / `Actual: UpToDate` (also `Expected: Changed` / `Actual: UpToDate` for the older-match search). The two green rows pin what must stay.
- `gsd_run check tdd-red-evidence` was not run: it has no adapter for `dotnet test` output. The RED entry rests on the assertion messages.
- Recovery, reuse and relocation tests passed on their first run, as the plan expected (no production change).
- BHV-RESTORE-161 with the payload check of `BackupEngine.TryReuseAsync` disabled: `Assert.Equal() Failure: Values differ`, `Expected: Created`, `Actual: Reused` (backup half). With the two backup assertions also switched off, the restore half failed on `Assert.False(SamePath(newest, safety))`: `Expected: False`, `Actual: True`. Both edits were reverted; `BackupEngine.cs` has no change in any commit.

## Verification

- Task 1 verify command: build 0 warnings, 0 errors; the five named classes 160 passed; each new id run alone and green. Its first lint run reported 3 errors (ids not yet in the wiki); after the wiki entries, 0 errors.
- Task 2 verify command: V2 `RestoreContract` 42 passed, 1 skipped; V1 33 passed, 10 skipped; BHV-RESTORE-161 in contract and wiki page; lint 0 errors.
- Task 3 verify command: exit 0, count 0, lint 0 errors. A wider scan of all tracked files outside `.planning` also found none. `git tag --points-at HEAD` printed nothing.
- Whole Core tests: 1557 passed, 22 skipped, 0 failed. Whole V2 acceptance suite: 423 passed, 6 skipped, 0 failed.
- Not run: the App tests (no App file changed), the whole V1 suite (only `RestoreContract`), and the Linux leg.
- `ArchiveVerifier.cs`, `BackupEngine.cs`, `RestoreRecovery.cs` and `legacy/` have no diff over this plan.

## Deviations from Plan

**1. Task 1 is three commits, not one**
- The red status tests, the fix, and the other tests with SPEC.md. The fix commit is `fix(09-03)` because it corrects a defect.

**2. [Rule 2] Two status cases beyond the behaviour list**
- A row for `unchanged-empty-folder.zip` and a test that the older-match search passes over a stale list (`FindOlderMatchAsync` had no case of its own).

**Total deviations:** 2. No scope change.

## Open points for the owner (09-13)

- An unchanged v1 backup that only lost its empty folders is also passed over: the status reads "not fully checked" although nothing changed, and a change of the backup folder leaves it in the old folder. The plan's rule asks for this; SPEC.md words it as the general case.
- The status cannot see a changed save of the same length whose time is older than the list (BHV-STATUS-152).
- The row and the relocation report for such an archive were not looked at in the running app. No view, dialog or text was added.

## Next Phase Readiness

- The history options of D-02 no longer affect wiki lint.

## Self-Check: PASSED

- `b4519d6`, `e6a3458`, `c2650b6`, `4b674b7` and `9b87c68` are ancestors of HEAD.
- The five new ids each have a test and a wiki entry.
