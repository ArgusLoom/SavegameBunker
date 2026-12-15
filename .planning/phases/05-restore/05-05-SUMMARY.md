---
phase: 05-restore
plan: 05
subsystem: restore-inspection
tags: [restore, inspector, legacy-archive, crc32, limits, untrusted-input, wiki]

requires:
  - phase: 05-restore
    provides: "05-04 RestoreEngine, ExtractionVerifier and the RestoreWorld test world; 05-03 the bounded extractor; 05-02 the journal"
provides:
  - RestoreArchiveInspector (limits, names, duplicates, file/folder clash, membership, empty, game identity; definitive versus inconclusive verdict)
  - ExtractionVerifier.VerifyLegacyAsync (CRC-32 and length of each extracted file against the central directory)
  - Crc32 (table-driven IEEE CRC-32, no package)
  - Legacy archives (v1, hand-renamed) restored through the same order as v2
  - wiki BHV-RESTORE-080 to 088
affects: [05-06 failure mapping, 05-07 target checks, 05-09 recovery facade, 05-11 RST-03 trace, phase-07 view models]

actuals:
  tokens: 24000
  tasks: 3
  commits: 3
plan_head_before: 7d43263b6cf1b2d1b1e25f1b92d069eba72b5462
plan_head_after: 9b27014d0f6cc0408d4654085c39cc43ed10b913

tech-stack:
  added: []
  patterns:
    - "One inspection reads only the central directory and the manifest entry; a refusal is definitive, a read failure is inconclusive and is re-checked after the safety copy"
    - "A legacy archive is verified by the CRC-32 of the extracted file against the central directory, never by hashing the entry stream"
    - "Declared limits are checked before any name, counting stops at the first entry past a cap, and the size sum is tested as length > Max - sum so it cannot wrap"

key-files:
  created:
    - src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs
    - src/SavegameBunker.Core/Restore/Crc32.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreArchiveInspectorTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreLegacyArchiveTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/Crc32Tests.cs
  modified:
    - src/SavegameBunker.Core/Restore/RestoreEngine.cs
    - src/SavegameBunker.Core/Restore/ExtractionVerifier.cs
    - src/SavegameBunker.Core/Backup/ArchiveVerifier.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreEngineTests.cs
    - tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj
    - docs/wiki/behaviors/restore-limits.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "The inspector is the one place that reads an archive before the question; the engine's manifest read, game-identity check and reserved-area check moved into it"
  - "A refusal of a name is the error ArchiveEntryPath.Validate reports (the ArchiveEntry* codes, with the entry name as argument), not a rewrapped ArchiveCorrupt, so the declared parameter list of each code stays true"
  - "ExtractionVerifier takes the file seam and the clock in its constructor, because the legacy check reopens the archive through ArchiveOpener"
  - "The empty check runs before the manifest is read, so an archive holding only the reserved .savegamebunker/ folder is ArchiveEmpty and not ArchiveManifestInvalid"

patterns-established:
  - "Crafted-ZIP rows build the central directory by hand (including ZIP64 extra fields) when ZipArchive cannot write the lie"

requirements-completed: [RST-03]

