---
phase: 01-knowledge-capture
plan: 20
subsystem: acceptance-suite
tags: [robustness, hostile-input, v1-driver, message-mapping, KNOW-05]

requires:
  - phase: 01-knowledge-capture
    provides: "driver slices and rule tables (01-02, 01-08 to 01-15), fixture corpus (01-07), view-model triage and its DeleteArchive gap (01-16), unmapped list with ServiceContractTests pending (01-18)"
provides:
  - "RobustnessContract (BHV-ROBUST-001 to 020) and RobustnessContract_V1: 55 V1 results, all passing"
  - "concepts/v1-driver-mapping.md: 67 service rows and 8 bulk rows, each reviewed against v1.0.2"
  - "behaviors/robustness.md and returns/01-20-returns.md (ServiceContractTests set ingested)"
affects: [01-21, 02-engine]

actuals:
  tokens: 19000
  tasks: 2
  commits: 2
plan_head_before: 62bbd862238927eb92dd91728b48154813b30066
plan_head_after: 4ba7b6914ed2a69286b74db00a63616e37c1d16d

tech-stack:
  added: []
  patterns:
    - "A hostile-input test snapshots everything below the TempRoot except the save and backup folders (files by size and write time, folders by name) and compares it after the call"
    - "A rule-hit log inside the matching engine, used once and not kept, tells which rule each contract test reaches"

key-files:
  created:
    - tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs
    - tests/SavegameBunker.Acceptance.V1/RobustnessContract_V1.cs
    - docs/wiki/behaviors/robustness.md
    - docs/wiki/concepts/v1-driver-mapping.md
    - .planning/phases/01-knowledge-capture/returns/01-20-returns.md
  modified:
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Status.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Backup.cs

key-decisions:
  - "A game id that is absent from the catalog is not tested: the neutral outcome types have no code for it and v1 services never receive an id, so the v1 driver keeps throwing for it as a set-up error"
  - "The three OD1 backup failure texts stay unmapped (fail closed): a rule would choose between LayoutOverlap and SaveFolderEmpty, which no v1 test pins, and every test with such a layout is skipped on V1"
  - "Hostile-names and duplicate-name archives are asserted as 'Failed or Restored, never an entry named by a hostile name, saves unchanged on failure', not as v1's exact code, so the same test holds for a v2 that sanitises names"

requirements-completed: [KNOW-05, KNOW-04, KNOW-06, KNOW-07]

coverage:
  - id: D1
    description: "Every slice's driver operations return an outcome on hostile input and nothing outside the save and backup folders changes"
    requirement: "KNOW-04"
    verification:
      - kind: other
        ref: "dotnet test tests/SavegameBunker.Acceptance.V1 --filter RobustnessContract_V1: 55 passed, 0 skipped; check-test-skips.ps1: Skip gate: 55 result(s), 55 passed"
        status: pass
    human_judgment: false
  - id: D2
    description: "The hostile-names archive is restored only through the driver into a TempRoot and creates no reserved, drive-relative, parent-relative or stream entry"
    requirement: "KNOW-04"
    verification:
      - kind: other
        ref: "RobustnessContract_V1.Restoring_the_hostile_names_archive_creates_no_device_drive_relative_parent_relative_or_stream_entry passed; v1 ended Failed/ArchiveUnreadable with its staging folder removed"
        status: pass
    human_judgment: true
    rationale: "Whether 'the same test holds for v2' depends on a v2 that does not exist yet"
  - id: D3
    description: "Every message-producing line of the v1 services has a reviewed row; every rule Source line was read at v1.0.2"
    requirement: "KNOW-05"
    verification:
      - kind: other
        ref: "grep -cE '^[|] .?src/SavegameBunker/Services/' docs/wiki/concepts/v1-driver-mapping.md gives 67; all 38 cited rule lines printed from git show v1.0.2 and read; full V1 suite 347 passed, 25 skipped (decision), 0 failed; grep -c 'IgnoreCase|OrdinalIgnoreCase|.Contains(' V1MessageMap.cs gives 0"
        status: pass
    human_judgment: true
    rationale: "Whether each row's meaning is right was judged by reading the v1 line; the test run only shows the rules match what v1 produced in 107 cases"
  - id: D4
    description: "ServiceContractTests is fully accounted for and its returns set ingests it"
    requirement: "KNOW-06"
    verification:
      - kind: other
        ref: "coverage loop over the three test methods reports 0 MISSING (two Ported from lines, one impl-detail row); lint-wiki.ps1 -AllowUnindexed: Wiki lint: 0 error(s), 37 warning(s)"
        status: pass
    human_judgment: false

duration: not captured (start time was not recorded in a persistent variable)
completed: 2026-12-09
status: complete
---

# Phase 1 Plan 20: Robustness and the V1 driver mapping review Summary

**Twenty hostile-input behaviours run across all six slices and the crafted archives without a throw or a stray write, and every message rule of the V1 driver was checked against the v1 services line by line.**

## Accomplishments

