---
type: page
description: "Manual acceptance script for the v2 UI, one item per function, derived from the feature inventory and v1 UAT"
last_verified: 2026-12-09
status: stable
applies_to: v2
---

# UI acceptance script

The manual script that proves the rebuilt window does everything v1 did. Every active function of the
[feature inventory](feature-inventory.md) is covered by at least one item; the wiki lint checks that in both
directions (an item that names an unknown FI ID, and an active FI ID that no item names). The three functions the
owner deferred on 2026-12-07 (High Contrast, screen-reader support and Alt access keys) have no item, and a
deferred function never appears in a **Covers** line.

The steps are derived from the prose blocks of [ui-main-window.md](ui-main-window.md) and
[ui-dialogs.md](ui-dialogs.md) and from the two v1 UAT files (`01-UAT.md` items 1 to 3 and `02-UAT.md` items 2, 3,
6 and 8, read at tag `v1.0.2`). The engine behaviour behind each step lives in the engine pages the inventory links.

## How to run it

- Run the items in order. Each item states its own **Precondition**, so the order is a convenience and an item can
  be run alone.
- Describe every step by what it does ("start a backup of Alpha"), never by where a control sits. A step names a
  control by its label only to say which function to use.
- The expected texts are the v1 strings at tag `v1.0.2`, written as a starting point. v2 may reword one only
  through a SPEC change; a reworded string is a reviewed change to this page, not a failure of the item. `{0}` marks
  a value the tester reads off the screen.
- An item passes when every **Expected** line holds. Record the build, the date, the item and the result for each.

## Test data

Build this once and keep a pristine copy. Before every item, reset to the pristine copy, so no item depends on what
an earlier one left behind: the games list file, the three save folders and the backup folder.

- **Backup folder:** an empty folder on a local drive, named in the games list as `backupRoot`.
- **Alpha:** a save folder with several files. Alpha has two backups (an older and a newer one), and a file in the save
  folder was changed after the newer backup, so its verdict is "changed since the last backup".
- **Bravo:** a save folder with several files that has never been backed up.
- **Charlie:** a game whose save folder does not exist.
- **Heavy** (only items that say so): a fourth game whose save folder holds at least 50 MB of data that does not
  compress, so a backup of it takes long enough to watch and shows a byte bar.
- The games are listed in name order: Alpha, Bravo, Charlie (Delta, Heavy and added games sort in between by name).

With this data a clean start reads "Loaded 3 games.", and two games (Alpha and Bravo) need a backup.

## Startup

### UIA-001 — Window title, size and icon
- **Covers:** FI-041
- **Precondition:** the three-game test data; the application is not running.
- **Steps:**
  1. Start the application against the test catalog.
  2. Try to make the window smaller than it opened.
- **Expected:** the window opens centred on the screen at 1000 by 500 and cannot be made smaller. The title reads
  "SavegameBunker {version} — Your save games, safely backed up" with the version trimmed at any "+" (when no version
  can be read the title is "SavegameBunker — Your save games, safely backed up"). The title bar carries the app icon
  (BHV-UI-032).

### UIA-002 — The startup reminder, declined
- **Covers:** FI-025
- **Precondition:** the three-game test data; the application is not running.
- **Steps:**
  1. Start the application and wait until every game's verdict has settled.
  2. Answer the question that appears with Cancel.
  3. Press Refresh and wait until the verdicts settle again.
- **Expected:** one confirmation reads "2 games have changes not backed up yet — back up now?" with the buttons "Back up
  now" and "Cancel". Cancel does nothing: no backup starts and no archive is written. The question does not appear again
  after Refresh in the same session (BHV-UI-024, BHV-UI-056).

### UIA-003 — The startup reminder, accepted
- **Covers:** FI-025, FI-008
- **Precondition:** the three-game test data; the application is not running.
- **Steps:**
  1. Start the application and wait for the question.
  2. Answer it with "Back up now".
- **Expected:** exactly what Back up all changed does (UIA-024): Alpha and Bravo are backed up, Charlie is not, and no
  second confirmation appears. If no backup folder were set, the folder picker of UIA-019 would open first
  (BHV-UI-024).

## Games list file

### UIA-004 — An absent games list is created from a template
- **Covers:** FI-026, FI-034
- **Precondition:** start the application with a games list path that does not exist yet.
- **Steps:**
  1. Start the application.
  2. Read the status line and the list area.
  3. Use the "Add a game manually" link, then cancel the dialog that opens.
- **Expected:** the window opens, never exits on a missing file, and the file now exists as a commented template. The
  status line reads "No games list found — created {0}. Add a game to get started." The list area is replaced by "No
  games yet" and "Scan for games automatically, or add one yourself." with a primary Scan button and the link "Add a
  game manually". The link opens the Add Game dialog, and cancelling it reads "Add game cancelled." (BHV-UI-025,
  BHV-UI-015, BHV-UI-037).

