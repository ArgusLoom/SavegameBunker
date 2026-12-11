---
phase: 04-backup-and-status
plan: 02
subsystem: backup-status
tags: [manifest, system-text-json, source-generator, fail-closed, error-codes, engine-contracts, wiki]

requires:
  - phase: 02-core-contracts
    provides: Snapshot, ArchiveEntryPath, WindowsPathComparer, EnsureBackupResult union, ErrorCode and ResxCoverageTests
  - phase: 04-backup-and-status
    provides: Diff.Compare and DiffOptions.ContentExact (plan 04-01)
provides:
  - Manifest, ManifestFile and ManifestJson (strict fail-closed parser, deterministic UTF-8 writer, 64 MiB cap)
  - EnsureBackupRequest and IBackupEngine.EnsureBackupAsync(request, progress, ct)
  - NothingToProtectReason, BackupNote and notes on Created, Reused, Partial and NothingToProtect; unreadable paths on Failed
  - eleven ErrorCode members with Error_ placeholder texts
  - wiki pages concepts/archive-manifest.md and behaviors/backup-engine.md (BHV-BACKUP-201 to 208)
affects: [04-03 walker, 04-04 store, 04-05 writer and verifier, 04-06 BackupEngine, 04-07 reuse, 04-08 StatusEngine, phase-05 restore, phase-07 wording]

actuals:
  tokens: 15984
  tasks: 3
  commits: 6
plan_head_before: b7447dccdf0c381c69bb73ffa562e37f2196235d
plan_head_after: 1b3f539ae2e304d5216b2e8167c416f430b46aca

tech-stack:
  added: []
  patterns:
    - "Strict System.Text.Json source-generated context over internal DTO records; the DTO types are the reviewable schema"
    - "Parse returns a failed Result with the reason in OperationError.Detail; no exception crosses the boundary"
    - "Union case classes copy their lists defensively in the internal constructor"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/Manifest.cs
    - src/SavegameBunker.Core/Backup/ManifestJson.cs
    - tests/SavegameBunker.Core.Tests/Backup/ManifestTests.cs
    - docs/wiki/concepts/archive-manifest.md
    - docs/wiki/behaviors/backup-engine.md
  modified:
    - src/SavegameBunker.Core/Backup/EnsureBackupResult.cs
    - src/SavegameBunker.Core/Backup/IBackupEngine.cs
    - src/SavegameBunker.Core/Outcomes/ErrorCode.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.Core.Tests/Contracts/EnsureBackupResultTests.cs
    - tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "Manifest paths must already be in the canonical ArchiveEntryPath.ZipName spelling (forward slashes); a backslash or trailing-slash path is refused, never rewritten, so read-then-write cannot change a byte"
  - "Every path list is validated through ArchiveEntryPath: files, empty directories, skipped and changedWhileRead"
  - "BackupNoteKind.LeftOutFolder replaces the planned ReservedFolderSkipped, because CA1700 rejects the word Reserved in an identifier"
  - "NothingToProtect() without a reason is removed; every caller names the reason"

requirements-completed: [BAK-01]

duration: 12 min
completed: 2026-12-11
status: complete
---

# Phase 4 Plan 02: Manifest and engine contracts Summary

**The v2 archive manifest is fixed: a strict, fail-closed, byte-deterministic System.Text.Json format that round-trips a Snapshot, plus the EnsureBackup request, reason, notes and eleven error codes the backup engine needs.**

## Performance

- **Duration:** about 12 min (clock times 03:51 to 04:03 UTC)
- **Tasks:** 3 (1 tracer, 2 TDD)
- **Files:** 5 created, 9 modified

## Accomplishments

- Tracer: a Snapshot becomes a Manifest, JSON bytes, a parsed Manifest and a Snapshot again, and `Diff.Compare(..., ContentExact)` calls it equal.
- `ManifestJson.Parse` refuses 46 hostile or malformed shapes (one test row each, never an exception) and the manifest bytes are sorted, indented-free and identical on repeat; no BOM, a path with a BMP character and a surrogate pair survives. The NFC/NFD duplicate is refused on the Linux leg too.
- `EnsureBackupRequest` replaces the three loose parameters of `IBackupEngine.EnsureBackupAsync`; the result union carries the reason, notes and unreadable paths the acceptance contracts map from.
- Eleven new `ErrorCode` members with `[ErrorParameters]`, placeholder `Error_` texts and designer properties; ResxCoverageTests passes.

