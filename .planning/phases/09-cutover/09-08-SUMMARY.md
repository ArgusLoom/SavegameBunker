---
phase: 09-cutover
plan: 08
subsystem: docs
tags: [decisions, readme, screenshot, v2, cutover]

requires:
  - phase: 09-cutover
    provides: SPEC.md as one version 2 text (09-06, 09-07), the release notes and the release pipeline (09-05), the published exe (09-04)
provides:
  - docs/DECISIONS.md with no open marker and with the cutover rows
  - README.md for version 2
  - docs/screenshot.png showing the version 2 window
affects: [09-09 and 09-10 (user guide; it copies the screenshot at build time), 09-11 (README no longer names legacy/), 09-12 (checkpoint file, owner looks at the picture)]

actuals:
  tokens: 46000
  basis: touched
  tasks: 3
  commits: 3
commits: 3
plan_head_before: 86eeac9ec65bf18240f060b27163ae96f4978b6a
plan_head_after: da472d299337f490281dbf33b68d591eaf51ba1f

tech-stack:
  added: []
  patterns: []

key-files:
  created: []
  modified:
    - docs/DECISIONS.md
    - README.md
    - docs/screenshot.png
    - src/SavegameBunker.Core/Backup/Diff.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/log.md

key-decisions:
  - "No decision row needed a change for D-04: the confirmed rows on reuse, on backups without a list and on archives of another game agree with the stale-list rule"
  - "The free-space figure of the build machine is taken out of the screenshot; the status bar reads as it does when the free space is unknown"
  - "The 1.0.2 way back is part of the row on the removal of v1, not a row of its own"

requirements-completed: []

coverage:
  - id: D1
    description: "docs/DECISIONS.md presents every decision of v2 as decided and holds the cutover rows"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 1 verify command of 09-08-PLAN.md (markers, claim, notices, 80 rows, Core build, scripts/lint-wiki.ps1)"
        status: pass
    human_judgment: true
    rationale: "Whether the text of a decision stayed the same is a reading of the word diff; the executor read it."
  - id: D2
    description: "docs/screenshot.png shows the version 2 window with invented games"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 2 verify command of 09-08-PLAN.md (png ok 1800 1140, data lists equal, no folder left aside)"
        status: pass
    human_judgment: true
    rationale: "Names and paths in a picture are found by looking at it; the owner has not seen it yet."
  - id: D3
    description: "README.md describes the version 2 window, restore order, known limits and build commands"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 3 verify command of 09-08-PLAN.md, comparison of the publish flags with release.yml, build and publish from the repository root"
        status: pass
    human_judgment: true
    rationale: "Tone and completeness for a newcomer need a reader."

duration: about 15min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 08: Decisions settled, README and screenshot for version 2 Summary

**docs/DECISIONS.md has no open marker left and records the cutover, README.md describes the version 2
window with the app's own words, and the screenshot shows that window with eight invented games.**

## Task commits

| Task | Commit | Subject |
|---|---|---|
| 1 | `bbb849a` | docs(09-08): settle the decisions page and add the cutover rows |
| 2 | `2895415` | docs(09-08): replace the screenshot with the version 2 window |
| 3 | `da472d2` | docs(09-08): rewrite the README for version 2 |

## Verification

| Check | Result |
|---|---|
| Task 1 verify command | exit 0; Core build 0 warnings, 0 errors; `Wiki lint: 0 error(s), 0 warning(s).`; 80 rows start with `v2.0` |
| Word diff of DECISIONS.md | 29 rows lost "planner default, owner to confirm" before the colon, 9 before a bracket, 1 lost the BAK-07 remark; no other word of a decision or reason changed |
| Task 2 verify command | exit 0, `png ok 1800 1140` |
| Task 3 verify command | exit 0, `Wiki lint: 0 error(s), 0 warning(s).` |
| Publish flags, README against `release.yml` | equal apart from `BuildDate` |
| `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 warnings, 0 errors |
| README publish command, output in a scratch folder | exit 0, one file `SavegameBunker.exe` |
| `dotnet test` | not run: the only source change is a comment |
| `dotnet run` | not run: it would open the owner's data folder |

## Rows changed for D-04

None. The D-04 row written by 09-02 already says that such an archive is never reused. Changes to the page
beyond the marker: five rows about the version 1 window start with `v1:`, the "Open" table names High
Contrast, screen-reader support and Alt keys as deferred, and six rows were added (OneDrive; v1 removed with
1.0.2 as the way back; no games list; notices; reproducibility claim; LF).

## The screenshot

Light theme, default window size, captured with `PrintWindow` from the app's own window only. Eight
invented games in three groups: "Needs you" (Iron Meridian and Tidewatch changed, Lantern Road never backed
up), "Backed up" (Copper Vale, Ember Hollow, Quiet Orchard) and "No save data yet" (Paper Harbor, Starfall
Drift). Tidewatch is selected and shows four backups. "Can't check right now" is not in the picture; the
plan did not ask for it.

I looked at the picture: paths start at `S:\`, no user name, no computer name, no other window, no text cut
off.

The start rule held: one scratch script, no other instance running, the owner's data folder renamed aside,
put back and listed the same before and after, the `S:` mapping removed. The exe was the one published in
09-04; no file under `src/` had changed since.

## For the owner

- **One edit of the picture.** The status bar showed the free space of the drive behind `S:`, a real figure
  of the build machine. I removed that text and moved "Games list" left, which is how the bar looks when the
  free space is unknown.
- **Regional formats.** Dates and numbers follow the PC that took the picture (German month names, decimal
  comma) in an English README. A retake on an en-US session would change that.

## README bold texts that are not app texts

"More info → Run anyway" (Windows), "Ctrl+click" and "Shift+click" (keys and mouse), "Back up n games" (the
app's "Back up {0} games"), the download link, and lead sentences used as emphasis. Every other bold text is
a value in `Strings.resx`.

## Deviations from Plan

**1. [Rule 2] The free-space figure is taken out of the screenshot** (above), because nothing learned from
the real disk may be committed.

**2. BHV-UI-298 corrected** in `docs/wiki/behaviors/ui-shell.md`, text only, as the dispatch asked: a local
build has no `help` folder, the release download does.

**3. README additions.** The part on upgrading also says to delete `.savegamebunker` after a restore with
1.0.2, and "Good to know" names High Contrast, screen-reader support and Alt keys as not included.

## Seen, not changed

- `src/SavegameBunker.Core/Scan/KnownGamesScanner.cs` still says "(RESEARCH A7, an owner assumption to
  confirm)" in a comment. The plan's check looks for "owner to confirm" only, and D-05 names the rows of
  DECISIONS.md.
- The `Strings.resx` comments "Draft for the owner to confirm" stay, as the plan says.
- The user guide still describes version 1 and now shows the version 2 picture until 09-09 and 09-10.
- The 2.0.0 and 1.0.2 release links in README: the first works only after the owner publishes the release.

## Issues Encountered

None.

## User Setup Required

None.

## Next Phase Readiness

REL-01 and REL-02 stay open: later plans of this phase list them too.

## Self-Check: PASSED

The three task commits are ancestors of HEAD, the changed files exist and the coverage classifier reports no error.