### UIA-005 — A malformed games list is reported and left alone
- **Covers:** FI-026, FI-038
- **Precondition:** the three-game test data with the games list edited by hand so that it is not valid JSON. Keep a
  copy of the broken file.
- **Steps:**
  1. Start the application.
  2. Close the error dialog and try Refresh and Add game.
  3. Compare the games list file with the kept copy.
- **Expected:** an error dialog titled "SavegameBunker" carries the file's error and "The file has been left unchanged.
  Fix it and restart.", and the window stays usable. The games list file is byte for byte the kept copy (BHV-UI-025,
  BHV-UI-054).

### UIA-006 — Skipped entries and an unreachable backup folder are reported
- **Covers:** FI-026, FI-028
- **Precondition:** the three-game test data with one entry that has no id added to the games list; in a second run,
  `backupRoot` set to a path on a drive that is not mounted.
- **Steps:**
  1. Start the application with the first catalog and read the status line and the dialog.
  2. Start it with the second catalog and read the status line, the dialog and the verdict of every game.
- **Expected:** first run: the status line reads "Loaded 3 games; 1 entries skipped." and a dialog "These entries in {0}
  were skipped:" lists the entry on a "- " line. Second run: the status line reads "Backup folder '{0}' is
  unreachable." with a dialog, nothing closes, and every game's verdict reads "Backup folder unavailable" in the error
  colour (BHV-UI-025, BHV-UI-017).

### UIA-007 — Open the games list in the editor
- **Covers:** FI-019
- **Precondition:** the three-game test data; an editor is associated with `.json` files.
- **Steps:**
  1. Use Open the games list.
- **Expected:** the games list file opens in the associated editor and a brief message reads "Opened {0}." With no
  associated editor the file opens in Explorer with the file selected and the message reads "No editor is set up for
  this file type — opened {0} in Explorer." (BHV-UI-028).

### UIA-008 — Change the backup folder
- **Covers:** FI-020
- **Precondition:** the three-game test data; a second empty folder on the same drive as the save folders.
- **Steps:**
  1. Use Backup folder and cancel the picker.
  2. Use Backup folder again and choose the second folder.
- **Expected:** the picker is titled "Select the folder SavegameBunker writes backups to" and opens on the current backup
  folder. Cancelling writes nothing and shows no message. Choosing the second folder is accepted without any warning,
  although it is on the save data's own volume, and reads "Backup folder updated. Older backups stay in {0}." Nothing
  already backed up is moved, the status strip and the free-space hint now name the new folder, and every game's
  verdict is checked again against it (BHV-UI-027, BHV-UI-059).

### UIA-009 — Change a game's save folder
- **Covers:** FI-006
- **Precondition:** the three-game test data; a folder holding one file that Charlie should use.
- **Steps:**
  1. Open Charlie's More actions menu and choose Change save folder.
  2. Read the dialog, then cancel it.
  3. Open it again, use Browse… and pick the prepared folder, then confirm.
- **Expected:** the dialog is titled "Change Save Folder — Charlie" and opens pre-filled with Charlie's current path
  template, with the live check reading "Folder does not exist yet" (not an error). Cancel or Escape changes nothing.
  Browse… opens a picker titled "Select the game's save folder" and writes the picked folder into the field as a path
  template; the check reads "Checking…" and then "1 file, {size}". The confirm button reads "Update folder". The
  status line reads "Save folder updated for Charlie.", Charlie's row is checked again and now shows its files, and
  Charlie's name and backups are untouched (BHV-UI-007, BHV-UI-047, BHV-UI-040, BHV-UI-041).

### UIA-010 — Remove a game from the list
- **Covers:** FI-007, FI-039
- **Precondition:** the three-game test data; Charlie is ticked.
- **Steps:**
  1. Choose Remove from list in Charlie's More actions menu and answer Cancel.
  2. Choose it again and answer Remove.
  3. Look at the save folders and the backup folder on disk.
- **Expected:** the confirmation reads "Remove Charlie from the list? Saves and backups stay on disk." with the buttons
  "Remove" and "Cancel". Cancel shows "Remove cancelled." and writes nothing. Remove shows "Removed Charlie from the
  list. Saves and backups were not deleted.", the row and its tick disappear, and no save file and no archive is
  deleted (BHV-UI-008, BHV-UI-055).

### UIA-011 — Open a game's save folder
- **Covers:** FI-005
- **Precondition:** the three-game test data.
- **Steps:**
  1. Choose Open save folder in Alpha's More actions menu.
  2. Choose Open save folder in Charlie's More actions menu.
- **Expected:** Alpha's save folder opens in Explorer and a brief message reads "Opened {0}." with the path. Charlie gives
  the error "Can't find this game's save folder." The menu is the only way to this action (BHV-UI-006).

## Status of each game

### UIA-012 — Each game shows its note, verdict and counts
- **Covers:** FI-027, FI-028, FI-029
- **Precondition:** the three-game test data; the application just started.
- **Steps:**
  1. Watch the rows from the moment the window opens until every verdict has settled.
  2. Rest the pointer on Alpha's verdict and on its last-changed time.
  3. Read the rows of Alpha, Bravo and Charlie.
