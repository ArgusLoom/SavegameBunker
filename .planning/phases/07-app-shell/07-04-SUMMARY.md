---
phase: 07-app-shell
plan: 04
subsystem: core
tags: [settings, file-log, system-text-json, rotation, tdd]

requires:
  - phase: 07-app-shell
    provides: "07-01 seam and App composition (the stores are wired in 07-12)"
  - phase: 02-core
    provides: IFileOperations, AppLocations, CatalogService.TempPathFor, FaultHarness
provides:
  - SettingsStore, SettingsData, WindowPlacement, SettingsLoad (settings.json, APP-09)
  - FileLog, LogLevel (rotated file log, APP-10)
  - docs/wiki/behaviors/settings-and-log.md with BHV-SETTINGS-001 to 009 and BHV-LOG-001 to 007
affects: [07-12 (wires both in AppComposition), 07-13 (DECISIONS rows for PA-08), About (log folder)]

actuals:
  tokens: 18500
  tasks: 2
  commits: 4

plan_head_before: 675cfdd2cbd70cf6b616b1ad4d3368c6e6cf526b
plan_head_after: 51dd4e0a59d04026117a30e41330a920d976f909
commits: 4

tech-stack:
  added: []
  patterns:
    - "Settings: parse strictly into a JsonObject, validate each entry alone, set only owned entries on save, write a hidden sibling and rename it"
    - "Log: one chained task under a lock, Write never waits, state of the chain (folder ready, size) reset on any I/O failure"

key-files:
  created:
    - src/SavegameBunker.Core/Settings/SettingsData.cs
    - src/SavegameBunker.Core/Settings/SettingsStore.cs
    - src/SavegameBunker.Core/Logging/LogLevel.cs
    - src/SavegameBunker.Core/Logging/FileLog.cs
    - tests/SavegameBunker.Core.Tests/Settings/SettingsStoreTests.cs
    - tests/SavegameBunker.Core.Tests/Logging/FileLogTests.cs
    - docs/wiki/behaviors/settings-and-log.md
  modified:
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "Valid window numbers: left and top within +-100000, width and height within 1 to 100000 (planner default, owner to confirm in 07-13)"
  - "A file that cannot be read (locked) counts as unparsable, so it is never written over; a UTF-8 byte order mark is accepted"
  - "logLevel is read in any letter case and always written lower case; it is written on every save"
  - "A window that the next load would reject (not finite, out of range) is not written; its five entries are removed"
  - "Rotated files are named savegamebunker-yyyyMMddTHHmmssfff.log with a counter after the highest of the same stamp; the active file plus the four newest rotated make five"

patterns-established:
  - "FileLogTests orders log files by (timestamp, counter) with its own regex, so the test does not rely on the production sort"

requirements-completed: [APP-09, APP-10]

coverage:
  - id: D1
    description: "Every settings entry optional; an invalid entry falls back alone and is named; unparsable file (comments, trailing commas, zero bytes) never written and byte-identical"
    requirement: APP-09
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Settings/SettingsStoreTests.cs (BHV-SETTINGS-001 to 003)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Unknown entries survive a save with value and order; idempotent bytes; 20 concurrent saves end with the last; limits; comment-free; fault sweep leaves old or new file"
    requirement: APP-09
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Settings/SettingsStoreTests.cs (BHV-SETTINGS-004 to 009)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Log: format, level filter, whole lines from 8 threads across a rotation, 1 MB rotation with five files kept, two rotations in one second, silent failure with recovery, foreign files kept"
    requirement: APP-10
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Logging/FileLogTests.cs (BHV-LOG-001 to 007)"
        status: pass
    human_judgment: false

duration: 70min (estimated; the start time was not captured)
completed: 2026-12-17
status: complete
---

# Phase 7 Plan 04: Settings and log Summary

**`SettingsStore` and `FileLog` exist in Core with the storage rules of APP-09 and APP-10 under test on Windows and Linux; nothing is wired yet (07-12 does that).**