### Manifest JSON field list

`format` ("savegamebunker-manifest"), `version` (1), `gameId`, `saveDirTemplate`, `createdUtc`, `complete`, `files` (each `path`, `length`, `lastWriteUtc`, `sha256`), `emptyDirectories`, `skipped` (each `path`, `reason`: accessDenied, sharingViolation, cloudUnavailable, other), `changedWhileRead`. No kind member (OD15). Times are `"O"` text ending in `Z`. Full rules: `docs/wiki/concepts/archive-manifest.md`.

### Phase 5 note (RestoreRequest)

04-04 introduces `StoredArchive`. Phase 5 must change `RestoreRequest` to take a `StoredArchive` or its path, because a renamed `.zip` has no `ArchiveName` (RESEARCH F4). No Phase 5 file (`IRestoreEngine`, `RestoreRequest`) was edited here.

## Task Commits

1. **Task 1: Tracer, manifest model and round trip** - `c2ac958` (feat)
2. **Task 2: Fail-closed parsing, deterministic bytes, wiki** - RED `d52c05d` (test), GREEN `d07db7f` (feat), wiki `4e9a233` (docs)
3. **Task 3: Contract amendments and error codes** - RED `d1b0261` (test), GREEN `1b3f539` (feat)

**Plan metadata:** the docs commit that carries this SUMMARY, STATE.md and ROADMAP.md.

## Gate results

- Core.Tests: 672 passed, 10 skipped, 0 failed (was 611 passed at 04-01). App.Tests: 130 passed, 8 skipped, 0 failed; ResxCoverageTests 8 of 8.
- Linux leg (SDK container): ManifestTests 54 of 54 after Task 2; ManifestTests plus EnsureBackupResultTests 80 of 80 after Task 3.
- Acceptance suite: 244 passed, 171 skipped, 0 failed; **V2 progress 189 of 357 `_V2` results pass**, unchanged from 04-01 as the plan required. `lint-wiki`: 0 errors, 0 warnings.

## BHV IDs used

BHV-BACKUP-201 to 208 on `docs/wiki/behaviors/backup-engine.md` (201 round trip, 202 refusal theory, 203 size cap, 204 files-less manifests, 205 walk-order independence, 206 idempotent bytes, 207 UTF-8 without BOM and non-ASCII, 208 no kind). 209 to 219 stay free of the reserved range 201 to 219; 04-03 onward continue at 220.

## TDD Gate Compliance

- Task 1 was a tracer (`feat(04-02)` c2ac958), verified by its automated gate (`dotnet build -c Release` plus the ManifestTests filter, 1 of 1 passed) immediately before the commit. Mode is `end-of-phase` with an automated-only verify, so no checkpoint was raised.
- Task 2: RED `d52c05d`, GREEN `d07db7f`. RED run: 25 of 50 ManifestTests failed, each on the planned assertion (`Assert.False(result.IsSuccess)` still true) or, for the four time rows, on the stub's `ArgumentException: Manifest times are UTC` thrown out of `Parse`, which violates the planned "never throws" assertion. The other 25 rows (not JSON, format, version, unknown or missing member, BOM, null) already passed because the source-generated deserializer enforces them; that is expected green, not a test fault. The 64 MiB padded-input row failed in RED, so the size check is genuinely exercised.
- Task 3: RED `d1b0261`, GREEN `1b3f539`. The RED commit carries compile scaffolding, as in 04-01: the complete `ErrorCode` members (resx texts withheld) and stub members that return defaults (`Reason`, `Notes`, `Unreadable`) and a request record without null checks. RED run: 4 new EnsureBackupResultTests plus 2 reason/notes rows failed on their assertions, every ManifestTests refusal row failed on the `ErrorCode.ArchiveManifestInvalid` assertion (the placeholder code was still in use), and `ResxCoverageTests` failed listing exactly the eleven missing `Error_` texts. Nothing failed from a build, discovery or fixture error.
- RED evidence: `gsd_run check tdd-red-evidence` supports no .NET report format (TRX), so no classifier record was produced. Semantic assessment done by hand from the test logs as stated above.
- `workflow.tdd_mode` is not enabled in `.planning/config.json`.

