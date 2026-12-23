---
phase: 08-remaining-ui
plan: 03
subsystem: core
tags: [known-games, ranking, type-ahead, scan, progress]
status: complete

requires:
  - phase: 04-backup-and-status
    provides: KnownGamesCatalog, KnownGamesScanner and SaveFolders.WalkAsync
provides:
  - "KnownGamesRanking.Normalise and Rank, with RankedGames and RankedGame (BHV-SCAN-106 to 108)"
  - "KnownGamesScanner.ScanAsync(table, catalog, progress, ct) and ScanProgress (BHV-SCAN-109)"
  - "ScanHit.LastPlayedUtc (BHV-SCAN-110)"
affects: [08-04, 08-08]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 57202d60199ddf38f120b2343316cef0403e5f17
plan_head_after: 6ed3e22452c55a8f252d8272c2ab2d42cddafcef
commits: 4
actuals:
  tokens: 7300
  tasks: 2
  commits: 4

tech-stack:
  added: []
  patterns:
    - "Progress of parallel walks is counted and reported in one critical section, so the reports are in order"

key-files:
  created:
    - src/SavegameBunker.Core/KnownGames/KnownGamesRanking.cs
    - tests/SavegameBunker.Core.Tests/KnownGames/KnownGamesRankingTests.cs
  modified:
    - src/SavegameBunker.Core/Scan/KnownGamesScanner.cs
    - tests/SavegameBunker.Core.Tests/Scan/KnownGamesScannerTests.cs
    - docs/wiki/behaviors/known-games-scan.md
    - docs/wiki/log.md

key-decisions:
  - "Progress counters are raised and reported under one lock, not with Interlocked: with Interlocked two walks can report out of order"
  - "Of several matching aliases the first that starts with the typed text is reported, else the first that contains it; a match in the name wins over every alias"
  - "With no folder to walk the scan sends no report"

coverage:
  - id: D1
    description: "The type-ahead order: found on this PC, then starts-with, then the rest, by name and id; article, punctuation and case ignored; limit and total"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/KnownGames/KnownGamesRankingTests.cs (BHV-SCAN-106 to 108)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The scan reports checked, total, found and current, in order, and nothing after a cancel"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Scan/KnownGamesScannerTests.cs (BHV-SCAN-109)"
        status: pass
    human_judgment: false
  - id: D3
    description: "A hit carries the newest file time of its folder as last played"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Scan/KnownGamesScannerTests.cs (BHV-SCAN-110)"
        status: pass
    human_judgment: false

duration: 8min
completed: 2026-12-23
---

# Phase 8 Plan 03: Suggestions ranking and scan progress Summary

**Core now ranks the Add a game suggestions in a fixed order and the known-games scan reports how far it is and when each found game was last played.**

## Performance

- Duration: about 8 minutes.
- Tasks: 2. Commits: 4 (before this summary).

## Commits

| Commit | Subject |
|---|---|
| `1ca16c8` | test(08-03): the order of the known-games suggestions, failing |
| `095f9ef` | feat(08-03): rank the known-games suggestions in Core |
| `dd15418` | test(08-03): the progress of the scan and the last played of a hit, failing |
| `6ed3e22` | feat(08-03): the scan reports its progress and when each game was last played |

## TDD Gate Compliance

Evidence is under `.gsd/tdd-evidence/08-03/` (ignored). Both records were classified `RED_EVIDENCE_OK`.

- **Task 1 RED** (`1ca16c8`): 18 cases against a stub, 15 failed on assertions. Target `Equal_rank_is_ordered_by_name_ignoring_case_and_then_by_id`: expected four ids in order, got none. The three blank-text cases passed against the stub, which returns nothing.
- **Task 2 RED** (`dd15418`): 10 cases, 4 failed on assertions (no report, no exception on cancel, no last-played time). Target `Progress_counts_the_folders_it_walks_and_the_games_it_found`. `A_scan_without_a_progress_sink_gives_the_same_result` passed at RED, because the stub overload delegated to the old scan; it guards existing behaviour.
- A first evidence run for Task 2 was rejected (`nonzero_exit_without_test_failure`): the stub did not compile (a missing XML param tag), so an old test binary had run. The record was replaced by one from a clean build.
- GREEN: `095f9ef`, `6ed3e22`. No refactor commit.

## Verification

| Command | Result |
|---|---|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| Task 1: Core tests, `KnownGamesRankingTests` and `KnownGamesCatalogTests` | 40 passed, 0 failed |
| Task 1: Linux leg, `KnownGamesRankingTests` | 18 passed, 0 skipped |
| Task 2: Core tests, `KnownGamesScannerTests` | 10 passed, 0 failed |
| Task 2: Linux leg, `KnownGamesScannerTests` and `KnownGamesRankingTests` | 25 passed, 3 skipped (Windows-only cases BHV-SCAN-101 to 103), 0 failed |
| Core tests, whole project | 1492 passed, 0 failed, 22 skipped (of 1514) |
| Acceptance, whole project | 421 passed, 0 failed, 6 skipped (of 427) |
| `check-test-skips.ps1`, `-MinV2Results 357` | exit 0; `V2 progress: 355 of 358 _V2 result(s) pass` |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |

`git diff df61c49` is empty for `KnownGamesCatalog.cs` and for `tests/SavegameBunker.Acceptance`. The App tests were not run: nothing in App uses the changed types and the solution builds. CI was not run. No real-app check: the window did not change.

## Deviations from Plan

**1. [Rule 1] One lock instead of `Interlocked`.** The plan asks for `Interlocked` and also for reports that never go backwards. Walks run at the same time, so a walk could raise a counter first and report last. The counters are raised and `Report` is called under one lock, which also holds the cancel check. The sink runs inside that lock and must return quickly; its XML doc says so. Commit `6ed3e22`.

**2. [Rule 3] Lower-casing per character.** The analyzer rejects `string.ToLowerInvariant` (CA1308), so `Normalise` uses `char.ToLowerInvariant`. Commit `095f9ef`.

**3. [Rule 1] Wiki log entry moved.** The test commit `1ca16c8` appended the log entry at the end, and then inside the header line, so `lint-wiki.ps1` failed at that commit. `095f9ef` puts it where it belongs.

## Decisions Made

See `key-decisions` in the frontmatter.

## Open for later

- **08-08, the total in the progress line.** `06-UI-SPEC.md` §9 says ‹m› is the size of the bundled table. The plan says `Total` counts the folders the scan walks, and Core does that. 08-08 has to show `Total` or take the table size itself; the owner may decide which.
- **Owner acceptance, hyphenated names.** Punctuation is removed, not turned into a space, as the plan says. "hi fi" therefore does not find "Hi-Fi Rush" (22 names in the table have a hyphen between letters). "hifi" and "hi-fi" do. Changing it is one line in `Normalise`.
- **Owner acceptance, accents.** "pokemon" does not find "Pokémon" (flagged assumption of the plan).
- The suggestion popup is 08-04; Find games is 08-08.

## Known Stubs

None.

## Self-Check: PASSED

The two created files exist, and the four commits are ancestors of HEAD.
