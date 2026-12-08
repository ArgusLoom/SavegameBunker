---
phase: 01-knowledge-capture
plan: 14
subsystem: testing
tags: [acceptance-suite, restore, xunit-v3, od1, od8, od13, od15, od17, od20, archive-limits, wiki]

requires:
  - phase: 01-knowledge-capture
    provides: "01-10 IBackupDriver and V1Driver.Backup; 01-13 backup slice and the overlap entries; 01-03 LayoutGenerator and Capabilities; 01-07 fixtures; 01-01 V1MessageMap"
provides:
  - "IRestoreDriver outcome extended with Subject and Detail, and RestoreFailureCode.ArchiveNotInBackupFolder"
  - "V1Driver.Restore: records every prompt with its answer and maps v1 restore failure texts through a fail-closed rule table"
  - "RestoreContract (BHV-RESTORE-001..041) with RestoreContract_V1: 31 tests pass and 10 skip on V1"
  - "behaviors/restore-swap.md, behaviors/restore-safety-backup.md, behaviors/restore-limits.md"
  - "returns/01-14-returns.md for merger 01-18: RestoreServiceTests set ingested"
affects: [01-16, 01-17, 01-18, 01-20]

actuals:
  tokens: 30000
  tasks: 3
  commits: 3
plan_head_before: 7912fcc2e7f2a1a6e0f6186a73b589430e51de2f
plan_head_after: 88c4e4a6572cb62da24a982ab67016f7b0c10c78

tech-stack:
  added: []
  patterns:
    - "A confirm callback is wrapped so every question is recorded with the state it was asked in and the answer given; Declined is only ever produced by a recorded no"
    - "An archive limit is tested through a restore of a real crafted zip, not through the internal helper: 100,001 empty entries for the count, a central directory that declares sizes and holds no data for the size"
    - "A stale-temp expectation is a disjunction (gone, or reported as a LeftoverFolder warning), which collapses to v1's behaviour on V1 and leaves RST-10 room for v2"
    - "A decision-tagged test asserts the v2 expectation and is skipped on V1 through the Decision trait; a body that cannot be run is still compiled and reviewed"

key-files:
  created:
    - tests/SavegameBunker.Acceptance.V1/RestoreContract_V1.cs
    - docs/wiki/behaviors/restore-swap.md
    - docs/wiki/behaviors/restore-safety-backup.md
    - docs/wiki/behaviors/restore-limits.md
    - .planning/phases/01-knowledge-capture/returns/01-14-returns.md
  modified:
    - tests/SavegameBunker.Acceptance/Driver/IRestoreDriver.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Restore.cs
    - tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs

key-decisions:
  - "RestoreOutcome gained Subject and Detail, and RestoreFailureCode gained ArchiveNotInBackupFolder; v1's verification failure names the archive and the file, and a test must see both without parsing prose"
  - "The archive limits are asserted end to end; the plan's optional pure ExceedsArchiveLimits(long, long) driver member was not added"
  - "A declined restore is the only way to OutcomeKind.Declined, and it always has a recorded no"
  - "RestoreServiceTests line 257 ported exactly as written even though v1 refuses it for provenance; the entry says so and the real safety-backup failure is line 696"
  - "Layout-refusal tests seed a fixture archive instead of backing up in the overlapping layout, so they stay valid under v2 and run on V1; only the two round-trip tests (036, 037) carry OD1"
  - "The two OD17 tests were never run against v1 as tests; a probe with the trait removed showed v1 ends Restored in both cases, which the entries record as the replaced behaviour"

requirements-completed: [KNOW-03, KNOW-04, KNOW-05, KNOW-06, KNOW-08]