coverage:
  - id: D1
    description: "A legacy v1 archive is inspected, asked about, extracted, verified by CRC-32 and swapped in, leaving no sibling and no journal"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLegacyArchiveTests.cs#A_v1_archive_is_inspected_asked_about_extracted_verified_and_swapped_in_and_leaves_nothing_behind"
        status: pass
    human_judgment: false
  - id: D2
    description: "The declared limits (100,000 files, 100,000 folders, 32 GiB) are checked first with exact edges, the manifest is not counted, and the sum cannot overflow"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreArchiveInspectorTests.cs (BHV-RESTORE-081 three rows, BHV-RESTORE-087 first three rows)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Refused names, a raw backslash, Windows-comparer duplicates, a file/folder clash, a wrong membership, an unsupported manifest version, an empty archive and another game's archive are refused before the question with nothing created"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreArchiveInspectorTests.cs (BHV-RESTORE-082, 083, 087, 088)"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLegacyArchiveTests.cs#A_refused_archive_fails_before_the_question_and_leaves_the_folders_the_journals_and_the_saves_as_they_were"
        status: pass
    human_judgment: false
  - id: D4
    description: "A read failure (lock) is inconclusive, a missing, zero-byte, text or truncated archive is definitive"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreArchiveInspectorTests.cs (BHV-RESTORE-084; the lock row skips with platform: file-lock off Windows)"
        status: pass
    human_judgment: false
  - id: D5
    description: "One flipped payload byte of a stored legacy entry is caught by the CRC-32 comparison after extraction, with staging removed, live untouched and the journal deleted"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreLegacyArchiveTests.cs#A_stored_entry_with_one_flipped_payload_byte_fails_the_crc_check_after_extraction_and_nothing_is_swapped"
        status: pass
    human_judgment: false

duration: 90min
completed: 2026-12-15
status: complete
---

# Phase 5 Plan 05: The archive inspection and legacy archives Summary

Every archive the user can pick is now either restored and verified or refused with nothing written: `RestoreArchiveInspector` reads the central directory and the manifest entry before the question, and a legacy archive (v1, hand-renamed) goes through the same order with a CRC-32 check of the staging tree.

## What was built

- `RestoreArchiveInspector`: limits first (`MaxEntries` and `MaxFolderEntries` of 100,000, `MaxTotalBytes` of 32 GiB; the manifest folder is not counted; the sum is tested as `length > Max - sum`; counting stops at the first entry past a cap), then the raw-backslash rule, `ArchiveEntryPath.Validate`, the `WindowsPathComparer` duplicate set, the file/folder clash (files only, so `sub/` beside `sub/file.dat` stays usable), the empty check, the manifest, its game id, the reserved-area refusal and `ArchiveVerifier.CheckMembership`. The verdict is `Usable`, `Refused` (definitive) or `Inconclusive` (lock, access denied, offline cloud file).
- `RestoreEngine`: step 5 is one `InspectAsync`; a refusal stops before the question; an inconclusive verdict asks the question and inspects again after the safety copy and before the journal, where anything but `Usable` is `Failed` with no journal. Extraction plan and payload size now come from the inspection. Step 13 picks `VerifyAsync` (v2) or `VerifyLegacyAsync`.
- `ExtractionVerifier.VerifyLegacyAsync`: reads only the central directory, requires the same set of files and every folder entry, and compares the CRC-32 and length of each extracted file with `ZipArchiveEntry.Crc32` and `Length`. The first mismatch is `VerificationFailed` with the entry in ZIP form in the detail.
- `Crc32` (polynomial `0xEDB88320`, check value `0xCBF43926`), `ArchiveVerifier.CheckMembership` now `internal`.
- 40 new Core tests (Crc32 3, inspector 27, legacy 10) and wiki BHV-RESTORE-080 to 088.

## Execution record

Task 1 (tracer): `6a7bafe`. No `blocking-human` gate, so `<verify>` was re-run end to end (solution build 0 warnings, 68 tests in the filter green) and execution expanded.
Task 2: `0fd9c70` (27 of 27 on Windows; Linux leg 26 passed, 1 platform skip for the lock row).
Task 3: `9b27014` (10 of 10 on Windows).
Whole solution `dotnet test -c Release -warnaserror`: 0 failed (Core 1108 passed, App 131, Acceptance 369, V1 348). Unfiltered `scripts/test-linux-leg.ps1`: 0 failed (Core 1074 passed, 49 skipped; 1400 passed and 146 skipped over all projects). lint-wiki 0 errors. The plan touches no permission bits, read-only flags or deletes beyond what 05-04 already tested, so the non-root container run was not repeated.

RED evidence for Task 2: the rows were written first against the inspector with only the Task 1 checks; 10 of 26 failed (empty, duplicates, backslash, clash, folder cap, file cap, declared size, ZIP64 overflow, one name). The overflow row's code is not asserted beyond "ArchiveTooLarge or ArchiveCorrupt", as the plan allows.