- **Expected:** every row reads "Checking…" first and then settles. Alpha: no note under the name, the verdict "{0} of play
  not backed up yet" in the warning colour with "backed up {relative time}" on a second line, a file count, a size and a
  relative last-changed time; the hover on the verdict shows the newest backup's time as `yyyy-MM-dd HH:mm` and the
  hover on the last-changed time shows its exact `yyyy-MM-dd HH:mm`. Bravo: the verdict "Never backed up" in the warning
  colour with no second line. Charlie: the note "Can't find this game's save folder." in the error colour, the Files,
  Size and Last changed columns empty and the verdict "No save data yet". The list cannot be sorted by clicking a
  column header (BHV-UI-016, BHV-UI-017, BHV-UI-018).

### UIA-013 — A note for paths that could not be read
- **Covers:** FI-027
- **Precondition:** the three-game test data; in Bravo's save folder a subfolder whose read permission is denied to your
  user (01-UAT item 3).
- **Steps:**
  1. Start the application and read Bravo's row.
  2. Press Refresh twice and read the row after each.
  3. Back up Bravo.
- **Expected:** Bravo's name cell shows "1 path(s) could not be read and are not counted here or backed up: {path}" in the
  warning colour after startup and after each Refresh, replacing any other note. The backup succeeds and its message
  carries the matching warning that the path is NOT in the backup. The other rows are unchanged (BHV-UI-016,
  BHV-UI-058).

### UIA-014 — Search narrows the list by name
- **Covers:** FI-012, FI-034
- **Precondition:** the three-game test data.
- **Steps:**
  1. Read the search box before typing.
  2. Type "BRA", wait a moment, then clear the box.
  3. Type "zzz".
- **Expected:** the box shows the placeholder "Search games…". After a short pause (about 150 ms) only Bravo is listed,
  whatever the letter case. Clearing shows every game again. "zzz" replaces the list with "No matches found" and "Try a
  different name, or clear the search box to see every game." with no buttons (BHV-UI-014, BHV-UI-015).

### UIA-015 — Ticks are kept per game, across a search
- **Covers:** FI-011
- **Precondition:** the three-game test data.
- **Steps:**
  1. Tick Alpha. Type "bra" so only Bravo is visible.
  2. Press the select-all box in the column header.
  3. Clear the search box and read the three tick boxes and the header box.
  4. Press the header box twice more.
  5. Press Refresh.
- **Expected:** the header box only touches visible games, so step 2 ticks Bravo and leaves Charlie alone. After step 3
  Alpha and Bravo are ticked, Charlie is not, and the header box is in the mixed state. The first press ticks every
  visible game, the second clears them all. A Refresh keeps the ticks of the games that remain (BHV-UI-013).

### UIA-016 — The status line and the status strip
- **Covers:** FI-032, FI-033
- **Precondition:** the three-game test data; settled verdicts.
- **Steps:**
  1. Read the status line and the status strip, and rest the pointer on each fact in the strip.
  2. Tick Bravo and read the status line again.
  3. Start a second run with no backup folder set and read the strip and the status line.
- **Expected:** the strip shows "Games list: {file name}" with the full path as a tooltip and "Backup folder: {last folder
  name}" with the full resolved path as a tooltip. The status line ends, after "  ·  ", with the free-space hint,
  joined by " / ": "changed games need {0}" while a game needs a backup, "selected games need {0}" while a tick
  exists and "{0} free in backup folder". Without a backup folder the strip reads "Backup folder: not set" with no
  tooltip, and no free figure is shown. The hint never blocks, warns about or refuses a backup (BHV-UI-021,
  BHV-UI-022).

### UIA-017 — Refresh re-reads the games list
- **Covers:** FI-018
- **Precondition:** the three-game test data; Alpha is ticked; while the application runs, add a game "Delta" to the games
  list file by hand.
- **Steps:**
  1. Press Refresh and watch the rows and the status line.
  2. Break the games list file so it is no longer valid JSON and press Refresh again.
- **Expected:** the status line reads "Reloading…", the list is rebuilt, every row returns to "Checking…" and settles again
  while the status line reads "Checking save folders…" and then returns to its earlier text. Delta appears, Alpha
  stays ticked, and the rows follow the order of the file. With the broken file the problem is reported as at startup,
  the rows already on screen stay and the file is not touched (BHV-UI-026).

### UIA-018 — Toolbar buttons appear and enable by state
- **Covers:** FI-035
- **Precondition:** Alpha and Bravo each have a backup newer than their last change (nothing needs a backup); Charlie
  has none.
- **Steps:**
  1. Look at the toolbar with no game ticked.
  2. Tick Alpha, then tick Bravo.
  3. Change a file in Bravo's save folder and press Refresh.