coverage:
  - id: D1
    description: "All 37 RestoreServiceTests run through IRestoreDriver on V1Driver as BHV-RESTORE-001..037, with 2 more limit-edge tests (038, 039); every v1 failure text the tests reach maps through the rule table"
    requirement: "KNOW-04"
    verification:
      - kind: test
        ref: "dotnet test tests/SavegameBunker.Acceptance.V1 --filter FullyQualifiedName~RestoreContract_V1: 31 passed, 10 skipped, 0 failed, run three times with the same result; full V1 project 292 passed, 25 skipped, 0 failed"
        status: pass
    human_judgment: false
  - id: D2
    description: "Decision-tagged tests carry the v2 expectation and are skipped on V1: OD13 (002, 005, 025), OD15 (003, 012), OD8 (012), OD20 (002), OD1 (036, 037), OD17 (040, 041); symlink-dependent tests skip through the Capabilities probe"
    requirement: "KNOW-08"
    verification:
      - kind: other
        ref: "restore.trx holds NotExecuted results with decision:OD13,OD20 and decision:OD8,OD15 reasons; grep -c 'Trait(\"Decision\", \"OD13\")' prints 3, OD17 prints 2; scripts/check-test-skips.ps1 prints 'Skip gate: 41 result(s), 31 passed, 10 skipped, 0 failed.'"
        status: pass
    human_judgment: true
    rationale: "No V2 exists, so the bodies of the ten skipped tests have never executed against an engine; each is an untried v2 expectation until Phase 2"
  - id: D3
    description: "All 37 RestoreServiceTests are named in a Ported from line and the class is set ingested; the three restore pages lint clean"
    requirement: "KNOW-06"
    verification:
      - kind: other
        ref: "coverage loop over the 37 keys of scripts/inventory-v1-tests.ps1 against docs/wiki/behaviors/restore-*.md prints no MISSING; lint-wiki.ps1 -AllowUnindexed prints 'Wiki lint: 0 error(s), 80 warning(s).'; scripts/test-scripts.ps1 prints 40 passed, 0 failed"
        status: pass
    human_judgment: false
  - id: D4
    description: "Each Replaced v1 behaviour line (002, 003, 005, 012, 025, 036, 037, 040, 041) states v1 correctly with line citations; the two OD17 entries describe suspected defects that v1 was only probed for"
    requirement: "KNOW-06"
    verification: []
    human_judgment: true
    rationale: "Whether each Replaced v1 behaviour line describes v1 correctly is editorial and no check asserts it"

duration: 20min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 14: Restore slice Summary

**All 37 RestoreServiceTests ported to RestoreContract with v2 expectations for OD1, OD8, OD13, OD15 and OD20, archive limits asserted end to end through crafted zips, and two new OD17 tests for the suspected v1 defects**

## Performance

- **Duration:** about 20 min
- **Completed:** 2026-12-08
- **Tasks:** 3
- **Files modified:** 8 (5 created, 3 modified)

## Accomplishments

- `V1Driver.Restore` runs `RestoreService.Restore` off the calling thread, records every question together with the state it was asked in and the answer, and derives `Restored`, `Declined`, `Cancelled` or `Failed` from the result and the recorded answers. Failure texts map through a rule table of anchored patterns that fail closed and are disjoint.
- `RestoreContract` holds BHV-RESTORE-001 to 041. 001 to 037 are the v1 tests in their v1 order; 038 and 039 hold the edge of the two archive caps (exactly 100,000 entries and 30 GiB declared are not refused as too large, and the question is declined so nothing is extracted); 040 and 041 are the OD17 tests.
- The count cap is exercised with a real archive of 100,001 empty files. The size cap uses a hand-built zip whose central directory declares nine stored files of 0xF0000000 bytes each (33.75 GiB) and holds none of their data, which is what a zip bomb is. Every entry stays below 4 GiB, so no ZIP64 record is needed.
- Layout refusals run on V1: each seeds a copy of `Fixtures/archives/v1/plain.zip` instead of backing up in the layout, and asserts `LayoutOverlap`, no question and a byte-identical tree. Only the two tests whose v1 behaviour was a successful round trip in an overlapping layout (036, 037) are OD1-tagged.
- Three wiki pages map all 41 IDs, with **Replaced v1 behaviour** lines and line citations for each decision-tagged entry. `01-14-returns.md` gives merger 01-18 three index lines, the `ingest | RestoreServiceTests.cs@v1.0.2` log entry, `### RestoreServiceTests — set ingested` (no unmapped rows, because all 37 tests are ported) and invariant links for six invariants.

## Task Commits

1. **Task 1: V1Driver.Restore with prompt recording and the restore rule table** - `aeb1259` (feat)
2. **Task 2: port RestoreServiceTests with decision tags; restore wiki pages** - `9e71baa` (feat)
3. **Task 3: OD17 restore tests and returns for the restore slice** - `88c4e4a` (feat)

**Plan metadata:** committed separately (docs: complete plan)

## Files Created/Modified