Mutation check, reverted: disabling the CRC-32 comparison in `VerifyLegacyAsync` fails exactly the stored flipped-byte row, so a passing run proves the CRC check and not the deflate decoder.

## Deviations from Plan

**1. [Process] Tasks 2 and 3 were not committed RED then GREEN**
- Both are `tdd="true"` in a `type: execute` plan. The Task 2 rows were run RED locally (see above) but share one commit with the implementation, because the wiki lint requires each trait's entry and a passing test beside it in the same commit. The Task 3 rows passed on their first run (the engine from Task 1 already did the work); the CRC guard was shown by mutation instead.

**2. [Rule 3 - Blocking] Wiki entries landed with the first test that uses their id**
- The plan puts all of BHV-RESTORE-080 to 088 in Task 3; the lint refuses a trait without an entry, so 080 and 086 went in with Task 1, 081 to 084, 087 and 088 with Task 2 and 085 with Task 3. Same as 05-02 and 05-04.

**3. [Interpretation] The empty check runs before the manifest is read**
- The plan lists it last. An archive that holds only a `.savegamebunker/` folder entry would otherwise fail the manifest read as `ArchiveManifestInvalid`, and the plan's row says `ArchiveEmpty`. An archive of only a manifest and no entries is also `ArchiveEmpty` now, a refusal either way.

**4. [Interpretation] A refused name returns `ArchiveEntryPath.Validate`'s own error**
- The plan says every refusal carries the archive path as its argument. The `ArchiveEntry*` codes declare the entry name as their parameter, so rewrapping them would break that contract; the tests assert the code, the unchanged folders and no created file. All other refusals carry the archive path and name the entry in `Detail`.

**5. [Rule 2 - Missing critical] Reserved-folder entries are capped at 16**
- Entries under `.savegamebunker/` are not counted as save files, so a flood of them would escape every cap. More than 16 is `ArchiveTooLarge`. The app writes one manifest.

**6. [Rule 2 - Missing critical] Manifest paths are validated when the plan is built**
- The old engine code dereferenced `ArchiveEntryPath.Validate(...).Value!` on manifest paths. The inspector validates each and refuses a bad one as `ArchiveManifestInvalid` instead of risking a null reference.

**7. [Interpretation] `ExtractionVerifier`'s constructor gained the file seam and the clock**
- `VerifyLegacyAsync` reopens the archive through `ArchiveOpener`. The one test that constructs the verifier (`RestoreEngineTests`) was updated; 05-09 builds it the same way.

**8. [Interpretation] A v2 archive with a `.savegamebunker/` folder entry beside its manifest is refused**
- `CheckMembership` (shared with the backup verifier) reports the folder as one the manifest does not list. The backup never writes such an entry, so nothing the app made is refused.

## Known Stubs

None.

## Threat Flags

None. T-05-13 (every name validated before the question), T-05-14 (limits from the central directory first), T-05-15 (CRC-32 of each extracted file against the central directory), T-05-41 (overflow-free sum, negative length is `ArchiveCorrupt`), T-05-42 (folder cap) and T-05-43 (game identity in the inspector) are implemented and tested. T-05-SC: no package added.

## Notes for later plans

- 05-06: the swap-failure placeholder of 05-04 is untouched; the inspector's verdicts are the only new failure source before the journal.
- 05-09: `ExtractionVerifier.VerifyLegacyAsync(stagingRoot, archivePath, ct)` is read-only and can serve the FinishRestore re-check of a legacy staging folder.
- 05-11: the "supported version" clause of RST-03 is traced by `A_manifest_with_an_unsupported_format_version_is_ArchiveManifestInvalid_before_the_question` (BHV-RESTORE-083).
- Review round 1 deferral stays open (owner assumption for 05-11): backups have no matching cap.
- The Windows-only lock row ran locally only; it runs on windows-latest with the next push.

## Self-Check: PASSED