- **Expected:** with nothing needing a backup, Back up all changed is absent. Without a tick, Back up (N) and Restore (N)
  are absent. With a tick they appear with the count ("Back up (1)", then "Back up (2)"). After Refresh the changed game
  makes Back up all changed appear, and it is disabled while any verdict reads "Checking…". Open the games list, Switch
  theme and About are available in every state (BHV-UI-012).

## Backup

### UIA-019 — The first backup asks for a backup folder
- **Covers:** FI-020, FI-001
- **Precondition:** the three-game test data with `backupRoot` removed from the games list; two runs.
- **Steps:**
  1. Start a backup of Bravo and cancel the folder picker.
  2. Start a backup of Bravo again and choose a folder.
- **Expected:** the picker is titled "Select the folder SavegameBunker writes backups to" and may start on a detected
  external volume (a starting suggestion only). Cancelling shows "Backup cancelled — no backup folder chosen." and
  writes nothing. Choosing a folder stores it exactly as picked (backslashes written as forward slashes), the same
  backup continues and writes its archive there, and every other game's verdict is checked again against the new
  folder. No warning appears for any chosen folder (BHV-UI-003, BHV-UI-059).

### UIA-020 — Back up one game
- **Covers:** FI-001
- **Precondition:** the three-game test data; Bravo is ticked.
- **Steps:**
  1. Start a backup of Bravo from its row and watch the row.
  2. Put the keyboard focus on Alpha's row and press Ctrl+B.
- **Expected:** Bravo's row turns busy at once, its Back up and Restore buttons disappear, and the status line reads
  "Backing up Bravo…". On success the status line and a brief message read "Backed up Bravo.", the verdict is checked
  again and settles on "Up to date", and Bravo's tick is unchanged. Ctrl+B acts on the focused row only: Alpha is
  backed up and the ticked Bravo is not touched again (BHV-UI-001).

### UIA-021 — A large backup shows a byte bar
- **Covers:** FI-030
- **Precondition:** the three-game test data plus Heavy; the verdicts have settled.
- **Steps:**
  1. Start a backup of Heavy and watch its status cell until it finishes.
  2. Start a backup of Bravo and watch its status cell.
- **Expected:** Heavy's status cell swaps its verdict for a determinate bar of bytes written, which moves during the write
  and is gone when the backup ends. Bravo, under 50 MB, shows a small spinning ring instead. Only one of the
  indicators shows at a time and none stays visible after the operation ends, whatever its outcome (BHV-UI-019,
  01-UAT item 1).

### UIA-022 — Busy gating during one backup
- **Covers:** FI-035
- **Precondition:** the three-game test data plus Heavy; the verdicts have settled.
- **Steps:**
  1. Start a backup of Heavy.
  2. While it runs, look at Heavy's row, then try Ctrl+B on it.
  3. While it still runs, try Refresh, Backup folder, Back up all changed and Scan.
  4. While it still runs, start a backup of Bravo from its row.
- **Expected:** the running operation is Heavy's backup. While it runs, Heavy's Back up and Restore buttons are gone, its
  More actions menu is disabled and Ctrl+B does nothing. Refresh, Backup folder and Back up all changed are disabled.
  Scan stays available, because a running backup does not block it. Bravo's backup starts, because two different rows
  may back up at the same time (BHV-UI-002, BHV-UI-012).

### UIA-023 — The window refuses to close while a backup runs
- **Covers:** FI-036
- **Precondition:** the three-game test data plus Heavy.
- **Steps:**
  1. Start a backup of Heavy and close the window while it runs.
  2. Wait for the backup to finish and close the window again.
- **Expected:** the running operation is Heavy's backup. The window stays open and a brief message reads "Can't close
  SavegameBunker while a backup or restore is running — wait for it to finish first." After the backup has ended, closing
  works (BHV-UI-023).

## Bulk runs

### UIA-024 — Back up all changed
- **Covers:** FI-008, FI-031
- **Precondition:** the three-game test data (Alpha changed, Bravo never backed up).
- **Steps:**
  1. Press Back up all changed and watch the window until the run ends.
- **Expected:** no confirmation appears. A thin determinate progress panel counts "Backing up 1 of 2 — Alpha", then "Backing
  up 2 of 2 — Bravo" in list order, and is gone before the outcome message appears. The outcome reads "Backed up all 2
  games." Charlie, which needs no backup, is not backed up. The verdicts are checked again, both games now read "Up to
  date" and Back up all changed disappears (BHV-UI-009, BHV-UI-020; 02-UAT item 3 for the large-game bar when Heavy is added).

### UIA-025 — Back up the ticked games, including hidden ones
- **Covers:** FI-009
- **Precondition:** the three-game test data; Alpha ticked.
- **Steps:**
  1. Type "bra" in the search box, tick Bravo, and read the label of the Back up (N) button.
  2. Press Back up (N).
- **Expected:** the label carries the count of every ticked game, including Alpha who is hidden by the search: "Back up
  (2)". Both games are backed up whatever their verdicts, the outcome reads "Backed up all 2 selected games." and the
  ticks are kept afterwards (BHV-UI-010).