- `tests/SavegameBunker.Acceptance/Driver/IRestoreDriver.cs` - `Subject`, `Detail`, `ArchiveNotInBackupFolder` and documented failure codes
- `tests/SavegameBunker.Acceptance.V1/V1Driver.Restore.cs` - v1 mapping with `RestoreRules`
- `tests/SavegameBunker.Acceptance.V1/RestoreContract_V1.cs` - V1 subclass
- `tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs` - 41 tests and their helpers
- `docs/wiki/behaviors/restore-swap.md`, `restore-safety-backup.md`, `restore-limits.md` - entries
- `.planning/phases/01-knowledge-capture/returns/01-14-returns.md` - returns for 01-18

## Decisions Made

- **Subject and Detail on the outcome.** v1's verification failure names the archive and the file inside it. Without a field for each, a test would match v1 prose. Both are optional, so earlier contracts did not change.
- **No `ExceedsArchiveLimits` driver member.** The plan allowed a pure helper observed through the driver. A restore of a crafted archive tests the cap the user meets and needs no extra member; the cost is that the size case builds a zip by hand.
- **`Declined` only through a recorded no.** A restore that changes nothing for any other reason is `Failed` or `Cancelled`, so the three can never be confused in an assertion.
- **Stale-temp expectation is a disjunction.** RST-10 has v2 report leftover folders without touching them, v1 deletes the `-tmp-` sibling. "Gone, or reported as a `LeftoverFolder` warning" holds for both; the `-old-` sibling must survive either way.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 2 - Missing critical functionality] `RestoreOutcome` could not carry what v1's failures name**
- **Found during:** Task 1
- **Issue:** The outcome had no place for the subject of a failure or its cause, so the verification-mismatch test (v1 line 467) could only assert prose.
- **Fix:** Added optional `Subject` and `Detail` to `RestoreOutcome` and documented every `RestoreFailureCode` member.
- **Files modified:** `tests/SavegameBunker.Acceptance/Driver/IRestoreDriver.cs`
- **Commit:** `aeb1259`

**2. [Rule 2 - Missing critical functionality] No failure code for an archive outside the game's folder**
- **Found during:** Task 2
- **Issue:** v1 test 257 restores an archive that lies outside the catalog's archive folder, and v1 refuses it for provenance before any safety backup. No code described that refusal.
- **Fix:** Added `RestoreFailureCode.ArchiveNotInBackupFolder` at the end of the enum; the v1 driver maps the provenance text to it.
- **Files modified:** `tests/SavegameBunker.Acceptance/Driver/IRestoreDriver.cs`, `tests/SavegameBunker.Acceptance.V1/V1Driver.Restore.cs`
- **Commit:** `aeb1259`

### Interpretations

- **v1 test 257 is vacuous.** Its name promises a safety-backup failure, but the archive it restores sits outside the catalog's archive folder, so the safety backup is never tried. It is ported as written (`Failed`, no question, saves untouched) and the entry says so. The real safety-backup failure is v1 line 696 (BHV-RESTORE-026). The provenance rule has no other test in this plan.
- **OD tagging.** OD13 is on the three tests whose v1 expectation depends on the question coming after the safety backup (002, 005, 025); the declined-restore test (006) asserts the end state, which holds in both engines, and carries no tag.
- **OD17 bodies were never run as tests against v1.** A probe with the trait removed showed `Restored` in both cases. The entries record that as the replaced behaviour and call it a suspected defect, because v1 was not investigated beyond the probe.
- **Skips that depend on the machine.** The one symlink-dependent test (004) skips here with `platform: symlink privilege not held`; the DenyAcl tests (023, 026) ran and passed. The other nine skips are all `decision:` skips.
- **`LeftoverFolder` is never produced on V1.** v1 names no leftover folder anywhere, so the v1 driver returns no such warning.
- **Test 019 uses a handle opened with `FileShare.ReadWrite | FileShare.Delete`**, as v1 did, because an ACL deny does not block a rename.

## Auth gates

None.

## Known Stubs

None.

## Threat Flags

None. No new network, auth, file-access or schema surface; the new tests write only inside guarded `TempRoot` folders.

## Next Phase Readiness

- Merger 01-18 reads `returns/01-14-returns.md` for three index lines, the ingest log entry, the `RestoreServiceTests` set-ingested heading and invariant links. The `concepts/archive-naming.md` reference of plan 01-13 is unrelated to this plan.
- `docs/wiki/invariants/restore-ordering.md` still has an empty `verified_by` list; wiring it to the restore tests belongs to the merger or a later plan.
- Plans 01-16, 01-17 and 01-24 are unaffected: this plan touched only restore files.

## Self-Check: PASSED
