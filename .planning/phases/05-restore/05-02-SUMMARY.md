---
phase: 05-restore
plan: 02
subsystem: restore-journal
tags: [journal, strict-reader, contracts, error-codes, wiki]

requires:
  - phase: 05-restore
    provides: "05-01 JournalCondition and the recovery table that reads the journal"
provides:
  - RestorePlan (write-once journal record, marker constants, derived folder names)
  - RestorePlanJson (strict source-generated serializer and reader, 64 KiB cap)
  - JournalStore (PublishAsync, ListAsync with the lone-tmp and conflict rules, DeleteAsync, CheckTargetAsync) wired as EngineServices.Journals
  - RestoreRequest(CatalogLoad, GameId, StoredArchive, OperationId), RestorePrompt with D-05 data, IRestoreEngine.RestoreAsync with onSwapBegin
  - RestoreRestored.FoundLeftovers, RestoreFailed.RecoveryPending, RestoreOutcome.FailedPendingRecovery, LeftoverFolder, LeftoverKind
  - twelve ErrorCode members with provisional Error_* strings
  - wiki BHV-RESTORE-050 to 053
affects: [05-04 engine, 05-09 recovery facade, 05-10 drill, phase-07 view models]

actuals:
  tokens: 17900
  tasks: 3
  commits: 4
plan_head_before: 0a4be2039fd14e5e1c6a7c98424a9e9ad2ae76ba
plan_head_after: 3c6340f9be0952d4c6c4ede2785f3d80a318762c

tech-stack:
  added: []
  patterns:
    - "Strict JSON reader copied from ManifestJson: Disallow unmapped members, required constructor parameters, size cap read first"
    - "Derived names (target + marker + id) checked by exact equality on read, so a journal cannot point recovery at a lookalike folder"
    - "Listing returns a Readable flag beside the entries, the ArchiveListing shape"

key-files:
  created:
    - src/SavegameBunker.Core/Restore/RestorePlan.cs
    - src/SavegameBunker.Core/Restore/RestorePlanJson.cs
    - src/SavegameBunker.Core/Restore/JournalStore.cs
    - src/SavegameBunker.Core/Restore/LeftoverFolder.cs
    - tests/SavegameBunker.Core.Tests/Restore/JournalStoreTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestorePlanJsonTests.cs
  modified:
    - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
    - src/SavegameBunker.Core/EngineServices.cs
    - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/AppCompositionTests.cs
    - docs/wiki/behaviors/restore-recovery.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "The journal folder reaches Core through the existing AppLocations parameter (Path.Combine(LocalDataRoot, \"journals\")); Create keeps its five parameters"
  - "An I/O error while reading one journal file makes that entry Invalid, not the whole listing unreadable, so KeepFolders can still end the block"
  - "A lone .json.tmp that parses takes part in the Conflicting check like any valid journal"
  - "Parse refuses a target that ends in a separator, because the derived names would sit inside the target"

patterns-established:
  - "Test plans come from JournalSamples.Plan(root, target), paths under a per-test root so they are absolute on every host"

requirements-completed: [RST-06]

coverage:
  - id: D1
    description: "A plan is published as <id>.json (flushed tmp, then move) and reads back equal through the strict reader"
    requirement: "RST-06"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/JournalStoreTests.cs#A_published_plan_is_one_json_file_under_the_local_data_root_and_reads_back_equal"
        status: pass
    human_judgment: false
  - id: D2
    description: "The reader refuses oversized, torn, unknown, missing, relative, mis-named and inconsistent journals; listing deletes nothing"
    requirement: "RST-06"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestorePlanJsonTests.cs (35 tests in the three Journal classes, Windows and Linux leg)"
        status: pass
    human_judgment: false
  - id: D3
    description: "CheckTargetAsync answers OpenJournal, CannotList or None; a lone parseable tmp counts as a journal"
    requirement: "RST-06"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestorePlanJsonTests.cs#JournalListingTests"
        status: pass
    human_judgment: false
  - id: D4
    description: "Contracts and twelve error codes with strings; five outcome cases and the single IRestoreEngine member are unchanged"
    requirement: "RST-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Contracts/OutcomeFactoryTests.cs and tests/SavegameBunker.App.Tests/ResxCoverageTests.cs"
        status: pass
    human_judgment: false

duration: 20min
completed: 2026-12-15
status: complete
---

# Phase 5 Plan 02: Restore journal and contracts Summary

A write-once restore journal with a strict reader, published, listed and deleted through `EngineServices.Journals` under `LocalDataRoot/journals`, plus the final restore request, prompt and outcome types and twelve new error codes.

## What was built