### UIA-026 — A bulk backup with one failed game
- **Covers:** FI-009, FI-038
- **Precondition:** the three-game test data; Bravo and Charlie ticked.
- **Steps:**
  1. Press Back up (2).
- **Expected:** Bravo is backed up and the run goes on to Charlie, which fails because its save folder does not exist. An
  error dialog titled "SavegameBunker" with one OK button reads "Backed up 1 of 2 selected. Failed: Charlie" with one
  "- " line of detail for Charlie. No progress panel stays visible and no row stays busy (BHV-UI-010, BHV-UI-054).

### UIA-027 — Busy gating during a bulk run
- **Covers:** FI-035
- **Precondition:** the three-game test data plus Heavy, so the run is long enough to watch.
- **Steps:**
  1. Press Back up all changed.
  2. While the run is active, try the Back up and Restore buttons and Ctrl+B and Ctrl+R on any row.
  3. While it is still active, try Refresh, Backup folder and Back up all changed.
- **Expected:** the running operation is the bulk backup. While it runs, every row's Back up and Restore buttons and both
  shortcuts do nothing, Refresh, Backup folder, Back up all changed, Back up (N) and Restore (N) are disabled, and the
  status cell of the current game shows its own progress. When the run ends everything is available again (BHV-UI-002,
  BHV-UI-012, BHV-UI-020).

### UIA-028 — Restore the ticked games, one question per game
- **Covers:** FI-010
- **Precondition:** Alpha and Bravo each have an ordinary backup; Alpha and Bravo are ticked, in that order.
- **Steps:**
  1. Press Restore (2).
  2. Confirm the question for Alpha and decline the one for Bravo.
- **Expected:** no restore picker appears: each game is restored from its newest ordinary backup, one at a time in list
  order. Before each, a question reads "Restore Alpha (1 of 2) from the backup from {relative age}?" and the progress reads
  "Restoring 1 of 2 — Alpha". The outcome reads "Restored 1 of 2 selected. Skipped: Bravo." and the ticks are kept
  (BHV-UI-011, BHV-UI-050).

### UIA-029 — Restore the ticked games, every question declined
- **Covers:** FI-010
- **Precondition:** Alpha and Bravo each have an ordinary backup and are ticked (01-UAT item 2).
- **Steps:**
  1. Press Restore (2) and decline both questions.
- **Expected:** the questions come once per game in list order, the panel reads "Restoring {0} of {1} — {2}", nothing in a save
  folder changes, the outcome reads "Restore cancelled." and every row's verdict settles afterwards with no bar left
  visible (BHV-UI-011, BHV-UI-020).

### UIA-030 — Restore the ticked games, one without an ordinary backup
- **Covers:** FI-010
- **Precondition:** Alpha has an ordinary backup; Bravo has none; both are ticked.
- **Steps:**
  1. Press Restore (2) and confirm the question for Alpha.
- **Expected:** Alpha is restored and Bravo fails with "No restorable backup for Bravo — only a safety copy, or none at all."
  as a detail line. The outcome reads "Restored 1 of 2 selected. Failed: Bravo" in an error dialog (BHV-UI-011).

## Restore

### UIA-031 — Restore one game from its row
- **Covers:** FI-002, FI-030
- **Precondition:** the three-game test data; the three save folders hold content you can tell apart from the older
  backup of Alpha.
- **Steps:**
  1. Start a restore of Alpha from its row and pick its older backup in the list.
  2. Read the question and confirm it, watching Alpha's status cell.
  3. Repeat with the keyboard focus on Alpha's row and Ctrl+R, and cancel at the list.
- **Expected:** the row turns busy at once. A question reads "Restore Alpha from the backup from {relative age}?" with the
  buttons "Restore" and "Cancel", followed by "This will replace everything in {0} with that backup." In v2 the question
  comes before anything is written (OD13); v1 asked after its safety backup, so the safety line ("Your current saves
  were backed up first, just in case.") is worded by the v2 SPEC. The status cell shows a three-stage bar with "1/3 Safety
  copy", "2/3 Extracting" and "3/3 Replacing", each with its full sentence on hover ("Step 1 of 3 — Writing a safety
  backup" and so on). The outcome reads "Restored Alpha from the backup you picked." and Alpha's save folder holds the
  older backup's files. Ctrl+R opens the same list, and cancelling it reads "Restore cancelled." (BHV-UI-004,
  BHV-UI-019, BHV-UI-050; 01-UAT item 1).

### UIA-032 — The restore list shows the backups
- **Covers:** FI-003
- **Precondition:** the three-game test data (Alpha has two backups); in a second run Bravo has exactly one.
- **Steps:**
  1. Start a restore of Alpha and read the list. Select nothing and try the Restore button.
  2. Select a backup, then close the list with Escape.
  3. Start a restore of Bravo and read the header.