- Task 1 (`1de1848`): `RobustnessContract` holds hostile strings (paths and ids), not-a-catalog files and the malformed fixture (bytes unchanged), a folder where a catalog belongs, hostile ids in a catalog, unusable save templates for backup, status, scan and restore, a backup folder that is a file, a failed backup followed by a working one (ported from `ServiceContractTests`), `DeleteArchive` (new tests: removes exactly that file, missing and blank fail, a locked archive fails and stays), a missing archive, `hostile-names.zip`, and duplicate-name, `case-pair.zip` and `empty.zip` restores. All run on a fresh `TestWorld`; the archives are only extracted by the driver's restore.
- Task 2 (`4ba7b69`): the mapping page, the returns file, and two driver citation fixes.
- Carried items: `DeleteArchive` is now held by BHV-ROBUST-012 and 013 with no Ported from line for the picker tests. `ServiceContractTests` is ingested. The duplicate-entry question from 01-19 is answered below.

## Observed v1 behaviour (src/ not changed)

- `hostile-names.zip`: v1 restore fails with `ArchiveUnreadable` ("The file '...\a' already exists"). `a.` and `a ` both become `a` on NTFS, so extraction stops, the staging folder is removed and the saves are unchanged. The test does not assert the code, only the guarantees.
- Duplicate entry names: commit 030053d says verification tolerates them, but `BackupService.cs#L689@v1.0.2` still builds a case-insensitive dictionary that throws on one, and the `catch` clauses around it do not catch `ArgumentException`. It is only reached after `ZipFile.ExtractToDirectory(..., overwriteFiles: false)` succeeded, which a duplicate (exact, or `case-pair.zip`) prevents with "already exists", so the driver sees `Failed/ArchiveUnreadable` and no exception. Recorded on `robustness.md`; no test pins the dictionary.
- `empty.zip`: v1 ends `Failed/SwapFailed` (nothing was extracted to move into place) after putting the old folder back; saves unchanged.
- A backup folder that is a file: `ListArchivesAsync` reports it readable and empty, so the test asserts only that no archive is listed and the folder is not reachable.

## Deviations from Plan

**1. [Rule 4 - decision recorded, not taken] Unknown game ids are not tested**
- **Found during:** Task 1
- **Issue:** the truth asks that "unknown game ids in a valid catalog" return an outcome. `BackupFailureCode` and `RestoreFailureCode` have no code for it, the plan does not list the driver interfaces as modified, and v1 services take a `Game`, never an id, so v1 has nothing to port. `V1Driver.LoadGameAsync` throws on it by design.
- **Fix:** none. Adding a code would extend the neutral vocabulary that Phase 2's V2Driver must implement. Recorded on `robustness.md`. Phase 2 should decide whether an absent id is an outcome and, if so, add a code to both enums and a test.
- **Files modified:** none

**2. [Rule 3 - Blocking] `V1Driver.Status.cs` was edited although the plan lists four rule tables**
- **Found during:** Task 2
- **Issue:** the bulk-sentence rule table (outside the services) is a fifth table, and its rules carried `BulkRunRules.cs@v1.0.2` with no line.
- **Fix:** `Rule` takes the line anchor; eight rules now cite `#L69` to `#L102`. `V1Driver.Backup.cs`: the left-out note cites `#L350-L351`.
- **Files modified:** V1Driver.Status.cs, V1Driver.Backup.cs
- **Commit:** `4ba7b69`

**3. [Rule 1 - Bug in own test] `Readable` assertion removed**
- **Found during:** Task 1 (first run)
- **Issue:** v1 lists a file-as-backup-folder as readable and empty; my first assertion expected not readable.
- **Fix:** assert the folder is not reachable and no archive is listed.
- **Commit:** `1de1848`

**Total deviations:** 3 (1 decision recorded, 1 blocking, 1 own-test fix). **Impact:** the unknown-id truth is not met by design; everything else as planned.

## Findings of the mapping review

- No rule had a wrong Source line; two citation faults fixed. 107 messages matched exactly one rule each in a full run (temporary log, removed afterwards).
- Rules no V1 contract test reaches: `VerificationFailed`, `RenameLimitReached`, the three `WriteFailed` lines, `SafetyBackupIncomplete` (OD13/OD20 tests are skipped on V1), the left-out note regex.
- Three OD1 backup texts have no rule on purpose. Two patterns with free text (not-absolute versus not-usable path, the catalog fatal texts) can match twice on adversarial input; the driver then throws, never mis-maps.
- `str_backup_nothingReadable` is the one sentence whose wording the driver copies rather than builds from `Strings`; a change makes the rule stop matching, which throws.

## Known Stubs

None.

## Threat Flags

None. T-01-39: the hostile archive runs only through the driver into a TempRoot and the tests assert no stray entry and no outside change. T-01-40: every message site is reviewed; the grep gate gives 0.

## Self-Check: PASSED

- Created files exist: RobustnessContract.cs, RobustnessContract_V1.cs, robustness.md, v1-driver-mapping.md, returns/01-20-returns.md.
- Commits `1de1848` and `4ba7b69` are ancestors of HEAD.
- `dotnet build tests/SavegameBunker.Acceptance.V1 -c Release -warnaserror`: 0 warnings, 0 errors. V1 suite 347 passed, 25 skipped, 0 failed; Skip gate clean; neutral project 51 passed, 3 skipped (not this plan's). Lint 0 errors.
