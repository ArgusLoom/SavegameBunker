---
type: behavior
description: "What the v1 main window does that no engine test can hold: row actions, bulk runs, busy gating, status line, startup reminder, drag and drop, theme and scaling"
last_verified: 2026-12-18
status: stable
applies_to: v1
sources:
  - src/SavegameBunker/MainWindow.xaml@v1.0.2
  - src/SavegameBunker/MainWindow.xaml.cs@v1.0.2
  - src/SavegameBunker/App.xaml.cs@v1.0.2
  - src/SavegameBunker/Themes/Strings.en.xaml@v1.0.2
  - src/SavegameBunker/Themes/Styles.xaml@v1.0.2
  - src/SavegameBunker/ViewModels/MainViewModel.cs@v1.0.2
  - src/SavegameBunker/ViewModels/GameRowViewModel.cs@v1.0.2
  - src/SavegameBunker/ViewModels/RowActionsCoordinator.cs@v1.0.2
  - src/SavegameBunker/ViewModels/GameActions.cs@v1.0.2
  - src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs@v1.0.2
  - src/SavegameBunker/ViewModels/BulkRunRules.cs@v1.0.2
  - .planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2
  - .planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2
  - SPEC.md
---

# UI behaviour of the main window

Prose blocks for the behaviour of the v1 main window that no engine test can hold. The engine pages hold what a
backup, a restore, a scan or a status check does; these blocks hold what the user sees, can press and is
prevented from doing around them. The quoted strings are v1's wording at tag `v1.0.2` and are the starting
expectation for v2, not a contract on the exact words. Every function is listed in
[feature-inventory.md](feature-inventory.md), which links here and to
[ui-dialogs.md](ui-dialogs.md). Controls are named by what they do, never by where they sit.

The v1 window is one list of games with a toolbar, a search box, a status strip and a bulk progress panel. A row
carries a tick box, the game name with a save-folder note, a file count, a size, a last-changed time, a backup
verdict and the per-game actions.

