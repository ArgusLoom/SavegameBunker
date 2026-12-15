---
phase: 05-restore
plan: 08
subsystem: status-after-restore
tags: [status, restore, older-archive-match, manifest, d-04, wiki]

requires:
  - phase: 05-restore
    provides: "05-04 RestoreEngine (restored files carry the manifest times) and the RestoreWorld test world"
provides:
  - StatusVerdict.MatchedArchive (optional fourth positional parameter, null for every other verdict)
  - StatusEngine older-archive match after a baseline mismatch (InstantSlack, MaxOlderManifestReads)
  - RestoreStatusTests (restore-then-status end to end) and eight new StatusEngineTests rows
  - wiki BHV-STATUS-143 to 147
affects: [05-11 RST-05 trace, phase-07 view models (the "Backed up" row names the matched archive)]

actuals:
  tokens: 4700
  tasks: 2
  commits: 2
plan_head_before: aa820fee34f29f61ea42758cea4e2f1e6c58050a
plan_head_after: ddd90014fcc9581ee31eb46f1b76ea99dad4c91c

tech-stack:
  added: []
  patterns:
    - "A bounded search behind a failed fast path: a time rule skips archives without a read, a cap bounds the rest, a miss falls back to the old verdict"
    - "Status tests that depend on archive instants set every save's last-write time explicitly, relative to the fake clock"

key-files:
  created:
    - tests/SavegameBunker.Core.Tests/Restore/RestoreStatusTests.cs
  modified:
    - src/SavegameBunker.Core/Backup/StatusEngine.cs
    - src/SavegameBunker.Core/Backup/StatusVerdict.cs
    - tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs
    - docs/wiki/behaviors/status-diff.md
    - docs/wiki/index.md

key-decisions:
  - "The search runs after the baseline comparison and the session proof both fail, before the partial-newest rule, so a restore of an older complete archive reads UpToDate even when the newest archive is a partial one"
  - "A candidate that is a legacy archive counts as a manifest read (the open happens) and never matches"
  - "InstantSlack is 1 h 1 s and MaxOlderManifestReads is 20, as the plan fixes them"

patterns-established:
  - "The 20-read cap counts reads after the skip rules, so the baseline's own read is the one extra read in every status check"

requirements-completed: [RST-05, RST-03]

coverage:
  - id: D1
    description: "After restoring an older archive the status is UpToDate and MatchedArchive names it; the backup-needed rule is unchanged"
    requirement: "RST-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreStatusTests.cs#After_restoring_an_older_archive_the_status_is_up_to_date_and_names_that_archive"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs#Saves_equal_to_the_third_newest_archive_are_up_to_date_and_name_that_archive"
        status: pass
    human_judgment: false
  - id: D2
    description: "Play more than 1 h 1 s after every archive reads Changed with no manifest read beyond the baseline"
    requirement: "RST-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs#Play_more_than_the_slack_after_every_archive_reads_changed_and_no_manifest_beyond_the_baseline"
        status: pass
    human_judgment: false
  - id: D3
    description: "The search reads at most 20 manifests beyond the baseline; a miss reads Changed"
    requirement: "RST-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs#The_search_reads_at_most_20_manifests_beyond_the_baseline_and_a_miss_reads_changed"
        status: pass
    human_judgment: false
  - id: D4
    description: "The 1 h 1 s slack keeps an archive whose instant lies before its true time in the search"
    requirement: "RST-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs#An_archive_whose_instant_lies_up_to_an_hour_and_a_second_before_the_true_time_still_matches"
        status: pass
    human_judgment: false
  - id: D5
    description: "A restored legacy archive still reads Changed (stated limit)"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Restore/RestoreStatusTests.cs#After_restoring_a_legacy_archive_the_status_is_still_changed_because_it_has_no_manifest_to_match"
        status: pass
    human_judgment: false

duration: 40min
completed: 2026-12-15
status: complete
---

# Phase 5 Plan 08: The status after a restore Summary

After a restore of an older archive the game's row reads "up to date" and `StatusVerdict.MatchedArchive` names the archive, because `StatusEngine` now searches the complete older archives once the baseline comparison has failed; in the ordinary "changed" case it reads no manifest beyond the baseline.

## What was built

