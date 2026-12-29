---
phase: 09-cutover
plan: 12
subsystem: release
tags: [cutover, gate, dry-run, reproducibility, upgrade, uat]
status: complete

requires:
  - phase: 09-cutover
    provides: the repository without v1 (09-11), release.yml with a dry run (09-05), the finished documents (09-06 to 09-10)
provides:
  - 09-UAT.md with the gate, the milestone table, the proofs of the packed download and the owner's part
  - a packed download of commit b6e3e2b, built twice with the same exe
affects: [09-13 history checkpoint, 09-14 merge, 09-15 release]

actuals:
  tokens: 60000
  tasks: 3
  commits: 3
commits: 3
plan_head_before: b6e3e2bb132e38ef5f78c9e96cbc63055db2b41d
plan_head_after: e8db355ae654ce59341e2917537331a89b75696d

tech-stack:
  added: []
  patterns: []

key-files:
  created:
    - .planning/phases/09-cutover/09-UAT.md
  modified: []

key-decisions:
  - "The owner's file recommends option C for the history (seven squashed ranges on the boundary trees) and keeping origin/dev/refactoring"
  - "The missing safety-copy and incomplete marks of the backup list are put to the owner (B6.3), not added"

requirements-completed: []

coverage:
  - id: D1
    description: "The full gate of the state without v1 is green, locally and on CI"
    requirement: "REL-04"
    verification:
      - kind: other
        ref: "Task 1 of 09-12-PLAN.md: Release build, the three test projects, check-test-skips -MinV2Results 359, test-linux-leg, test-scripts, lint-wiki, test and wiki-lint runs on GitHub"
        status: pass
    human_judgment: false
  - id: D2
    description: "Two dry runs of the release workflow for one commit give the same exe"
    requirement: "REL-02"
    verification:
      - kind: other
        ref: "release.yml runs 23 and 24 for b5abc31 (workflow_dispatch), SHA-256 of SavegameBunker.exe compared"
        status: pass
    human_judgment: false
  - id: D3
    description: "The packed download works over a 1.0.2 installation and on version 1 backups"
    requirement: "REL-03"
    verification:
      - kind: manual_procedural
        ref: "real-app walk by UI Automation with renders of the app's window; games.json and data-folder hashes before and after"
        status: pass
    human_judgment: true
    rationale: "One walk with invented data; whether what it showed is right is for the owner."
  - id: D4
    description: "09-UAT.md holds the short re-run and the decisions, every result and answer pending"
    requirement: "REL-04"
    verification:
      - kind: other
        ref: "Task 3 verify of 09-12-PLAN.md"
        status: pass
    human_judgment: true
    rationale: "The file exists to be answered by the owner."

duration: about 50min
completed: 2026-12-29
---

# Phase 9 Plan 12: Proof and dry run of the state without v1 Summary

The state without v1 passes the full gate, two release dry runs built the same exe, the packed download worked over a 1.0.2 folder, and `09-UAT.md` waits for the owner.

## Accomplishments