- **Expected:** the title reads "Restore — Alpha" and the header "2 backups available, newest first". Each row shows a delete
  button, the archive's size, its time as `yyyy-MM-dd HH:mm` with the relative time after "  ·  ". The Restore button
  is enabled only while a row is selected and no delete is pending. Escape closes the list and no restore starts. For
  Bravo the header reads "1 backup available". The v1 tag "· safety backup" has no source in v2 (OD15) and is not
  expected (BHV-UI-048).

### UIA-033 — Declining the restore question changes nothing
- **Covers:** FI-002
- **Precondition:** the three-game test data (Alpha has two backups); a note of the content of Alpha's save folder.
- **Steps:**
  1. Start a restore of Alpha, pick a backup and answer Cancel at the question.
- **Expected:** the status line reads "Restore cancelled.", the row is not busy any more and Alpha's save folder is unchanged
  (BHV-UI-050).

### UIA-034 — A restore is refused with a named reason
- **Covers:** FI-002, FI-038
- **Precondition:** the three-game test data; run the three cases one after the other, resetting between them: Bravo
  (never backed up); Alpha with `backupRoot` removed; Alpha with `backupRoot` on an unmounted drive.
- **Steps:**
  1. Press Restore on the game of the case.
- **Expected:** an error dialog names the reason and the game, and no list opens: "No backups found for Bravo. Back it up
  before you can restore." / "Can't restore Alpha — no backup folder is set yet. Use Backup folder to point SavegameBunker
  at one." / "Can't restore Alpha — the backup folder isn't available right now ({1})." The Restore button itself stays
  enabled in these cases (BHV-UI-005).

### UIA-035 — Delete one backup from the restore list
- **Covers:** FI-004, FI-039
- **Precondition:** the three-game test data (Alpha has two backups).
- **Steps:**
  1. Start a restore of Alpha and press the delete button of the older backup, then answer Cancel with a real click.
  2. Press the same delete button again and answer Delete (02-UAT item 8).
- **Expected:** a confirmation reads "Delete this archive permanently? This deletes the ZIP file on disk." with the buttons
  "Delete" and "Cancel". It appears inside the restore list window, in front of it, and both answers can be given with a
  real click while the list is open. Cancel keeps the archive. Delete removes exactly that file and exactly that row,
  the header reads "1 backup available" and a selection on the deleted row is cleared (BHV-UI-049).

## Scan and add a game

### UIA-036 — Add a game by name and save folder
- **Covers:** FI-013
- **Precondition:** the three-game test data; a folder with one file named "Delta saves".
- **Steps:**
  1. Open Add game and read the dialog. Try to use the window behind it.
  2. Type the name "***", then "alpha", then "Delta"; leave the save folder blank, then use Browse… and pick "Delta
     saves".
  3. Press Add. Repeat the dialog once more and press Cancel.
- **Expected:** the dialog has a Name field, a Save Folder field with Browse…, a button for looking the name up on
  PCGamingWiki, and the buttons "Add" (the default) and "Cancel". The window behind is not usable while it is open. Add
  stays disabled while the name or the folder is blank and while a message shows: nothing is said for an empty name,
  "***" reads "SavegameBunker couldn't turn that name into a save-folder name — add a letter or number to it.", and
  "alpha" reads "A game with a very similar name is already in your list. Try a slightly different name." Browse… opens a
  picker titled "Select the game's save folder". The folder check reads "Checking…" and then "1 file, {size}". Add
  writes the games list, the new row appears in name order (not at the end), the status reads "Added Delta." and its
  checks run. Cancel writes nothing and reads "Add game cancelled." (BHV-UI-037, BHV-UI-039, BHV-UI-040, BHV-UI-041).

### UIA-037 — Suggestions while typing a game name
- **Covers:** FI-014
- **Precondition:** the three-game test data; the name of a game that the known-games table holds, and the name of one
  whose save folder template another table entry shares.
- **Steps:**
  1. In the Add Game dialog type the first letters of the known game and move through the list with Down and Up.
  2. Press Escape, type again and take a suggestion with Enter.
  3. Take the shared-template game and then edit its name.
- **Expected:** a list of up to 8 suggestions opens for the field, earliest match first and then by name; a blank field shows
  none. Down and Up stop at the ends, Escape closes the list, Enter takes the highlighted suggestion and fills the
  name and the save folder. A name that equals a table entry exactly fills the folder by itself but never replaces a
  folder the user typed. The shared title shows "This save folder is also used by 1 other known game — a backup of this
  entry will contain its saves too." (or "{0} other known games … their saves too.") and Add stays enabled; the note
  disappears when the name is edited (BHV-UI-038, BHV-UI-042).

### UIA-038 — Look up a game on PCGamingWiki
- **Covers:** FI-015
- **Precondition:** the Add Game dialog is open.
- **Steps:**
  1. With the Name field blank, read the PCGamingWiki button and rest the pointer on it.
  2. Type the exact name of a known game with a save folder you typed yourself, and press the button.
  3. Type the name "Zzyzx Test" and press the button.
