---
phase: 08-remaining-ui
plan: 18
subsystem: ui
tags: [wpf, gate, ui-review, uat, real-app]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: "Every Phase 8 surface as built (08-01 to 08-17)"
provides:
  - "Gate numbers of Phase 8 and a look at the real app"
  - "08-UI-REVIEW.md, with its defects fixed or listed for the owner"
  - "08-UAT.md, 25 owner steps, every result pending"
affects: [08-owner-acceptance]

requirements: [APP-13, APP-14]
requirements-completed: [APP-13, APP-14]
plan_head_before: 34753c5847feee458c8857f99e97d0e2168faafd
plan_head_after: 5b714bd63e4f6dec747b36ae55b10c37447d29c8
commits: 13
actuals:
  tokens: 32600
  tasks: 2
  commits: 13

key-files:
  created:
    - .planning/phases/08-remaining-ui/08-UAT.md
    - .planning/phases/08-remaining-ui/08-UI-REVIEW.md
  modified:
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/DetailView.xaml
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/AboutView.xaml
    - src/SavegameBunker.App/Views/KnownGameNameBox.xaml
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/DeleteBackupFlow.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-acceptance-script.md

key-decisions:
  - "Both delete refusals name the same next step, to close the app and start it again, because an unfinished restore and an unreadable record are only looked after at the start"
  - "The status bar takes the backup folder from the read of the games list; the free space follows with the check"
  - "The theme entries stay checkable for UI Automation; only the box behind the check mark is made see-through"

duration: about 2.5 h
completed: 2026-12-23
---

# Phase 8 Plan 18: Gate, UI review and the owner's file Summary

**The Phase 8 gate is green (V2 355 of 358), the UI review's defects are fixed red-first, and 08-UAT.md is ready. Task 3 is open: only the owner can accept Phase 8.**

## Tasks

| Task | State | Commits |
|------|-------|---------|
| 1 Gate and real app | done | `1c7d433`, `8ff4345`, `53a33ef`, `3909864` (orchestrator) |
| 2 UI review and owner file | done | `de2791c` (orchestrator, review), `06a07fa`, `b3dc403`, `6b013ff`, `35fe891`, `4212b24`, `0e940d1`, `5ad1c69`, `5b714bd` |
| 3 Owner accepts Phase 8 | **open** | none |

## Gate

Last run at `0e940d1`, Release:

- Build: 0 warnings, 0 errors.
- Solution tests: Acceptance (V2) 421 passed, 6 skipped of 427; V1 349 passed, 25 skipped of 374; App 1349 passed, 8 skipped of 1357; Core 1492 passed, 22 skipped of 1514; 0 failed.
- Skip check: 3672 results, 3611 passed, 61 skipped, 0 failed; V2 355 of 358.
- Linux leg: 1941 results, 1822 passed, 119 skipped, 0 failed; V2 316 of 358.
- Wiki lint: 0 errors, 0 warnings.

The commits after `0e940d1` change wiki and planning files only.

**CI:** green for `53a33ef` and for `1c2d7c5`, which holds every fix of the UI review, and for `d3a80e2`, which holds the fixes of the code review (both jobs).

Failures met on the way, all fixed: two races in App tests (`1c7d433`, `8ff4345`), and one binding error that my own first tooltip trigger caused when a delete button left the pane (`0e940d1`).

## Review findings

| # | Finding | Outcome |
|---|---------|---------|
| 1 | Highlighted suggestion had no accent bar | `b3dc403` |
| 2 | Disclosure rows had no visible focus style | `b3dc403` |
| 3 | Buttons that are off gave no reason | `6b013ff`, `0e940d1` |
| 4 | Errors without an icon | `b3dc403` |
| 5 | Delete refusals named no next step | `4212b24`; UIA-035 updated. SPEC.md does not quote these texts |
| 6 | "Theme" was a disabled entry | `6b013ff` |
| 7 | Three check boxes for one choice | `6b013ff` (one check mark, still checkable) |
| 8 | A game in the list was faded as a whole | `b3dc403` |
| 9 | Spacing off the scale | delete question only, `4212b24`; the other values are an owner item (section 2) |
| 10 | Delete button off looked nearly on | `6b013ff` (40 percent opacity) |
| 11 | Phase 8 texts not in section 16 | owner item (section 16), listed in 08-UAT.md |
| 12 | "Already in your list" without names | owner item (section 10) |
| 13 | "Could not open ..." wording | owner item (section 9) |

The review's gap of 20 in the delete question measured 32 in the window test; it is 8 now.

## My own findings from Task 1