- `RestorePlan` with the three marker constants and an internal `Create` that derives the staging, old and trash names from the target and the restore id.
- `RestorePlanJson`: source-generated strict context, `Serialize`, `Parse(bytes, journalPath)` returning `JournalRead(Plan, Problem)`, `MaxBytes` = 64 KiB checked first.
- `JournalStore`: `PublishAsync` (three counted calls), `DeleteAsync` (one), `ListAsync` (missing folder is readable and empty; a file in the folder's place or a listing error is not readable; a lone `.json.tmp` is parsed by the same reader, Valid or StagingOnly; same-target Valid plans become Conflicting), `CheckTargetAsync` returning `JournalBlock`.
- `IRestoreEngine.cs`: `RestoreRequest(CatalogLoad, GameId, StoredArchive, OperationId)`, `RestorePrompt(Game, Archive, SaveFolder, Target, LiveNewestWriteUtc)`, `Restored(..., foundLeftovers)`, `FailedPendingRecovery`, `RestoreAsync(..., onSwapBegin, ...)`. `LeftoverFolder` and `LeftoverKind` in their own file.
- Twelve `ErrorCode` members (`[ErrorParameters("path")]`) with `Error_<Member>` strings and designer properties.
- Tests: `JournalStoreTests` (3), `RestorePlanJsonTests` (reader, 20 cases) and `JournalListingTests` (listing and `CheckTargetAsync`), one new `AppCompositionTests` fact.
- Wiki: BHV-RESTORE-050 to 053 in `behaviors/restore-recovery.md`, index and log.

## Execution record

Task 1 (tracer): `a6547d8`. The tracer feedback gate has no `blocking-human` gate, so `<verify>` was re-run end to end (build 0 warnings, 8 tests green, lint-wiki 0 errors) and execution expanded. The tracer's reader carries only the checks a round trip needs (size, format, version, times, game id); the strict rows were left to Task 2.
Task 2 (TDD): RED `2fde488` (12 of 35 tests failed on their assertions: relative paths, restore id, derived names, trailing separator, safety archive without a live folder; the other 23 already held), GREEN `685efa9` (35 of 35 on Windows and 35 of 35 through `scripts/test-linux-leg.ps1`; App `AppCompositionTests` 3 of 3).
Task 3: `3c6340f`. Whole solution `dotnet test -c Release`: 0 failed (Core 1011 passed, App 131, Acceptance 369, V1 348; skips are existing platform and pending skips); lint-wiki 0 errors.

RED semantic assessment: the failing tests executed `Assert.True(... is null)` and `AssertRefused` against the tracer's lenient reader; none failed on a build, load or fixture fault. The plan is `type: execute`, so the plan-level `gsd_run check tdd-red-evidence` classifier was not run.

## Deviations from Plan

**1. [Rule 3 - Blocking] Wiki entry BHV-RESTORE-050 landed in the Task 1 commit**
- **Found during:** Task 1, lint-wiki ("Behavior trait BHV-RESTORE-050 is not defined in the wiki").
- **Fix:** the plan puts 050 to 053 into Task 2; 050 moved into Task 1 and 051 to 053 went into the RED commit, because the lint and the project rule ("a behaviour change updates its test and its BHV entry in the same commit") need the entry beside its test.
- **Commits:** a6547d8, 2fde488

**2. [Rule 2 - Missing critical] A target with a trailing separator is refused**
- The plan lists no such row. `Create` joins by concatenation, so such a target would put the derived staging, old and trash names inside the target, where recovery could delete them with it. `Parse` refuses it and a test pins it.
- **Commit:** 685efa9

**3. [Interpretation] A read error on one journal file lists as Invalid, not as an unreadable folder**
- The plan says only "a folder that cannot be listed is Readable = false". A file that cannot be opened is treated as a journal nobody can trust (Invalid), so one unreadable file does not block every restore with no way out; KeepFolders (05-09) can still delete it. A file that has no parseable plan never blocks its target (`CheckTargetAsync` ignores Invalid, as the plan states).

**4. [Scope note] Two test classes in `RestorePlanJsonTests.cs`, and a shared helper**
- The plan names two test files. The listing and `CheckTargetAsync` tests (BHV-RESTORE-052, 053) sit in `JournalListingTests` inside `RestorePlanJsonTests.cs`, and `JournalSamples` (plan builder) sits in `JournalStoreTests.cs`. No third file.

**5. [Scope note] Wiki index description and log**
- The index line and the page description of `restore-recovery.md` now name the journal, and `log.md` has an entry; the plan asked only for the BHV entries.

## Known Stubs

None. The twelve error strings are provisional by plan (D-08); Phase 7 owns the final copy.

## Threat Flags

None. T-05-04 (strict reader), T-05-05 (size cap read before parsing, bounded read of 64 KiB + 1), T-05-33 (lone parseable tmp is a Valid journal) and T-05-34 (`CheckTargetAsync`) are implemented and tested. The plan adds no network, auth or package surface.

## Notes for later plans

- 05-04: call `Journals.CheckTargetAsync(target)` before any mutation (`OpenJournal` -> `RestoreInterrupted`, `CannotList` -> `JournalFolderUnavailable`), build the plan with `RestorePlan.Create(...)` with a `Guid.NewGuid().ToString("N")` id, and publish it after `EnsureBackup` and before the extraction. `TestEngine.Create` must be given a per-test `AppLocations`, because the default `LocalDataRoot` is shared by every Core test.
- 05-09: a `JournalEntry` whose `Path` ends in `.json.tmp` is a Valid journal; delete it through `DeleteAsync(entry.Path)` like any other.
- `RestoreRestored.FoundLeftovers` and `LeftoverFolder` are contracts only here; nothing fills them until 05-04.

## Self-Check: PASSED