### BHV-UI-001 — Back up one game from its row
- **Given:** a game row that is not busy, a backup folder is set, and no bulk run, Refresh or backup-folder change is running
- **When:** the user presses the row's Back up button, or presses Ctrl+B while keyboard focus is on that row (the shortcut acts on the focused row, never on the ticked games)
- **Then:** the row turns busy at once and its Back up and Restore buttons disappear; the status line reads "Backing up {0}…"; on success the status line and a brief message read "Backed up {0}." and the row's verdict is checked again; on failure a blocking error dialog carries the failure text; the tick of the row is not changed
- **Evidence:** `src/SavegameBunker/ViewModels/RowActionsCoordinator.cs#L61-L108@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L321-L332@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L278@v1.0.2`, `.planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2` item 1
- **v2 coverage:** the result texts of v2 differ: a success is a snackbar with a follow-up and a failure a dialog that names the cause and the fix, see [BHV-UI-150, 151 and 153](ui-shell.md#bhv-ui-150--a-backup-ends-in-the-text-the-spec-gives-its-result-a-snackbar-or-a-dialog-that-names-the-cause-and-the-fix); a cancel is [BHV-UI-152](ui-shell.md#bhv-ui-152--cancelling-one-backup-leaves-no-new-file-and-the-row-as-it-was). The clicks are UI acceptance script

### BHV-UI-002 — Row actions are inert while something else is running
- **Given:** a bulk run (or its folder preparation), a Refresh, a backup-folder change, a first-backup folder pick or the same row's own operation is in flight
- **When:** the user presses Back up, Restore, Ctrl+B or Ctrl+R on a row
- **Then:** nothing starts: the buttons and the shortcuts share one rule and are disabled together; the row's More actions menu is also disabled while that row is busy; two different rows may back up at the same time, because only a row's own busy flag and the bulk, Refresh and folder-change states block it
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1344-L1346@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1362-L1364@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L749-L758@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L652-L659@v1.0.2`
- **v2 coverage:** v2 has no row buttons: Back up and Restore of the detail pane, Ctrl+B, Ctrl+R and every menu item share one start rule that is off while any operation runs (BHV-UI-102, BHV-UI-146, BHV-UI-159, BHV-UI-233); UI acceptance script UIA-022 and UIA-027. Superseded for "two rows may back up at the same time": v2 runs one operation at a time.

### BHV-UI-003 — The first backup asks for a backup folder
- **Given:** no backup folder is set in the games list (an empty or whitespace-only value counts as unset), and the user starts any backup (one row, Back up all changed or Back up the ticked games)
- **When:** the backup begins
- **Then:** a folder picker titled "Select the folder SavegameBunker writes backups to" opens, starting on a detected external volume when there is one (a starting suggestion only: whatever the user picks is stored, on any volume, without a warning); choosing a folder stores it and the same backup continues; cancelling shows "Backup cancelled — no backup folder chosen." and writes nothing; the other rows' verdicts are checked again against the new folder
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1742-L1786@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L171@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L279@v1.0.2`, `tests/SavegameBunker.Tests/MainViewModelTests.cs#L346-L356@v1.0.2`, [destination is the user's choice](../invariants/destination-is-the-users-choice.md)
- **v2 coverage:** v2 asks in its own dialog, "Where should backups go?", instead of the system picker (Browse… opens it), checks the folder live against every save folder, and writes it through the catalog writer; see [BHV-UI-154](ui-shell.md#bhv-ui-154--the-first-backup-asks-where-backups-should-go-stores-the-answer-with-forward-slashes-and-then-backs-up), [155](ui-shell.md#bhv-ui-155--a-backup-folder-that-overlaps-a-save-folder-cannot-be-used-and-the-text-names-both), [156](ui-shell.md#bhv-ui-156--a-games-list-changed-outside-is-never-overwritten-and-the-dialog-names-the-refused-act) and [157](ui-shell.md#bhv-ui-157--damaged-entries-and-a-failed-write-refuse-the-change-and-leave-the-file-untouched). A same-drive folder is accepted without a remark as in v1. The clicks are UI acceptance script

### BHV-UI-004 — Restore one game from its row
- **Given:** a game row that is not busy and a backup folder that is set
- **When:** the user presses the row's Restore button, or Ctrl+R while keyboard focus is on that row
- **Then:** the row turns busy at once; after the checks of BHV-UI-005 the restore picker opens (BHV-UI-048); cancelling it shows "Restore cancelled." and changes nothing; picking an archive shows "Restoring {0}…" and the three step display of BHV-UI-019, with the confirmation of BHV-UI-050 appearing once step 1 (the safety backup) has finished, before anything in the save folder changes (OD13 moves this question ahead of the safety backup in v2); the outcome is "Restored {0} from the backup you picked." or an error dialog, and the row's verdict is checked again; an unset backup folder is a named error here, never a prompt for a folder
- **Evidence:** `src/SavegameBunker/ViewModels/RowActionsCoordinator.cs#L110-L179@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L280-L281@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L326@v1.0.2`
- **v2 coverage:** v2 asks first and has no picker: Ctrl+R, the menu item "Restore newest backup…" and the Restore button of one backup in the detail pane start the question of [BHV-UI-170](ui-shell.md#bhv-ui-170--the-restore-question-leads-with-what-is-lost-names-the-backup-and-the-folder-and-enter-presses-cancel); the end is worded by [BHV-UI-172](ui-shell.md#bhv-ui-172--after-a-restore-the-window-says-which-backup-the-saves-equal-and-claims-a-safety-copy-only-when-one-exists) and [BHV-UI-174](ui-shell.md#bhv-ui-174--every-way-a-restore-can-stop-is-said-in-a-dialog-with-its-own-title-and-its-reason), and the row is checked again with the restored backup (2026-12-17).

### BHV-UI-005 — Restore is refused with a named reason before anything opens
- **Given:** the user presses Restore on a game whose backup folder is unset or unreachable, that has no backup, or whose save folder and backup folder overlap in a way restore refuses
- **When:** the Restore action starts
- **Then:** an error dialog names the reason and the game and no picker opens, checked in this order: "Can't restore {0} — no backup folder is set yet. Use Backup folder to point SavegameBunker at one."; "Can't restore {0} — the backup folder isn't available right now ({1})."; "No backups found for {0}. Back it up before you can restore."; then the two layout refusals (the save folder holds backups this app made, or the backup folder is inside the save folder). The Restore button itself stays enabled in these cases, although SPEC says it is disabled while the backup folder is unset or unreachable: the code at the tag wins
- **Evidence:** `src/SavegameBunker/ViewModels/GameActions.cs#L56-L103@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L284-L289@v1.0.2`, `SPEC.md#ui-v1-minimal@v1.0.2`
- **v2 coverage:** v2 does not open a dialog before the question: a game without a backup, with an unavailable backup folder or with a blocked layout has Restore disabled with the reason as its tooltip, and an open interrupted restore adds [BHV-UI-236](ui-shell.md#bhv-ui-236--an-open-interrupted-restore-disables-restore-of-that-game-and-never-back-up) (2026-12-17).

### BHV-UI-006 — Open a game's save folder from its menu
- **Given:** a game row with a save-folder template
- **When:** the user chooses Open save folder in the row's More actions menu
- **Then:** the resolved folder opens in Explorer and a brief message reads "Opened {0}." with the path; a template that cannot be resolved, or a folder that does not exist, gives the error "Can't find this game's save folder."; the menu is the only way to this action
- **Evidence:** `src/SavegameBunker/ViewModels/RowActionsCoordinator.cs#L181-L205@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L663-L691@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L292@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L296@v1.0.2`
- **v2 coverage:** BHV-UI-147 (view-model and platform tests); UI acceptance script UIA-011.

### BHV-UI-007 — Change a game's save folder from its menu
- **Given:** a game row that is not busy while no catalog write is in flight
- **When:** the user chooses Change save folder in the row's More actions menu
- **Then:** the Change Save Folder dialog (BHV-UI-047) opens pre-filled with the row's current template; confirming writes the games list, replaces the row with the updated game, checks that row again and shows "Save folder updated for {0}."; cancelling changes nothing; a busy row or a running catalog update gives "{0} is busy with a backup or restore — try again when it finishes." or "The games list is being updated — try again in a moment."; a failed write is reported and the row stays as it was. The action is also the repair route for a game whose save folder cannot be found
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1383-L1446@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L70-L71@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L195@v1.0.2`
- **v2 coverage:** revised by APP-07 on 2026-12-18: v2 opens the Change save folder dialog from the row menu, the pane menu and the notice of a blocked game, shows what the folder holds and refuses one that cannot be used ([BHV-UI-203](ui-shell.md#bhv-ui-203--change-save-folder-shows-what-a-folder-holds-and-refuses-one-that-cannot-be-used), [BHV-UI-204](ui-shell.md#bhv-ui-204--use-this-folder-changes-only-that-games-save-folder-and-the-game-is-backed-up-again)); the notices are [BHV-UI-200](ui-shell.md#bhv-ui-200--a-game-whose-save-folder-and-backup-folder-overlap-shows-one-notice-with-the-fix-beside-it)

### BHV-UI-008 — Remove a game from the list
- **Given:** a game row that is not busy while no catalog write is in flight
- **When:** the user chooses Remove from list in the row's More actions menu
- **Then:** a confirmation reads "Remove {0} from the list? Saves and backups stay on disk." with the buttons Remove and Cancel; declining shows "Remove cancelled." and writes nothing; confirming writes the games list, drops the row and its tick, and shows "Removed {0} from the list. Saves and backups were not deleted."; no save file and no archive is deleted; a failed write keeps the row and reports the failure
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1448-L1516@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L186-L190@v1.0.2`, `README.md@v1.0.2`
- **v2 coverage:** built (plan 08-07): the menu item asks with "Remove {0} from the list?" and the buttons Remove from list and Cancel (UI-SPEC section 9), declining says nothing, and the rest is as above; see [BHV-UI-273](ui-shell.md#bhv-ui-273--remove-from-list-asks-first-and-cancel-is-the-default), 274, 275, 276, 277 and 278. The script item UIA-010 is rewritten by plan 08-17

### BHV-UI-009 — Back up all changed games
- **Given:** every row's verdict has settled, nothing is running, and at least one game is "changed since the last backup", "never backed up" or "last backup is missing some files"
- **When:** the user presses Back up all changed
- **Then:** no confirmation appears (backup is additive); the bulk progress panel of BHV-UI-020 counts through the games in list order; a game that fails does not stop the run; the outcome is "Backed up {0}." for one game, "Backed up all {0} games." for several, or an error "Backed up {0} of {1}. Failed: {2}." with one detail line per failure; the warnings of games that succeeded with an incomplete archive are listed in the same message; the games' verdicts are checked again afterwards. The button is absent while no game qualifies and disabled while any verdict is still "Checking…"
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1518-L1534@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1595-L1649@v1.0.2`, `src/SavegameBunker/ViewModels/BulkRunRules.cs#L30-L43@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L199-L202@v1.0.2`, `.planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2` item 3
- **v2 coverage:** v2 backs up in one operation of its own: the verdict band's "Back up n games" takes the games that need a backup in list order and counts them in five words ("This run: 2 backed up · 1 already up to date · 0 blocked · 0 failed · 0 cancelled", plus "· 1 incomplete"), a failed game does not stop the run and is named in the band, and there is no confirmation; see BHV-UI-158, 160, 161, 162 and 163 in [ui-shell.md](ui-shell.md). The wording of v1's outcome sentences is not kept. The clicks are UI acceptance script

### BHV-UI-010 — Back up the ticked games
- **Given:** one or more games are ticked and the gate of BHV-UI-009 is open
- **When:** the user presses Back up (N)
- **Then:** every ticked game is backed up whatever its verdict, including ticked games the search currently hides; the button label carries the count of ticked games and the button exists only while a tick exists; the run, progress and outcome follow BHV-UI-009 with the wording "Backed up all {0} selected games." and "Backed up {0} of {1} selected. Failed: {2}."; the ticks are kept afterwards
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L392-L406@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1651-L1676@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L209-L210@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L134-L142@v1.0.2`
- **v2 coverage:** v2 puts the button in the several-games view as "Back up selected" with the size of the ticked games under it; it takes every ticked game whatever its state, hidden ones included, and the ticks stay; see [BHV-UI-162](ui-shell.md#bhv-ui-162--a-run-takes-its-games-in-list-order-the-band-says-which-one-runs-and-the-several-games-view-takes-the-same-games). Restore of several games comes with plan 07-09. The clicks are UI acceptance script

### BHV-UI-011 — Restore the ticked games from their newest backups
- **Given:** one or more games are ticked, the gate of BHV-UI-009 is open and a backup folder is set
- **When:** the user presses Restore (N)
- **Then:** no picker appears: each game is restored from its newest ordinary backup (never a safety copy and never a partial archive), one game at a time in list order, and the user is asked before each one with the "({1} of {2})" wording of BHV-UI-050; declining a game skips it and goes on; the progress reads "Restoring {0} of {1} — {2}"; the outcome is "Restored {0}." for one game, "Restored all {0} selected games." for several, "Restored {0} of {1} selected. Skipped: {2}." when games were declined, "Restored {0} of {1} selected. Failed: {2}." with detail lines when some failed, or "Restore cancelled." when every game was declined; an unset backup folder gives "Can't restore — no backup folder is set yet. Use Backup folder to point SavegameBunker at one."; a game without an ordinary backup fails with "No restorable backup for {0} — only a safety copy, or none at all."; the ticks are kept afterwards, as after Back up (N), and a ticked game that the search hides is restored too
- **Evidence:** `tests/SavegameBunker.Tests/MainViewModelBulkTests.cs#L366-L385@v1.0.2`, `src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs#L196-L281@v1.0.2`, `src/SavegameBunker/ViewModels/BulkRunRules.cs#L83-L108@v1.0.2`, `src/SavegameBunker/ViewModels/GameActions.cs#L132-L161@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L216-L222@v1.0.2`, `.planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2` item 2
- **v2 coverage:** v2 takes the selected games, not only ticked ones, through the button "Restore newest backups…" of the several-games view; the order, the questions, skip and Cancel all are [BHV-UI-176](ui-shell.md#bhv-ui-176--a-restore-of-several-games-asks-before-each-game-one-at-a-time-in-list-order-with-the-place-and-the-next-game-named) and [BHV-UI-177](ui-shell.md#bhv-ui-177--skip-leaves-one-game-and-goes-on-cancel-all-stops-the-run-and-a-failed-game-does-not-stop-it), the games left out [BHV-UI-178](ui-shell.md#bhv-ui-178--a-game-with-no-restorable-backup-or-with-an-open-interrupted-restore-is-left-out-and-named), the closing line [BHV-UI-179](ui-shell.md#bhv-ui-179--the-closing-line-follows-the-cores-rules-and-two-runs-in-a-row-do-not-mix). A v2 safety copy is an ordinary backup and can be the newest one (2026-12-17).

### BHV-UI-012 — Toolbar buttons appear and enable by state
- **Given:** the window is open in any state
- **When:** the state changes
- **Then:** Add game and Scan are disabled while a catalog update is in flight (Refresh, Backup folder, Add game, Change save folder, Remove from list, a first-backup folder pick, or the folder preparation of a bulk run), and Scan is also disabled while a scan runs; Refresh and Backup folder are disabled while any backup, restore, bulk run or one of those catalog commands runs; Back up all changed is absent while no game needs a backup and disabled while any verdict is "Checking…" or an operation runs; Back up (N) and Restore (N) are absent without a tick and disabled under the same conditions; Open the games list, Switch theme and About are always available; a running scan blocks only a second scan, so Refresh, Backup folder and the row Back up stay enabled during it, and a running backup does not block Scan
- **Evidence:** `tests/SavegameBunker.Tests/MainViewModelTests.cs#L605-L653@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L320-L360@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L986-L998@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1131@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1228@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L119-L151@v1.0.2`
- **v2 coverage:** v2 reads every start command through one gate, so Back up n games, Back up selected, Refresh and the row commands are disabled while an operation runs; see [BHV-UI-159](ui-shell.md#bhv-ui-159--while-a-bulk-run-goes-on-every-command-that-starts-something-is-disabled-and-was-told-so). The buttons that v1 hid while no game qualified are absent in the band for the same reason. Unlike v1, Find games is off while any operation runs, as Add a game is ([BHV-UI-283](ui-shell.md#bhv-ui-283--find-games-starts-only-when-it-may-and-a-second-scan-offers-no-added-game-again)). View-model test

### BHV-UI-013 — Tick games for bulk actions
- **Given:** a list of games
- **When:** the user ticks a row's tick box, or presses the select-all box in the column header
- **Then:** the tick is kept per game across a search: a game ticked while the search hid its neighbours is still ticked after the search is cleared; the header box ticks every visible game when not all are ticked and clears every visible game when all are ticked, and never touches a game the search hides; the header box itself reads the visible games only: ticked when every visible game is ticked, empty when none is (and when no game is visible), and in a mixed state in between; a Refresh, a removal, a change of a game's save folder and an Add game that moves a row to its name-order position keep the ticks of the games that remain. v1 had a defect where a tick made under a search came back unticked, fixed by committing the tick on its own checked and unchecked events
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L408-L443@v1.0.2`, `tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L220-L261@v1.0.2`, `tests/SavegameBunker.Tests/MainViewModelRowListTests.cs#L85-L99@v1.0.2`, `src/SavegameBunker/MainWindow.xaml.cs#L54-L74@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L354-L375@v1.0.2`, `SPEC.md#ui-v1-minimal@v1.0.2`
- **v2 coverage:** ticks are the multi-selection of v2 (BHV-UI-124, BHV-UI-232); UI acceptance script UIA-015. The header select-all box does not exist in v2.

### BHV-UI-014 — Search games by name
- **Given:** a list of games and the search box
- **When:** the user types
- **Then:** the list narrows as the user types, after a short pause of 150 ms, to the games whose name contains the text, ignoring case; the placeholder reads "Search games…"; clearing the box shows every game again; the search changes only what is shown: ticks, the bulk actions and the startup reminder still act on every game
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L600-L627@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L60-L66@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L161-L165@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L133@v1.0.2`
- **v2 coverage:** BHV-UI-121; UI acceptance script UIA-014.

### BHV-UI-015 — Empty states replace the list
- **Given:** the games list holds no game, or holds games and the search matches none
- **When:** the window shows the list area
- **Then:** with no games the empty list frame is hidden and the user reads "No games yet" and "Scan for games automatically, or add one yourself." with a primary Scan button and an "Add a game manually" link; with games but no match the user reads "No matches found" and "Try a different name, or clear the search box to see every game." with no buttons; the two states never show together
- **Evidence:** `src/SavegameBunker/MainWindow.xaml#L257-L274@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L700-L764@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L590-L644@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L127-L135@v1.0.2`
- **v2 coverage:** BHV-UI-143 (first run) and BHV-UI-121 (no match); UI acceptance script UIA-004 and UIA-014.

### BHV-UI-016 — Save folder facts in the game cell
- **Given:** a game row whose save folder has been checked
- **When:** the check settles
- **Then:** a second line with the game name appears only when there is something to say: "Checking…" while the check runs; "Can't find this game's save folder." in the error colour for an unresolvable template; "No saves yet" for an empty folder; "This folder is unusually large — make sure it's the right one" as a warning; "{0} path(s) could not be read and are not counted here or backed up: {1}" as a warning (unreadable subfolders, shown after startup and after every Refresh); "The save folder is also the backup folder, so {0} subfolder(s) are not counted here or backed up: {1}" as a warning; an oversized note and a left-out note on the same row are both kept; the game name carries its full text as a tooltip. What counts as found, empty or oversized is held by the status contract, not here
- **Evidence:** `src/SavegameBunker/ViewModels/GameRowViewModel.cs#L175-L238@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L376-L411@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L102-L109@v1.0.2`, `.planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2` item 3
- **v2 coverage:** BHV-UI-119 and BHV-UI-117; the notes sit in the facts of the detail pane; UI acceptance script UIA-012 and UIA-013.

### BHV-UI-017 — Backup verdict in the status cell
- **Given:** a game row whose backups have been compared with its saves
- **When:** the comparison settles
- **Then:** the cell shows one icon and one sentence, with the newest backup's age as a second line: "Up to date"; "{0} of play not backed up yet" (warning); "Last backup is missing some files" (warning); "Never backed up" (warning); "No save data yet", or "No save data right now — you can still restore" when an archive exists; "Backup folder unavailable" (error); "Checking…" while it runs; on the second line, "backed up {relative time}" appears whenever a backup exists, except that the words "backed up" are dropped when the verdict is "Up to date"; hovering the cell shows the exact time of the newest backup as `yyyy-MM-dd HH:mm`. The classification itself is held by the status contract
- **Evidence:** `src/SavegameBunker/ViewModels/GameRowViewModel.cs#L240-L290@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L450-L500@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L111-L119@v1.0.2`, `SPEC.md#ui-v1-minimal@v1.0.2`
- **v2 coverage:** BHV-UI-115 and BHV-UI-120: one state per game from one function, with its group and words; UI acceptance script UIA-012.

### BHV-UI-018 — Files, Size and Last changed columns
- **Given:** a game row with a found save folder
- **When:** the row is shown
- **Then:** the Files column shows the file count and the Size column the size in the app's one byte format; the Last changed column shows a relative time ("just now" below one minute, "1 minute ago" and "{0} minutes ago", hours, days up to 29 days, then the date as `yyyy-MM-dd`; a time in the future also shows the date) and the exact `yyyy-MM-dd HH:mm` on hover; the columns are empty for an unresolvable folder and Files shows "0" for an empty one; the list is not sortable by clicking a header
- **Evidence:** `src/SavegameBunker/MainWindow.xaml#L282-L296@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L412-L439@v1.0.2`, `src/SavegameBunker/Converters/RelativeTimeConverter.cs#L22-L50@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L88-L94@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L156-L163@v1.0.2`
- **v2 coverage:** time and size rules superseded by G5 (2026-12-17): the v1 relative time (days up to 29, then `yyyy-MM-dd`) and the size always with one decimal no longer hold in v2; see [BHV-UI-110, 111 and 112](ui-shell.md#bhv-ui-110--relative-times-follow-the-section-123-table). The columns are the facts of the detail pane and the state of the row; UI acceptance script UIA-012.

### BHV-UI-019 — A busy row shows its progress in the status cell
- **Given:** a game row whose backup or restore is running
- **When:** the row is busy
- **Then:** the row's Back up and Restore buttons disappear and the More actions menu is disabled; the status cell swaps its verdict for the progress: a small spinning ring for a backup under 50 MB, a determinate bar of bytes written for a backup of 50 MB or more, and for a restore a three-stage bar with the short step text "1/3 Safety copy", "2/3 Extracting" and "3/3 Replacing" (the full sentence "Step 1 of 3 — Writing a safety backup", "Step 2 of 3 — Extracting the backup" or "Step 3 of 3 — Swapping in the restored saves" on hover); only one of the three shows at a time; none stays visible after the operation ends, whatever its outcome
- **Evidence:** `src/SavegameBunker/MainWindow.xaml#L501-L598@v1.0.2`, `src/SavegameBunker/Themes/Styles.xaml#L105-L125@v1.0.2`, `src/SavegameBunker/ViewModels/GameRowViewModel.cs#L150-L153@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L334-L344@v1.0.2`, `.planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2` items 1 and 2
- **v2 coverage:** BHV-UI-133 and BHV-UI-242: the band shows percent, bytes, rate and time left and the row a 40 px bar; the three-stage restore bar of v1 is the band of BHV-UI-175; UI acceptance script UIA-021 and UIA-031.

### BHV-UI-020 — The bulk progress panel
- **Given:** a bulk backup or bulk restore is running
- **When:** the run moves from game to game
- **Then:** a panel with a thin determinate bar appears while the run is active and counts "Backing up {0} of {1} — {2}" or "Restoring {0} of {1} — {2}" with the current game's name (long names are cut with an ellipsis and carry the full text as a tooltip); the panel is gone before the outcome message appears; progress and outcome never share the same surface
- **Evidence:** `src/SavegameBunker/MainWindow.xaml#L219-L245@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L539-L588@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L199@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L216@v1.0.2`, `.planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2` item 3
- **v2 coverage:** v2 shows the run in the verdict band, not in a panel of its own: "Backing up 2 of 4 · name", a bar over the overall bytes with the size and the rate in the caption, and Cancel; it gives way to the run result of BHV-UI-163 when the run ends. See [BHV-UI-162](ui-shell.md#bhv-ui-162--a-run-takes-its-games-in-list-order-the-band-says-which-one-runs-and-the-several-games-view-takes-the-same-games). The look is UI acceptance script

### BHV-UI-021 — The status line and the free-space hint
- **Given:** the window is open
- **When:** anything is reported
- **Then:** the status line shows the last message (every outcome, cancellation and progress sentence goes through it) followed, after "  ·  ", by the free-space hint: the segments that currently apply, joined by " / ": "selected games need {0}" while a tick exists, "changed games need {0}" while a game needs a backup, and "{0} free in backup folder"; a segment with no known value is simply absent (an unset or unreadable backup folder, such as an unmounted drive, shows no free figure); the hint never blocks, warns about or refuses a backup; the whole line is cut with an ellipsis and shows its full text as a tooltip
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L457-L537@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L706-L736@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L224-L238@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L194-L199@v1.0.2`
- **v2 coverage:** superseded by BHV-UI-135: there is no status line; the free space is in the status bar next to the backup folder and never blocks anything; UI acceptance script UIA-016.

### BHV-UI-022 — The status strip names the games list and the backup folder
- **Given:** the window is open
- **When:** it shows the persistent facts
- **Then:** the strip shows "Games list: {file name}" with the full path as a tooltip and "Backup folder: {last folder name}" with the full resolved path as a tooltip; a backup folder that has no last segment (a drive root or a share root) shows the whole trimmed path instead of an empty name; without a backup folder it reads "Backup folder: not set" and has no tooltip; both update after Refresh, Backup folder and the first-backup folder pick
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L670-L704@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L167-L217@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L96-L99@v1.0.2`, `SPEC.md#ui-v1-minimal@v1.0.2`
- **v2 coverage:** BHV-UI-135 and BHV-UI-022 (view-model tests); UI acceptance script UIA-016.

### BHV-UI-023 — The window refuses to close while an operation runs
- **Given:** a backup, a restore, a bulk run or its folder preparation is in flight
- **When:** the user closes the window
- **Then:** the window stays open and a brief message reads "Can't close SavegameBunker while a backup or restore is running — wait for it to finish first."; closing works again as soon as the operation has ended; nothing is torn down mid-write, because restore swaps the save folder in two renames
- **Evidence:** `src/SavegameBunker/MainWindow.xaml.cs#L110-L125@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L351-L360@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L793-L797@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L297@v1.0.2`, `SPEC.md#ui-v1-minimal@v1.0.2`
- **v2 coverage:** superseded by APP-06 on 2026-12-17: v2 does not refuse every close while work runs. It asks "Stop the backup and close?" and its variants for work that can be stopped ([BHV-UI-180](ui-shell.md#bhv-ui-180--closing-the-window-asks-what-the-queues-kind-and-phase-call-for-and-every-pair-has-exactly-one-answer)), refuses only in the final step of a restore and while a recovery works ([BHV-UI-181](ui-shell.md#bhv-ui-181--in-the-final-step-of-a-restore-and-while-a-recovery-works-the-window-cannot-be-closed)), cancels once and waits at most ten seconds outside that step ([BHV-UI-182](ui-shell.md#bhv-ui-182--cancel-and-close-cancels-once-waits-for-the-end-and-a-second-close-asks-nothing), [BHV-UI-184](ui-shell.md#bhv-ui-184--the-wait-after-cancel-and-close-ends-after-ten-seconds-and-never-in-the-final-step)).

### BHV-UI-024 — The startup reminder for games with unsaved changes
- **Given:** the application has started, the first status check of every game has finished, no verdict is "Checking…", and at least one game is "changed since the last backup", "never backed up" or "last backup is missing some files"
- **When:** that moment arrives
- **Then:** one confirmation asks (wording in BHV-UI-056); Yes runs exactly what Back up all changed runs, subject to the same gate and the same first-backup folder pick; No does nothing; the question is asked at most once per session, is not asked again by a later Refresh, and is never asked when no game needs a backup or the list is empty; if a Refresh puts rows back to "Checking…" before the first check settled, the question waits until they settle; nothing is saved and nothing runs in the background; a failure of the question itself is reported as "The unsecured-changes prompt failed: {0}"
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L845-L975@v1.0.2`, `src/SavegameBunker/App.xaml.cs#L201-L208@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L121-L125@v1.0.2`, `README.md@v1.0.2`
- **v2 coverage:** superseded by APP-11 on 2026-12-17: v2 asks last in the ordered start, once per launch, after the check of every game settled, and never when an earlier dialog of the start was shown (a recovery question or the games-list report). It stores no date and a Refresh does not ask again ([BHV-UI-194](ui-shell.md#bhv-ui-194--the-startup-reminder-asks-once-last-and-only-about-games-that-are-still-open)); the backup folder checks of the band are [BHV-UI-195](ui-shell.md#bhv-ui-195--when-the-backup-folder-cannot-be-reached-the-band-offers-check-again-and-choose-backup-folder)

### BHV-UI-025 — The startup report of the games list
- **Given:** the application has loaded its games list and the window is shown
- **When:** the load outcome is reported
- **Then:** an absent list is created from a template and the status line reads "No games list found — created {0}. Add a game to get started."; a malformed list is reported inside the running window with an error dialog carrying the file's error and "The file has been left unchanged. Fix it and restart.", and the window stays usable; entries that were skipped give the status "Loaded {0} games; {1} entries skipped." and a dialog "These entries in {0} were skipped:" with one "- " line per entry; a clean list reads "No games yet.", "Loaded 1 game." or "Loaded {0} games."; a configured backup folder that cannot be reached adds the status "Backup folder '{0}' is unreachable." and a dialog, without closing anything; seeded lists and lists with problems skip that reachability check; an unset backup folder is not unreachable; startup never exits on a bad file
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L799-L843@v1.0.2`, `src/SavegameBunker/App.xaml.cs#L122-L224@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L137-L154@v1.0.2`, [absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md)
- **v2 coverage:** superseded by APP-11 on 2026-12-17: v2 shows the window first and reports in its own dialogs. Damaged entries are listed with line and reason and a "Continue with N games" button ([BHV-UI-186](ui-shell.md#bhv-ui-186--damaged-entries-are-listed-with-their-reasons-and-the-other-games-carry-on)); a list that cannot be loaded gets a centre with the reason and Refresh ([BHV-UI-187](ui-shell.md#bhv-ui-187--a-games-list-that-cannot-be-loaded-says-why-offers-open-only-for-a-malformed-one-and-shows-refresh)); the order is [BHV-UI-185](ui-shell.md#bhv-ui-185--the-window-is-shown-first-and-the-start-runs-its-steps-in-one-order). The status texts above are gone. The clicks are UI acceptance script

### BHV-UI-026 — Refresh re-reads the games list
- **Given:** no backup, restore or other command is running
- **When:** the user presses Refresh
- **Then:** the status line reads "Reloading…", the list is rebuilt from the file and every row returns to "Checking…" and then settles again, with the status line reading "Checking save folders…" meanwhile and going back to its earlier text afterwards unless something else claimed it; a malformed file is reported as at startup and the rows already on screen stay, so the user keeps a working view while fixing the file; the tick state of the remaining games is kept; the rows appear in the order of the file (the app writes it sorted by name, a hand-edited file keeps its own order until the next write)
- **Evidence:** `tests/SavegameBunker.Tests/MainViewModelRowListTests.cs#L125-L149@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1153-L1179@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1250-L1326@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L275@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L327@v1.0.2`, `.planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2` item 3
- **v2 coverage:** BHV-UI-138 and BHV-UI-147; Refresh is an item of the Settings menu; UI acceptance script UIA-017.

### BHV-UI-027 — Change the backup folder
- **Given:** no backup, restore or other command is running
- **When:** the user presses Backup folder
- **Then:** a folder picker titled "Select the folder SavegameBunker writes backups to" opens on the current backup folder; cancelling writes nothing and shows no message; choosing a folder stores it exactly as picked, on whatever volume it is, and reports "Backup folder updated. Older backups stay in {0}." or, when none was set, "Backup folder set to {0}."; nothing already backed up is moved; the free-space hint and every row's verdict are recomputed against the new folder
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1181-L1217@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L276-L277@v1.0.2`, [destination is the user's choice](../invariants/destination-is-the-users-choice.md)
- **v2 coverage:** revised by APP-08 on 2026-12-18: v2 offers Change backup folder in the Settings menu and the band, compares the new folder with the old one, and offers to copy what it lacks or to start empty ([BHV-UI-205](ui-shell.md#bhv-ui-205--change-backup-folder-is-one-command-from-the-settings-menu-the-band-the-overlap-notice-and-the-fix-of-a-failed-backup), [BHV-UI-206](ui-shell.md#bhv-ui-206--a-new-backup-folder-that-lacks-backups-is-offered-a-copy-and-cancel-changes-nothing), [BHV-UI-207](ui-shell.md#bhv-ui-207--the-comparison-is-one-queued-operation-and-an-old-folder-that-is-offline-gone-or-already-covered-switches-with-no-offer), [BHV-UI-208](ui-shell.md#bhv-ui-208--start-empty-never-touches-the-old-folder-and-switching-back-finds-the-old-backups))

### BHV-UI-028 — Open the games list in the editor
- **Given:** the games list file exists
- **When:** the user presses Open the games list
- **Then:** the file opens in the editor associated with `.json` and a brief message reads "Opened {0}."; with no associated editor it opens in Explorer with the file selected and reads "No editor is set up for this file type — opened {0} in Explorer."; a missing file reads "That path doesn't exist."; a file that is not `.json` (nor a folder) is refused with "SavegameBunker won't open this file — it isn't a games list or a folder."; any other failure reads "Could not open {0}: {1}"
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1133-L1143@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L248-L289@v1.0.2`, `src/SavegameBunker/Services/ShellOpen.cs#L35-L54@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L291-L295@v1.0.2`
- **v2 coverage:** BHV-UI-147; UI acceptance script UIA-007.

### BHV-UI-029 — Drop a save folder onto the window
- **Given:** the window is open
- **When:** the user drags something over the window and drops it
- **Then:** exactly one existing folder is accepted: the window shows a three-pixel accent border while such a payload is over it, and the border disappears when the pointer leaves or the drop happens; anything else (several items, a file, a shortcut, a missing path) gets a no-drop cursor and no border, and a drop is ignored; dropping an accepted folder opens the Add Game dialog (BHV-UI-037) with that folder in the save-folder field and the name empty; while a catalog update is running the status line reads "The games list is being updated — try again in a moment." instead
- **Evidence:** `src/SavegameBunker/MainWindow.xaml.cs#L76-L108@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1000-L1017@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L768-L778@v1.0.2`, `src/SavegameBunker/Services/DropFolder.cs#L21-L44@v1.0.2`
- **v2 coverage:** BHV-UI-268 (which payload), 269 (when it is accepted), 270 (what the window shows: a tint, a dashed accent border and a card, where v1 had a three-pixel border), 271 (the window and its cursor) and 272 (Add a game with the folder). v2 has no status line, so a drop while something runs says nothing and only shows the no-drop cursor. The real drag from Explorer stays the owner's check (UIA-039) (plan 08-06, 2026-12-23)

### BHV-UI-030 — Dark and light theme
- **Given:** the application starts
- **When:** it applies its theme, and when the user presses Switch theme
- **Then:** the window starts in the light or dark mode that Windows is set to, with the fixed green accent (a darker green in light mode so it stays readable on white); Switch theme flips it for the running session and never saves it, so the next start follows Windows again; switching repaints without a visible flash of the window frame; the window uses the Mica backdrop; the button's tooltip reads "Switch between light and dark for this session"
- **Evidence:** `src/SavegameBunker/App.xaml.cs#L41-L120@v1.0.2`, `src/SavegameBunker/App.xaml.cs#L160-L169@v1.0.2`, `src/SavegameBunker/MainWindow.xaml.cs#L20-L28@v1.0.2`, `README.md@v1.0.2`, `.planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2` item 4
- **v2 coverage:** BHV-UI-113 and BHV-UI-114: v2 follows Windows at start and while it runs; UI acceptance script UIA-052. The session switch is the three entries Follow Windows, Light and Dark of the Settings menu instead of one button that flips: [BHV-UI-294](ui-shell.md#bhv-ui-294--the-settings-menu-offers-follow-windows-light-and-dark-and-checks-the-one-in-place) (the checked entry), [BHV-UI-295](ui-shell.md#bhv-ui-295--a-chosen-theme-is-applied-at-once-and-follow-windows-takes-the-windows-setting-back) (the switch) and [BHV-UI-296](ui-shell.md#bhv-ui-296--the-theme-choice-is-not-saved) (never saved); UIA-053 (plan 08-13, 2026-12-23).

### BHV-UI-031 — The window stays usable at 125 and 150 percent
- **Given:** Windows is set to a larger text size or display scale, up to 150%
- **When:** the main window and every dialog are opened
- **Then:** nothing is clipped or pushed out of the window: toolbar labels, the row actions, the status cell and each dialog's buttons stay readable and reachable; v1 states the promise as "readable at Windows text sizes up to 150%"; one measured constraint is recorded in the code: the row action column is 128 px wide because 104 px pushed the More actions button outside the window at the minimum width of 1000
- **Evidence:** `README.md@v1.0.2`, `docs/userguide/en/docs/reference/keyboard-shortcuts.md@v1.0.2`, `CHANGELOG.md@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L599-L610@v1.0.2`
- **v2 coverage:** every dialog, [BHV-UI-258](ui-shell.md#bhv-ui-258--at-125-and-150-percent-a-dialog-keeps-its-title-and-its-buttons-in-view-and-its-middle-scrolls), and the menus and the suggestion popup, [BHV-UI-301](ui-shell.md#bhv-ui-301--the-menus-and-the-suggestion-popup-stay-on-the-screen-with-every-entry-whole-at-125-and-150-percent), at 1.0, 1.25 and 1.5 in both themes, in the form plan 08-02 kept: a layout transform on the window's content and on the root of a popup (plan 08-15, 2026-12-23). The zones of the main window and real Windows text scaling of the whole window stay the owner's check (UIA-051).

### BHV-UI-032 — Window title and size
- **Given:** the application is started
- **When:** the window opens
- **Then:** it opens centred on the screen at 1000 by 500 and cannot be made smaller; the title reads "SavegameBunker {version} — Your save games, safely backed up" with the build's informational version trimmed at any "+", or "SavegameBunker — Your save games, safely backed up" when no version can be read; the title bar carries the app icon
- **Evidence:** `src/SavegameBunker/MainWindow.xaml#L1-L32@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L646-L668@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L20-L22@v1.0.2`
- **v2 coverage:** BHV-UI-244 (title bar) and BHV-UI-220 (place and size); UI acceptance script UIA-001 and UIA-062.

### BHV-UI-033 — Tooltips on the toolbar and the row buttons
- **Given:** the pointer rests on a toolbar button or a row button
- **When:** the tooltip delay passes
- **Then:** a one-sentence tooltip says what the button does, because a two-word label cannot: Scan "Look for save folders of known games on this PC and add the ones you pick"; Add game "Add a game by name and save folder — you can also drop a save folder onto this window"; Refresh "Re-read the games list file and check every save folder again"; Open the games list "Open the games list file in your editor to change it by hand"; Backup folder "Choose where new backups are written — existing backups are not moved"; Back up all changed "Back up every game whose saves changed since its last backup, or that has none yet"; Back up (N) "Back up every game you ticked, including ones hidden by the search"; Restore (N) "Restore every game you ticked from its newest backup — asks before each one"; About "About SavegameBunker — version, build date and the user guide"; the row Back up button "Back up this game's saves now (Ctrl+B)"; the row Restore button "Restore this game's saves from a backup you pick (Ctrl+R)"; the More actions button "More actions"
- **Evidence:** `src/SavegameBunker/Themes/Strings.en.xaml#L51-L64@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L178-L182@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L46-L151@v1.0.2`, `CHANGELOG.md@v1.0.2`
- **v2 coverage:** BHV-UI-128 and BHV-UI-142 (tooltips of the pane, the backups and the disabled entries); UI acceptance script UIA-050.

### BHV-UI-034 — High Contrast support
- **Given:** Windows is running a dark High Contrast theme when the application starts
- **When:** the window opens
- **Then:** v1 follows the system palette instead of its own colours: the accent comes from the system's HotTrack colour, hover and press backgrounds are left to the theme, the Mica backdrop is off and Switch theme is hidden; a light High Contrast scheme is not supported and still gets a dark window (documented limitation); a change of the Windows setting while the app runs is not followed
- **Evidence:** `src/SavegameBunker/App.xaml.cs#L143-L159@v1.0.2`, `src/SavegameBunker/App.xaml.cs#L226-L258@v1.0.2`, `src/SavegameBunker/MainWindow.xaml.cs#L15-L18@v1.0.2`, `CHANGELOG.md@v1.0.2`
- **v2 coverage:** deferred (the owner deferred High Contrast support from the rebuild, 2026-12-07)

### BHV-UI-035 — Screen-reader support
- **Given:** a screen reader is running
- **When:** it reads the main window
- **Then:** v1 gives every toolbar button, row button and progress element an accessible name that is the clean label without an access-key underscore: "Add game", "Scan", "Refresh", "Open the games list", "Backup folder", "Back up all changed", "Back up", "Restore", "Switch theme", "About", "More actions", "Working on this game"; the visible label may differ from the name (the Back up (N) and Restore (N) buttons are named "Back up" and "Restore" without the count)
- **Evidence:** `src/SavegameBunker/MainWindow.xaml#L46-L151@v1.0.2`, `src/SavegameBunker/MainWindow.xaml#L521-L556@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L36-L49@v1.0.2`
- **v2 coverage:** deferred (the owner deferred screen-reader support from the rebuild, 2026-12-07)

### BHV-UI-036 — Alt access keys on the toolbar
- **Given:** the main window has keyboard focus
- **When:** the user presses Alt and then a letter
- **Then:** v1 presses the matching toolbar button: Add game (A), Scan (S), Refresh (R), Open the games list (O), Backup folder (F), Back up (B), Restore (T) and About (U), each with its letter underlined; Back up all changed and Switch theme have no access key and show no underline; v1 checked this by hand on the keyed and unkeyed buttons
- **Evidence:** `src/SavegameBunker/Themes/Strings.en.xaml#L36-L49@v1.0.2`, `docs/userguide/en/docs/reference/keyboard-shortcuts.md@v1.0.2`, `.planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2` item 2
- **v2 coverage:** deferred (the owner deferred Alt access keys from the rebuild, 2026-12-07)

### BHV-UI-058 — Which note a game's row shows when several apply
- **Given:** a game row whose save folder check has settled and more than one note under the game name could apply
- **When:** the check settles
- **Then:** a note about paths that could not be read wins over every other note: it replaces "This folder is unusually large — make sure it's the right one" and replaces "No saves yet" (an empty folder with unreadable paths still shows "0" in the Files column), turns the row to the warning colour, and names at most five of the paths, then "and {n} more" ("a, b, c, d, e, and 2 more"), keeping names outside ASCII intact; the note about subfolders left out because the backup folder sits inside the save folder is shown only when no path was unreadable, and then it is added after the oversized note rather than replacing it, so an oversized folder with left-out subfolders shows both sentences; a folder with no problem and no size warning shows no note at all
- **Evidence:** `tests/SavegameBunker.Tests/GameRowViewModelTests.cs#L182-L243@v1.0.2`, `src/SavegameBunker/ViewModels/GameRowViewModel.cs#L170-L236@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L102-L109@v1.0.2`, `.planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2` item 3
- **v2 coverage:** BHV-UI-119 (one computed note, unreadable paths win); UI acceptance script UIA-013.

### BHV-UI-059 — A chosen backup folder is stored as picked, with forward slashes
- **Given:** the user picks a backup folder, at the first backup or with Backup folder, whose path has backslashes and characters outside ASCII
- **When:** the pick is stored
- **Then:** the games list holds the path exactly as picked except that every backslash is written as a forward slash (forward slashes are valid separators in every catalog path, and doubled backslashes are JSON's one real hand-editing hazard); characters outside ASCII survive a reload unchanged; the folder is stored whatever starting folder the picker suggested, on any volume, and the backup that asked for it then writes its archive there
- **Evidence:** `tests/SavegameBunker.Tests/MainViewModelTests.cs#L357-L398@v1.0.2`, `src/SavegameBunker/ViewModels/CatalogSession.cs#L144-L170@v1.0.2`, [destination is the user's choice](../invariants/destination-is-the-users-choice.md)
- **v2 coverage:** BHV-UI-154 (first backup) and BHV-UI-205 (change); the folder is stored with forward slashes; UI acceptance script UIA-019 and UIA-008.

### BHV-UI-060 — Edits to the games list are refused while the list cannot be trusted
- **Given:** the games list could not be re-read after a Refresh because it became malformed, or another program or another running copy changed the file since this window loaded it, or the game to add has an id that is already in the list
- **When:** the user adds a game, adds ticked scan results, changes a game's save folder, removes a game or changes the backup folder
- **Then:** nothing is written and the file stays byte for byte as it was: after a failed re-read every one of these edits gives "The games list could not be re-read, so nothing can be saved right now. Fix the file and Refresh first." and the games loaded earlier stay on screen; a file changed on disk since the load gives "The games list changed on disk since it was loaded — possibly by another running copy of SavegameBunker. Nothing was saved. Refresh and try again."; an id that exists already, in any letter case, gives "Nothing was added — already in your list under the same save-folder name: {0}." and the list keeps its single entry; the window's own successful write never makes its next write look like a foreign change; two edits started together both succeed, one after the other
- **Evidence:** `tests/SavegameBunker.Tests/CatalogSessionTests.cs#L36-L225@v1.0.2`, `src/SavegameBunker/ViewModels/CatalogSession.cs#L83-L260@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L69@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L144-L145@v1.0.2`, [absent is not the same as malformed](../invariants/absent-versus-malformed-catalog.md)
- **v2 coverage:** BHV-UI-156 and BHV-UI-157; UI acceptance script UIA-060.