1. **Selection lost after a backup.** Fixed for the key path in `3909864`. Loop repeated, see below.
2. **Status bar said no backup folder during recovery.** Cause: the folder came only with the check of the games, which recovery holds back. Fixed in `35fe891`.
3. **Time in brackets in the recovery question.** It is the time the restore began, so it is right, but it reads like the backup's time. Owner item (UI-SPEC section 9).
4. **Delete button off looked on.** Same as review 10.
5. **"0,0 KB" for 5 bytes.** Left: UI-SPEC section 12.3 asks for KB with one decimal. Owner item.

## Real app check

Temp games lists, save folders and backup folders only; 1000 x 500; both themes.

**Backup loop after the fix:** 24 rounds, 12 with the Back up button and 12 with Ctrl+B, selection lost 0 times, one new backup in every round. Each round changed a save file, chose Refresh, waited 7 s, then pressed. The button was a real mouse click at the centre of the pane's Back up button, found through UI Automation by its name. In 16 rounds (8 and 8) the Alpha row was clicked about 1 s before; in the other 8 (4 and 4) the row was not clicked and the selection held from the round before.

**Seen on the changed surfaces:** the accent bar and the grey name in the suggestion list; the error icon on a refused name; the Theme caption and the single check mark; the 8 px gap in the delete question; the status bar with the folder while the recovery question was open; the "can't be deleted right now" refusal with its new sentence; the delete button greyed while off; the busy tooltips of delete, Add game and Find games during a 1 GB backup.

The app settings files were put back byte for byte, what the check created was removed, and the temp data was deleted.

**Not checked in the real app:** the drive-offline tooltip; the error icons of the PCGamingWiki and guide failures (they need a browser or guide that fails); the focus frame of the Find games rows; the locked-restore refusal after its text change; a drag from Explorer; the PCGamingWiki and guide links; Cancel on a running scan; 125 percent and Windows text size; a live Windows theme change; the folder pickers; Change save folder; UIA-043.

## Decisions Made

See `key-decisions`. One new string: `AddGame_Busy`, in the shape of the existing Find games and delete busy texts, a draft for the owner.

## Deviations from Plan

**1. [Rule 1 - Bug] Two races in App tests** - found by the gate, `1c7d433`, `8ff4345`.

**2. [Rule 1 - Bug] Binding error from the new delete tooltip** - found by the gate, `0e940d1`.

**3. [Rule 3 - Blocking] A style on `ui:SymbolIcon` based on the library style hung the About test.** The icon's visibility is bound through a converter instead. Not committed in the hanging form.

## Observations for later

- "Change save folder" shows its problem line in red without an icon. It is older than Phase 8 and was not in the review.
- At the smallest window size the Settings menu reaches past the window's right edge. It stays on the screen.

## Code review

`08-REVIEW.md`: no critical finding, 2 warnings, 3 notes. It ran before the owner's steps, so its fixes do not call for a second acceptance.

| Finding | Outcome |
|---------|---------|
| WR-01 one pick that overlaps the backup folder stopped the whole Find games write | fixed: it is left out and named |
| WR-02 a listed folder with a trailing slash was not "In your list" | fixed |
| IN-01 Add game could say "Added" and store nothing | fixed |
| IN-02 the shortcuts act on a game in a folded group | owner item, 08-UAT.md step 25 |
| IN-03 a delete without rights was worded as "could not be opened" | fixed |
| Not confirmed: dragging over rows after `3909864` | tried with a real mouse on the test window: the same before and after, a drag selects no further rows |

## Known Stubs

None.

## Task 3: owner acceptance

The owner went through `08-UAT.md` on 2026-12-27 and 2026-12-28 and accepted Phase 8 with "confirm". 23 of 26 results are pass or confirm, 3 are fail or change; all of
these were fixed during the walk-through at the owner's request.

| Commit | Change |
|--------|--------|
| `6080ded` | Browse with forward slashes, one report for a repeated failure, Esc outside the dialog content, a refused folder under a picked suggestion |
| `088e998` | the PCGamingWiki link of Add a game always opens the search and never changes the form (owner decision, differs from v1) |
| `089b792` | "Couldn't open ..." and the wording of the recovery question |

G-08-4 (the Esc key of the owner has no effect, cause not found) and G-1 (design overloaded) were closed by the owner.

## Self-Check: PASSED

The 13 commits named above are ancestors of HEAD, and 08-UAT.md and 08-UI-REVIEW.md exist. The Task 2 verify command passed: 25 results pending, none pass or fail, wiki lint 0/0.