- Gate of commit `b6e3e2b` green, and a table of the twelve milestone success criteria (M3 open until the owner's part A).
- Two dry runs with the same exe; the download unzipped over 1.0.2 left the games list byte for byte unchanged and listed the old backups.
- Owner file with a re-run of eight items, the history decision with recomputed ranges, and the other open questions.

## Task commits

| Task | Commit | Subject |
|------|--------|---------|
| 1 | `557f8ad` | docs(09-12): gate and milestone criteria of the state without v1 |
| 2 | `d1ef757` | docs(09-12): the packed download over an old installation and the same exe twice |
| 3 | `e8db355` | docs(09-12): the owner's file with the short re-run, the decisions and the history options |

The three commits and the plan's closing commit are local. `origin/dev/refactoring` is `b6e3e2b`, the commit of the dry runs and the upgrade.

## Test counts (as printed)

| Run | Passed | Failed | Skipped | Total |
|-----|-------:|-------:|--------:|------:|
| Acceptance | 423 | 0 | 6 | 429 |
| App.Tests | 1424 | 0 | 8 | 1432 |
| Core.Tests | 1547 | 0 | 22 | 1569 |
| Linux leg, Acceptance | 376 | 0 | 53 | 429 |
| Linux leg, Core.Tests | 1499 | 0 | 70 | 1569 |

Skip gate 3430 results, 3394 passed, 36 skipped, 0 failed, V2 progress 356 of 359 (Linux leg 317 of 359). `test-scripts.ps1` 67 passed. Build 0 warnings, lint 0 errors. CI: `test` run 184 and `wiki-lint` run 157 green. No test failed once and passed later.

## Packed download

- `release.yml` runs 19 and 20 for `b6e3e2b`: exe SHA-256 `d9fc83defc29486b86e2b538ffa44f7070cf739365b81b34206f7933321318bd` in both (zips equal too).
- The 1.0.2 zip matched its published checksum. Its only entry that the new zip lacks is `games.json`.
- The zip of these runs is superseded. The one for the owner is named under "Repeat on b5abc31".

## Real app, as seen

Invented games and fixture backups, the app's data folder set aside under the start rule and the same afterwards.

- **List:** started without an argument, the `games.json` beside the exe loaded: three games ("Not fully checked", "Changed", "Never backed up"), a startup reminder, the old backups listed.
- **Backup:** "Backed up Third Game" with "Show in folder"; the row read "Backed up".
- **Plain v1 restore:** the question said what would be undone; the files were those of the fixture; no folder stayed aside; a safety copy was listed as "your saves from before the restore". The status then read "Changed since last backup", the documented limit for a 1.0.x backup.
- **D-04 question:** the line about the list of files showed in both themes at 1000 x 500, for one game, together with "files are missing", and in a several-games restore. Text complete, all buttons present, Cancel the default. No defect.
- **Restore over a leftover `.savegamebunker`:** the folder held the archive's content; the old folder stayed as `fixture-game.savegamebunker-restore-old-<id>`; a yellow notice named it with "Open folder". The words fit the release notes, `SPEC.md` and the guide.
- **Guide from disk:** About showed "Version 2.0, Built 28 Dez. 2026"; "User guide" opened the offline copy.
- **Theme:** Light and Dark switched; after a restart the app follows Windows again.
- **Second start:** window place, size and last game restored; the leftover was reported again.

A second short run, with the lists the owner's part A makes, showed that A2, A3 and A6 work as written.

## Deviations from Plan

**1. Tests per project.** The test projects ran as separate calls at the same time (dispatch instruction) instead of one solution call, and the verify command was split.

**2. [Rule 3] The clone cross-check needs the CI setting.** With the workflow's flags alone, two clones in folders of different length gave different exes. Cause: `[GeneratedRegex]` file-local type names in `SavegameBunker.Core.dll` carry a hash of the generated file's path unless `ContinuousIntegrationBuild` is set, which `src/Directory.Build.props` does only when `GITHUB_ACTIONS=true`. With that variable both clones gave the same exe. The documented claim covers the CI image only, so no change.

**3. [Rule 3] One clause of the Task 2 verify fails as written.** It forbids any `.xml` entry, and the zip holds `help/en/sitemap.xml` and `help/de/sitemap.xml` of the guide (1.0.2 shipped them too). Run with those two names excluded: passed. The rest ran as written.

**4. A false alarm of my own driver.** In the second run a command reused the driver's `$before` variable, so it printed `DATA FOLDER DIFFERS`. The four listing files on disk are identical and the folder matches its state from before the first run.

## Observations for the owner

All are in `09-UAT.md` part B6; none was changed.

- The list of backups marks neither a `-pre-restore` archive (1.0.2 did, in its restore window) nor a `-partial` one (B6.3).
- The first start of the single-file exe took 1287 ms to a usable window, the second 882 ms (B6.6).

## Deferred Issues

Unchanged from `deferred-items.md`: the guide's language switch depends on the folder, and the comments of `scripts/check-test-skips.ps1` speak of version 1.

## Known Stubs

None.

## User Setup Required

The owner's part of `09-UAT.md`.

## Next Phase Readiness

09-13 can start: every `result:` and `answer:` is `pending`, and the upgrade commit is written. `origin/main` is `efa08d1`; there is no tag for version 2, no release and no pull request. REL-02, REL-03 and REL-04 stay open; 09-13 to 09-15 list them too.

## Self-Check: PASSED

## Hashes

The last eight commits were rewritten on 2026-12-29 to take a line out of three commit messages; every tree stayed
the same. This file names the new hashes. CI run 184, `wiki-lint` run 157 and the dry runs 19 and 20 are listed on
GitHub under the old hash of `b6e3e2b`, `fcc599a`, and the exe of those dry runs carries the old hash.

## Repeat on b5abc31

The download changed after the first run: the start page of both guides shows a light or a dark screenshot. Task 2 was done again on `b5abc31`.

- **CI:** `test` run 187 and `wiki-lint` run 160 green.
- **Suites:** not run again by this plan. Nothing under `src/`, `build/` or `tests/` differs from `b6e3e2b`; the orchestrator reports all six suites green on the tree of `bae8cb8` (Acceptance 423/6, App 1424/8, Core 1547/22 passed/skipped, wiki lint 0/0).
- **Dry runs:** 23 and 24, exe SHA-256 `031b786b7763ae580feba07b8c7516b9bf2223687c669006470cd18d93dd5f2e` in both, zips equal. Both hold both pictures for `en` and `de`.
- **Owner's zip:** `TestResults/09-12c-dry-1/release-binaries/SavegameBunker-v2.0.0-win-x64.zip` (not tracked).
- **Upgrade over 1.0.2:** `games.json` unchanged; the same list, backup, plain v1 restore, D-04 question (one render, 1000 x 500, dark), restore over the leftover folder, About, theme and second start, with the same results. No `owner-aside` before or after, the data folder the same. First start 1380 ms, second 986 ms.
- **Guides:** checked in a headless browser with its own profile, not in the owner's browser. The picture follows the reader's theme and the theme button.
- **Verify:** Task 2 (with the `09-12c-*` folders and lists, the two sitemap names excluded as before) and Task 3 passed.
- **Not repeated:** the clone cross-check, the other restore-question renders, and the run of the owner's A2, A3 and A6 steps. Part A's script was run again with the new zip.

Runs 21 and 22 were dry runs for `234d238`, a commit that was rewritten afterwards. They do not count and published nothing. This plan's script had dispatched run 22 before it was stopped. Their downloads (`TestResults/09-12b-dry-1`) are unused.