## Performance

- **Duration:** about 70 min (estimated; start time not captured)
- **Completed:** 2026-12-17
- **Tasks:** 2 of 2
- **Files:** 9 (1 453 insertions, 0 deletions over the four commits)

## Accomplishments

- `SettingsStore`: strict parse (the default `JsonNode` parser, so comments and trailing commas make a file unparsable, R-03), per-entry validation with the entry named in `InvalidEntries`, a save that re-reads the file and sets only its own entries on the parsed `JsonObject` (unknown entries keep value and place), written through a hidden sibling and `ReplaceFileAsync` or `PublishNewAsync`, ordered by a `SemaphoreSlim`.
- `FileLog`: `Write` formats at once and chains the append onto one task under a lock, so it never waits and keeps call order; rotation at 1 MB with `PublishNewAsync`, prune by `DeleteFileAsync` of own-pattern files beyond the fourth; I/O failures lose one entry and reset the chain's knowledge of folder and size.
- 62 new tests (52 settings, 10 log). The settings fault sweep runs an I/O error and a crash after each of the three counted calls, with and without an old file, through `FaultHarness`.

## Task Commits

1. **Task 1: SettingsStore** - `64b7e6b` (test, red), `8affbc4` (feat)
2. **Task 2: FileLog** - `f1b0377` (test, red), `51dd4e0` (feat)

**Plan metadata:** the SUMMARY/STATE/ROADMAP commit follows this file. `plan_head_before` 675cfdd, `plan_head_after` 51dd4e0, 4 commits measured with `git rev-list --count`.

## RED evidence

Task 1 skeleton (`SettingsStore` loading defaults and writing nothing): 52 tests, 47 failed on assertions (`Assert.Equal` values differ, `Assert.True` failure, `Assert.Single` on an empty collection), 5 passed (trivial default cases). Task 2 skeleton (`FileLog` writing nothing): 10 tests, 9 failed, 1 passed (the "below level creates no file" case, true for a log that writes nothing). The plan is `type: execute` with task-level `tdd="true"`, so the `tdd-red-evidence` classifier was not run; the runs are `dotnet test` output (xUnit, no supported report format). In the format test and one settings case the red failure is a missing file (`DirectoryNotFoundException` / `FileNotFoundException` on the read-back), which is the planned behaviour not happening.

## Verification run (as printed)

| Command | Result |
|---------|--------|
| `dotnet build SavegameBunker.sln -c Release` | 0 Warning(s), 0 Error(s) |
| Task 1 verify: Core tests `SettingsStoreTests, ConventionTests, CorePortabilityTests, BanListGuardTests` | Passed 66, Failed 0 |
| Task 2 verify: Core tests `FileLogTests, SettingsStoreTests, BanListGuardTests, BanExemptionTests` | Passed 92, Failed 0 |
| `FileLogTests` three more runs (flakiness check, concurrency test) | Passed 10, Failed 0, each |
| `pwsh -NoProfile -File scripts/test-linux-leg.ps1 -ResultsDir TestResults/07-04-t2-linux -Projects tests/SavegameBunker.Core.Tests -MinV2Results 0 -Filter "FileLogTests\|SettingsStoreTests"` | Passed 62, Skipped 0; "Skip gate: 62 result(s), 62 passed, 0 skipped, 0 failed."; exit 0 |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 error(s), 0 warning(s) (after each task) |
| `grep -c "### BHV-SETTINGS-"` / `grep -c "### BHV-LOG-"` on the wiki page | 9 / 7 |
| `dotnet test tests/SavegameBunker.Core.Tests -c Release` (whole project) | Passed 1465, Failed 0, Skipped 22, Total 1487 |

The App, V1 and Acceptance suites were not run: the plan touches no file they build from.

## Decisions Made