- **Expected:** with a blank name the button is disabled and its tooltip reads "Find game on PCGamingWiki". An exact name
  fills the form as a suggestion does, replaces the typed folder and opens no browser. The unknown name opens the
  default browser on a PCGamingWiki search for the trimmed name with the space escaped. No message appears either way
  (BHV-UI-043).

### UIA-039 — Start adding a game by dropping its save folder
- **Covers:** FI-016
- **Precondition:** the three-game test data; a folder, a file and a second folder in Explorer.
- **Steps:**
  1. Drag the folder over the window and look at the window and the pointer, then move it off again.
  2. Drop the folder on the window.
  3. Cancel the dialog, then drag the file, and then both folders together, over the window.
- **Expected:** while one existing folder is over the window it shows a three-pixel accent border, which disappears when the
  pointer leaves or the drop happens. The drop opens the Add Game dialog with the folder in the Save Folder field and
  the name empty. A file, or two items, shows the no-drop cursor and no border, and a drop is ignored (BHV-UI-029).

### UIA-040 — Find known games: list the hits and add the ticked ones
- **Covers:** FI-017
- **Precondition:** the three-game test data; the save folders of two known games that are not in the catalog exist on
  this machine, each with at least one file.
- **Steps:**
  1. Press Scan. While it runs, try a second Scan, Refresh, Backup folder and a row's Back up.
  2. Read the Find games window. Untick one hit, press All, then None, then tick two hits again.
  3. Confirm.
- **Expected:** the status line reads "Scanning…" while the folders are probed; the window stays usable, a second scan cannot
  start, and Refresh, Backup folder and the row Back up stay enabled. The Find games window reads "2 folders with save
  data found", and each hit shows the game name, its resolved folder (full path on hover), "1 file" or "{0} files" and the
  size, with its tick box ticked at the start. All ticks every hit, None clears them, and the confirm button reads
  "Add ({n})" with the ticked count and is disabled at zero. Confirming adds the ticked games in one write in name
  order, with the status "Added {0} games." (BHV-UI-044, BHV-UI-046, BHV-UI-012).

### UIA-041 — Find known games: cancel and add nothing
- **Covers:** FI-017
- **Precondition:** as UIA-040.
- **Steps:**
  1. Press Scan and press Cancel in the Find games window.
  2. Press Scan, press None and confirm.
- **Expected:** the first run reads "Scan cancelled." and the second reads "Nothing selected — nothing added." No game is
  added in either (BHV-UI-046).