- `StatusVerdict` gets `StoredArchive? MatchedArchive = null` as its fourth positional parameter, so every existing construction compiles unchanged. `NewestTakenAt` still names the newest archive, so `BackupNeed` and the Backup button do not move.
- `StatusEngine.CompareWithBaselineAsync` runs `FindOlderMatchAsync` after the exact comparison and the session proof fail. The search takes non-partial archives newest first, skips the baseline and every archive whose `Instant + InstantSlack` (1 h 1 s) is still earlier than the newest live write, reads at most `MaxOlderManifestReads` (20) manifests and compares each complete one at `DiffOptions.ManifestMetadata` level. A hit is `UpToDate` with the match; a miss falls through to the old partial and changed verdicts.
- Tests: the tracer (`RestoreStatusTests`, restore through `EngineServices.Restore` then `Status.CheckAsync`), the legacy-restore row, and in `StatusEngineTests` the third-newest match, zero extra reads after play, the cap (21 others miss, 20 match) and the slack boundary (0.7 s, 59 min 30 s and 1 h 1 s match, 1 h 2 s does not).
- Wiki: BHV-STATUS-143 to 147 in `status-diff.md` with the D-04 reasoning, the slack and the three known limits (legacy archive, future save times, FAT32 and exFAT rounding); the index line names them.

## Execution record

Task 1 (tracer): `87342fd`. No `blocking-human` gate, so `<verify>` was re-run end to end (build with `-warnaserror` 0 warnings, 32 tests green, lint-wiki 0 errors) and execution expanded.
Task 2: `ddd9001`. Windows: 37 of 37 in the two filtered classes. Linux leg (filtered): 34 passed, 3 platform skips. V2 `Slice=Status`: 54 passed. Whole solution `dotnet test -c Release`: 0 failed (Core 1118 passed, App 131, Acceptance 369, V1 348). lint-wiki 0 errors.

Mutation checks, run on the finished engine and reverted: setting `InstantSlack` to zero fails the three slack rows that expect a match; raising the cap to 25 fails the 21-others row.

CI of the previous orchestrator push (aa820fe, plan 05-05): both jobs, `test` and `test-linux`, concluded `success` at the time of the check.

## Deviations from Plan

**1. [Process] Task 2 rows were not committed RED then GREEN**
- Task 2 is `tdd="true"`, but the search was written whole in Task 1 (the plan gives its complete rule there), so every Task 2 row passed on its first run and there is no RED commit. The bound and the cap were instead checked by mutation (see above), which shows the rows fail against a search without them.

**2. [Rule 3 - Blocking] The wiki entry for BHV-STATUS-143 landed in the Task 1 commit**
- The plan puts 143 to 147 in Task 2. The wiki lint and the project rule ("a behaviour change updates its test and its BHV entry in the same commit") need the entry beside the test that carries the trait. Same as 05-02 and 05-04. 144 to 147 and the extended 143 text are in the Task 2 commit.

**3. [Interpretation] The search also runs when the newest archive is partial**
- The plan says "when the verdict would not be UpToDate". A newest `-partial` archive over saves that equal an older complete archive therefore reads `UpToDate` with the match, instead of `LastBackupPartial`. This is the same restore case (a restore of an older complete archive after a partial backup) and the verdict claims nothing the manifest comparison did not prove.

**4. [Interpretation] The legacy-restore row (BHV-STATUS-146) lives in `RestoreStatusTests`**
- The plan names `StatusEngineTests` for the trait. The row is a real restore of the v1 `plain.zip` fixture followed by a status check, which needs `RestoreWorld`, so it sits in `RestoreStatusTests` (also in the plan's file list). The wiki entry points at it.

## Known Stubs

None.

## Threat Flags

None. T-05-22 and T-05-47 (time rule, slack and cap of 20 reads; each read keeps `Manifest.MaxBytes`) are implemented and tested; T-05-23 stays accepted; the plan adds no network, auth, schema or package surface.

## Notes for later plans

- The App's status row (phase 7) reads `StatusVerdict.MatchedArchive` to name the restored archive in the "Backed up" text (UI-SPEC section 3); no App code reads it yet.
- 05-11 RST-05 trace: BHV-STATUS-143 to 147 are the status-side evidence.

## Self-Check: PASSED