See `key-decisions`. The numeric limits (100000), the case-insensitive read of `logLevel`, the byte order mark rule and "unreadable means unparsable" are planner defaults and are written into the wiki page; 07-13 collects PA-08 rows for `docs/DECISIONS.md` with "owner to confirm".

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 2 - Missing critical] A save never writes a window the next load rejects.**
- **Found during:** Task 1 design
- **Issue:** `JsonValue.Create(double.NaN)` throws on serialization, and an out-of-range window would be written and then flagged invalid at every start.
- **Fix:** `SetPlacement` removes the five window entries when the placement is not loadable; one test (`A_window_that_is_not_finite_...`) holds it.
- **Commit:** `8affbc4`

**2. [Rule 2 - Missing critical] UTF-8 byte order mark accepted on read.**
- **Found during:** Task 1 green run (the `bom` case failed)
- **Issue:** `JsonNode.Parse` refuses a BOM, so a file saved by an editor that writes one would be reported unparsable although it holds valid JSON.
- **Fix:** the BOM is skipped before the strict parse; the written file has none.
- **Commit:** `8affbc4`

**3. [Rule 3 - Blocking] Analyzer findings.** CA1062, CA1822, CA1001 (same suppression text as `CatalogSession`), CA1508 and CA1859 in `SettingsStore` and CA1849 in tests (async reads). Fixed in code; no suppression beyond the CA1001 one.

### Small additions beyond the plan text

- `LogLevelNames` (internal) in `LogLevel.cs`: one place for the lower-case level names, used by `SettingsStore` and `FileLog`.
- `FileLog` rotation counter is "highest counter of the same stamp plus one", not the first free number, so deleting the oldest file of a stamp cannot reorder names.
- Window `lastGame` is read even when the four numbers do not form a placement.

**Process note:** commits are `test` then `feat` per task; the red commit carries a skeleton that compiles, because the analyzers fail the build on unused members and a non-compiling red would be INVALID_RED.

**Total deviations:** 2 Rule 2, 1 Rule 3, 3 small additions. No Rule 4 change.

## Known Stubs

None. Nothing calls `SettingsStore` or `FileLog` until 07-12 (planned).

## Threat Flags

None. T-07-10 to T-07-14 are covered: per-entry validation (BHV-SETTINGS-002), no write to an unparsable file and temp-plus-rename (003, 009), control characters become spaces (BHV-LOG-001), 1 MB and five files (004). T-07-13 (personal data) rests on the callers: the log cannot tell a path from a name, so 07-12 must pass paths, game ids, counts and codes only.

## Issues Encountered

- A first attempt to patch the skeleton with a `python3 - <<EOF ... || node` command hung until moved to the background; nothing it touched was applied. I redid the change with `node -e`.
- The locked-file case of BHV-LOG-006 is a directory in the place of the log file, not a real lock: an exclusive handle blocks other opens only on Windows (see `PhysicalFileOperationsTests`), and the Linux leg must run it without a skip. The real-lock case on Windows is not tested; both throw into the same `catch`.
- `FileLog.Write` is not covered for a process that exits with entries still queued: the App must await `FlushAsync` bounded at close (07-12).

## Flagged assumptions

- APP-09: "invalid values fall back and are logged" is split: Core names the invalid entries, the App logs them (07-12).
- APP-10: the log level is applied by the App setting `FileLog.Level` after loading the settings; `FileLog` does not read `settings.json` itself.

## Next Phase Readiness

07-12 builds both from the unwrapped `PhysicalFileOperations` and `AppLocations` in `AppComposition`, loads the settings first, passes `Data.LogLevel` to the log, logs each `InvalidEntries` name at warning level, and shows the unparsable snackbar (G11).

## Self-Check: PASSED

All created files exist (checked with `[ -f ]`), and `64b7e6b`, `8affbc4`, `f1b0377` and `51dd4e0` are ancestors of HEAD.

---
*Phase: 07-app-shell*
*Completed: 2026-12-17*