## Decisions Made

- Canonical path spelling is required by the parser, and every path list (including `skipped` and `changedWhileRead`) goes through `ArchiveEntryPath`. This is stricter than the plan's list and in the safe direction (loosening later is safe, tightening is not).
- `Manifest.Create` throws `ArgumentException` for a time whose Kind is not Utc; the parser maps a non-UTC time text to a refusal before it can reach `Create`.
- Manifest.Format and Version are instance properties initialised from the constants (CA1822 rejects a static-able expression-bodied member).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] A null element in `files` or `skipped` made Parse throw**
- **Found during:** Task 2 GREEN, while adding hardening rows beyond the plan's list
- **Issue:** `RespectNullableAnnotations` is enforced for string elements but not for the elements of an array of objects, so `"files": [null]` reached a `NullReferenceException` in `Parse`, breaking "never throws".
- **Fix:** explicit null checks in the two loops; four test rows (null file, empty directory, skipped and changed-while-read entry).
- **Files modified:** `src/SavegameBunker.Core/Backup/ManifestJson.cs`, `tests/.../ManifestTests.cs`
- **Commit:** d07db7f

**2. [Rule 3 - Blocking] `BackupNoteKind.ReservedFolderSkipped` renamed `LeftOutFolder`**
- **Found during:** Task 3 RED
- **Issue:** analyzer CA1700 (warnings are errors) refuses the word "Reserved" in an enum member name.
- **Fix:** renamed to `LeftOutFolder`, which also matches the acceptance vocabulary `BackupWarningKind.LeftOutFolder`; the doc comment says it is the `.savegamebunker` folder (OD12).
- **Commit:** d1b0261, d07db7f is unaffected

**3. [Rule 3 - Blocking] A caller outside `files_modified` changed**
- **Found during:** Task 3
- **Issue:** removing the parameterless `NothingToProtect()` broke `OperationQueueTests` line 752, which is not in the plan's file list.
- **Fix:** the call names `NothingToProtectReason.SaveFolderMissing`; no behaviour change.
- **Files modified:** `tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs`
- **Commit:** d1b0261

**Total deviations:** 3 auto-fixed (1 bug, 2 blocking). **Impact:** none on scope; the parser is strictly safer than specified.

### Plan interpretation

- The plan's Task 1 asked for a placeholder error code until Task 3; `ErrorCode.ArchiveEntryEmpty` served, and Task 3 swapped it for `ArchiveManifestInvalid`.
- The tracer's `Parse` was deliberately the minimal slice (format, version, times, reasons); every refusal beyond that came in Task 2 under RED, as the plan's task split implies.

## Issues Encountered

None blocking. Hazard for 04-05 (writer): because `skipped` and `changedWhileRead` paths are validated like file paths, a walked file whose real name `ArchiveEntryPath` refuses (a trailing dot or space, a reserved device name) would make the manifest it is listed in unparsable. Such a file cannot be packed either, so 04-03 or 04-05 has to decide how the walk reports it before it reaches the writer; the parser stays strict meanwhile.

## Known Stubs

None.

## Threat Flags

None beyond the plan's register. T-04-03 (paths and duplicates) is covered by BHV-BACKUP-202 rows, T-04-04 by BHV-BACKUP-203, T-04-05 by the `ArchiveManifestInvalid` assertion on every refusal; 04-04 and 04-05 must treat the presence of the reserved entry as "v2" and never fall back to legacy rules. T-04-SC: no package added, System.Text.Json is in-box.

## Next Phase Readiness

Ready for 04-03. The shared requirement BAK-01 is also declared by 04-03, 04-05 and 04-10, so it stays Pending in REQUIREMENTS.md until 04-10 has its SUMMARY.

## Self-Check: PASSED

- Files found: Manifest.cs, ManifestJson.cs, ManifestTests.cs, archive-manifest.md, backup-engine.md.
- Commits found: c2ac958, d52c05d, d07db7f, 4e9a233, d1b0261, 1b3f539.
