---
phase: 09-cutover
plan: 14
subsystem: release
tags: [cutover, merge, dry-run, upgrade]
status: complete
requires:
  - phase: 09-cutover
    provides: the approved candidate (09-13)
provides:
  - main at a927d68 with version 2
  - the exe the tag will release, built and tried
affects: [09-15 release]
key-decisions: []
requirements-completed: []
completed: 2026-12-29
---

# Phase 9 Plan 14: Version 2 on main Summary

`main` went from `efa08d1` to `a927d68` by an ordinary push of seven commits, is green, and the exe built from it passed the upgrade over 1.0.2.

## Push

The owner answered "ja, push a927d68" on 2026-12-29; the agent pushed. No force, no tag, no release. `origin/dev/refactoring` still exists.

## Checks on main

- `test` run 198, `wiki-lint` run 167 and the release dry run 28 are green.
- README on the project page: files and links resolve, except the link to the release v2.0.0, which exists only after the tag.
- Exe SHA-256 `a3773d5507d44eff338df66e461cbd1cafc3dda4085c8ffc4c8f3982b992b808`, SDK 10.0.405, image ubuntu24 20261129.29.1.

## Upgrade with the exe of main, as seen

1. Unpacked over a copy of the 1.0.2 folder: `games.json` byte for byte the same.
2. Start without an argument: three invented games and their old backups listed; usable after 729 ms.
3. Backup of Third Game: new archive, "Backed up Third Game".
4. Plain version 1 restore of Second Game: question, then "Restored", safety copy named, nothing left aside.
5. D-04 restore of Fixture Game: question with the sentence about the list of files, restored, the old folder kept and named.
6. About: "Version 2.0, Built 1 Jan. 2027"; closed by the X with About open.
7. Second start: the leftover folder reported again; no error in the log.

Not repeated here: opening the guide from About and the theme switch; the owner did the theme in A6 and the guide in A8.
The owner's data folder was set aside and is the same afterwards.

## Deviations from Plan

- The tree of `main` is that of the source commit without `.planning/` and with the ignore line (owner's decision B1), so the clause that compares both tree hashes does not hold.
- The scratch folder with the test driver had been emptied; the driver was restored from the session's record and 1.0.2 downloaded again, checksum ok.

## Self-Check: PASSED