### UIA-042 — Find known games: what the scan left out
- **Covers:** FI-017
- **Precondition:** the three-game test data; a known title whose save folder template another table entry shares, with
  its folder present, and a known title that is already in the games list (add an entry with that title's stored id to the catalog).
- **Steps:**
  1. Press Scan and read the lines under the hit list.
  2. Press Details, then press it again.
- **Expected:** a line reads "1 title skipped: shared folder" and a line reads "1 already in your games list"; each line
  appears only when its count is above zero. Details is enabled only while shared titles were skipped, and opens and
  closes a list of the skipped titles' names (BHV-UI-045).

### UIA-043 — Find known games: nothing found
- **Covers:** FI-017
- **Precondition:** a machine or profile where no known game has a save folder.
- **Steps:**
  1. Press Scan and read the window.
- **Expected:** the header and the list area both read "No known games with save data found on this machine." and the confirm
  button is disabled (BHV-UI-044).

## Dialogs and messages

### UIA-044 — A success is a brief message, not a dialog
- **Covers:** FI-037
- **Precondition:** the three-game test data.
- **Steps:**
  1. Back up Bravo and watch the surface that reports the result.
  2. Use Backup folder and cancel the picker.
- **Expected:** the status line takes the text and a brief message titled "SavegameBunker" in the success style shows it for
  about four seconds and disappears by itself; it needs no click and never blocks the window. The cancelled picker writes
  the status line only and shows no message (BHV-UI-053).

### UIA-045 — A failure is a blocking dialog
- **Covers:** FI-038
- **Precondition:** the three-game test data.
- **Steps:**
  1. Start a backup of Charlie from its row.
  2. Read the dialog and try to use the window behind it.
- **Expected:** the status line takes the failure text and a dialog titled "SavegameBunker" shows it with one OK button, drawn
  inside the window that raised it and not as a system message box; the failure names the missing save folder. Several
  failures queue and show one after another. Every failed action gives visible feedback, never silence (BHV-UI-054).

### UIA-046 — A confirmation only agrees through its named button
- **Covers:** FI-039
- **Precondition:** the three-game test data.
- **Steps:**
  1. Choose Remove from list on Charlie and close the question with Escape.
  2. Repeat and close it with the window's own close button.
- **Expected:** the dialog titled "SavegameBunker" has two buttons, the one named for the act ("Remove") and "Cancel", and only
  the first agrees. Any other way of closing counts as no: "Remove cancelled." and Charlie stays in the list
  (BHV-UI-055).

### UIA-047 — An unexpected failure is reported and the app stays up
- **Covers:** FI-040
- **Precondition:** a build with a diagnostic hook that raises an unhandled error on the UI thread and one that faults an
  unawaited background task. v1 had none, so the v2 build must provide it; if the build lacks the hook this item is
  recorded as blocked, not passed.
- **Steps:**
  1. Raise the unhandled UI-thread error.
  2. Raise the faulted background task.
- **Expected:** an error dialog reads "Something went wrong while carrying out that action." (and "…while finishing something in
  the background."), followed by the innermost error message (or "No further detail was given."), followed by
  "SavegameBunker is still running. Check that the last thing you did came out the way you expected before carrying
  on." The application does not close and shows no stack frame (BHV-UI-057).

### UIA-048 — The About window
- **Covers:** FI-023
- **Precondition:** the application is running.
- **Steps:**
  1. Use About, read the window and try to resize it.
  2. Close it with the Close button, then open it again and close it with Escape.
- **Expected:** a fixed-size window titled "About SavegameBunker" shows the app icon, "SavegameBunker", the tagline "Your save
  games, safely backed up.", the sentence "SavegameBunker copies your PC game saves to a folder you choose and puts them
  back with a couple of clicks. No account, nothing to install.", and the line "Version {0}  ·  Built {1}  ·  ©
  ArgusLoom" (an unknown part is left out together with its separator), a link "Open the user guide" and a Close
  button, which is both the default and the cancel button (BHV-UI-051).

### UIA-049 — Open the user guide from About
- **Covers:** FI-024
- **Precondition:** the About window is open; run once with the offline guide next to the executable and once without it.
- **Steps:**
  1. Use "Open the user guide".
- **Expected:** with the offline guide, it opens in the browser in the language Windows runs in (English or German) and a
  brief message reads "Opened the user guide." Without it, the online guide opens and the message reads "Opened the online
  user guide — no offline copy was found next to the SavegameBunker executable." A failure reads "Could not open the
  user guide: {0}" in an error dialog. The message and the dialog appear inside the About window (BHV-UI-052).

## Scaling and theme

### UIA-050 — Tooltips on the toolbar and the row buttons
- **Covers:** FI-042
- **Precondition:** the three-game test data; Alpha is ticked so every toolbar button is present.
- **Steps:**
  1. Rest the pointer on each toolbar button, on a row's Back up and Restore buttons and on its More actions button, and
     wait for the tooltip.
- **Expected:** each shows a one-sentence tooltip: Scan "Look for save folders of known games on this PC and add the ones you
  pick"; Add game "Add a game by name and save folder — you can also drop a save folder onto this window"; Refresh
  "Re-read the games list file and check every save folder again"; Open the games list "Open the games list file in
  your editor to change it by hand"; Backup folder "Choose where new backups are written — existing backups are not
  moved"; Back up all changed "Back up every game whose saves changed since its last backup, or that has none yet";
  Back up (N) "Back up every game you ticked, including ones hidden by the search"; Restore (N) "Restore every game you
  ticked from its newest backup — asks before each one"; About "About SavegameBunker — version, build date and the user
  guide"; the row Back up "Back up this game's saves now (Ctrl+B)"; the row Restore "Restore this game's saves from a
  backup you pick (Ctrl+R)"; More actions "More actions" (BHV-UI-033).

### UIA-051 — The window stays usable at 125 and 150 percent
- **Covers:** FI-043
- **Precondition:** the three-game test data plus Heavy; Windows display scale or text size set to 125%, then to 150%.
- **Steps:**
  1. At each setting, open the main window at its minimum size and look at the toolbar, a row and the status cell.
  2. At each setting, open every dialog: Add Game, Change Save Folder, the restore list, the Find games window and About.
- **Expected:** nothing is clipped or pushed out of the window: toolbar labels, the row actions, the status cell and each
  dialog's buttons stay readable and reachable, including the More actions button at the minimum width of 1000
  (BHV-UI-031).

### UIA-052 — The theme follows Windows at start
- **Covers:** FI-021
- **Precondition:** Windows set to dark; then to light. The application is not running.
- **Steps:**
  1. Start the application with Windows in dark mode and look at the window.
  2. Close it, set Windows to light and start it again.
- **Expected:** the window starts in the mode Windows is set to, with the fixed green accent (a darker green in light mode so
  it stays readable on white) and the Mica backdrop (BHV-UI-030).

### UIA-053 — Switch between dark and light for the session
- **Covers:** FI-022
- **Precondition:** the application is running; Windows is set to dark.
- **Steps:**
  1. Rest the pointer on Switch theme, then press it.
  2. Close the application and start it again.
- **Expected:** the tooltip reads "Switch between light and dark for this session". The window flips to light without a visible
  flash of the window frame. The choice is not saved: the next start follows Windows again (BHV-UI-030).
