---
type: page
description: "Manual acceptance script for the v2 UI, one item per function, derived from the feature inventory, v1 UAT and the v2 UI-SPEC as built in Phase 7"
last_verified: 2026-12-18
status: stable
applies_to: v2
---

# UI acceptance script

The manual script that proves the rebuilt window does everything v1 did, and what v2 added. Every active function of the
[feature inventory](feature-inventory.md) is covered by at least one item; the wiki lint checks that in both
directions (an item that names an unknown FI ID, and an active FI ID that no item names). The three functions the
owner deferred on 2026-12-07 (High Contrast, screen-reader support and Alt access keys) have no item, and a
deferred function never appears in a **Covers** line.

Phase 7 built the shell, so the items below describe the v2 window as built: a verdict band on top, the grouped game
list and the detail pane in the middle, the status bar with the Settings menu at the bottom. An item marked **Phase 8**
describes a surface that is visible in the window but disabled with the tooltip "Not available yet" (Add game, Find
games, drop a folder, Remove from list, the theme entries, deleting one backup) or not built yet. It keeps the v1
steps and texts of its function as the starting point and is rewritten when Phase 8 builds the surface; it is not run
before then.

The steps are derived from [06-UI-SPEC.md](../../../.planning/phases/06-design/06-UI-SPEC.md) and from the behaviour
entries of [ui-shell.md](ui-shell.md), and from the two v1 UAT files (`01-UAT.md` items 1 to 3 and `02-UAT.md` items 2, 3,
6 and 8, read at tag `v1.0.2`) for the functions v2 keeps. The engine behaviour behind each step lives in the engine
pages the inventory links.

## How to run it

- Run the items in order. Each item states its own **Precondition**, so the order is a convenience and an item can
  be run alone.
- Describe every step by what it does ("start a backup of Alpha"), never by where a control sits. A step names a
  control by its label only to say which function to use.
- The expected texts are the texts of `Strings.resx` as built. A text that no decision worded is a draft in section 16 of
  the UI-SPEC and the owner confirms or rewords it at acceptance; a reworded string is a reviewed change to this
  page, not a failure of the item. `{0}` marks a value the tester reads off the screen. A date or number is never
  compared with a literal: read it off the screen in the form the window uses for the machine's culture.
- An item passes when every **Expected** line holds. Record the build, the date, the item and the result for each.
- Check each new dialog and state in both themes (the theme follows Windows; switch Windows between dark and light) and
  at the smallest window size, 1000 by 500: it must be readable and its buttons reachable without scrolling the title
  out of view.

## Test data

Build this once and keep a pristine copy. Before every item, reset to the pristine copy, so no item depends on what
an earlier one left behind: the games list file, the settings file, the three save folders and the backup folder. Start
the application with the games list path as its argument so the real `games.json` is never touched.

- **Backup folder:** an empty folder on a local drive, named in the games list as `backupRoot`.
- **Alpha:** a save folder with several files. Alpha has two backups (an older and a newer one), and a file in the save
  folder was changed after the newer backup, so its state is "Changed".
- **Bravo:** a save folder with several files that has never been backed up ("Never backed up").
- **Charlie:** a game whose save folder does not exist ("No saves yet").
- **Heavy** (only items that say so): a fourth game whose save folder holds at least 50 MB of data that does not
  compress, so a backup of it takes long enough to watch and shows a byte bar.
- The list shows the games in the groups "Needs you" (Alpha, Bravo), "No save data yet" (Charlie) and, once a game is
  backed up, "Backed up"; inside a group the games are in name order.

With this data a clean start settles on the band title "2 games have play that isn't backed up" with the button "Back up 2
games", and the caption says that Charlie has no save data yet.

## Startup

### UIA-001 — Window title, size and icon
- **Covers:** FI-041
- **Precondition:** the three-game test data; the application is not running; no settings file.
- **Steps:**
  1. Start the application against the test catalog.
  2. Try to make the window smaller than it opened.
- **Expected:** the window opens centred on the screen at 1200 by 760 (smaller if the screen is smaller) and cannot be made
  smaller than 1000 by 500. The title bar carries the app icon and reads "SavegameBunker {version}", where the version
  is the one the About dialog shows; the taskbar title is the bare name "SavegameBunker" (BHV-UI-244, BHV-UI-032).

### UIA-002 — The startup reminder, declined
- **Covers:** FI-025
- **Precondition:** the three-game test data; the application is not running; no interrupted restore.
- **Steps:**
  1. Start the application and wait until the band has settled and every game has its state.
  2. Read the question that appears, then answer it with "Not now".
  3. Press Refresh in the Settings menu and wait until the games are checked again.
- **Expected:** one question, the last of the start, is titled "2 games have play that isn't backed up". It says "These games
  changed since their last backup, or were never backed up.", lists Alpha and Bravo with the size of their save data in a
  box that scrolls after about six rows, and adds "About {size} · {free} free on {drive}". The buttons are "Back up 2 games"
  (the accent button, which Enter presses) and "Not now". Not now does nothing: no backup starts and no archive is
  written. The question does not appear again after Refresh in the same launch, and it is asked again at the next launch
  because nothing about it is stored (BHV-UI-194, BHV-UI-024, BHV-UI-056).

### UIA-003 — The startup reminder, accepted
- **Covers:** FI-025, FI-008
- **Precondition:** the three-game test data; the application is not running.
- **Steps:**
  1. Start the application and wait for the question.
  2. Answer it with "Back up 2 games".
- **Expected:** exactly what the band's button does (UIA-024): after the dialog has closed, Alpha and Bravo are backed up in
  list order and Charlie is not. No second confirmation appears. If no backup folder were set, the folder question of
  UIA-019 would come first (BHV-UI-194).

### UIA-054 — The start asks in one order
- **Covers:** FI-025, FI-026
- **Precondition:** the three-game test data; an interrupted restore of Alpha exists (see UIA-056) and the games list has one
  damaged entry (an entry without an id); the application is not running.
- **Steps:**
  1. Start the application and watch the window from the first frame.
  2. Answer each dialog in turn.
- **Expected:** the main window is visible behind the dialogs from the start, and the list is filled and usable before the
  last check of the games has ended (search and selection work while the band says "Checking your games…"). The
  dialogs come one at a time and each waits for the previous one to close: first the question about the interrupted
  restore (UIA-056), then the report of the damaged entry (UIA-006), then, only if neither appeared, the reminder. With
  both an interrupted restore and a damaged entry present, no reminder is asked at all. The leftover notices of earlier
  restores (UIA-057) are never a dialog (BHV-UI-185, BHV-UI-194, BHV-UI-230).

## Games list file

### UIA-004 — An absent games list is created from a template
- **Covers:** FI-026, FI-034
- **Precondition:** start the application with a games list path that does not exist yet.
- **Steps:**
  1. Start the application.
  2. Read the window and the status bar.
  3. Read the two buttons of the centre message and rest the pointer on each.
- **Expected:** the window opens, never exits on a missing file, and the file now exists as a commented template. There is no
  band and no list: the centre shows the icon, "Keep your game saves safe", "SavegameBunker looks for the games it knows
  on this PC. You choose which ones to back up.", the buttons "Find games on this PC" and "Add a game manually…", and the
  hint "You can also drop a save folder onto this window." Both buttons are disabled with the tooltip "Not available
  yet" until Phase 8. The status bar names the file: "Games list: {file name}" (BHV-UI-143, BHV-UI-142, BHV-UI-022).

### UIA-005 — A malformed games list is reported and left alone
- **Covers:** FI-026, FI-038
- **Precondition:** the three-game test data with the games list edited by hand so that it is not valid JSON. Keep a
  copy of the broken file.
- **Steps:**
  1. Start the application.
  2. Read the dialog, close it, and read the centre of the window.
  3. Compare the games list file with the kept copy, and look for new files beside it.
- **Expected:** a dialog titled "The games list couldn't be loaded" carries the file's error ("The games list {0} isn't a valid games
  list, so SavegameBunker left it unchanged. Fix it in the editor, then choose Refresh.") and the button "Open games
  list" (offered for a malformed file only). The window stays usable and its centre says why and offers Refresh with
  "Fix the problem, then choose Refresh. SavegameBunker has not changed the file." The games list file is byte for byte the kept
  copy and no copy or temporary file appears beside it (BHV-UI-187, BHV-UI-054).

### UIA-006 — Skipped entries and an unreachable backup folder are reported
- **Covers:** FI-026, FI-028
- **Precondition:** the three-game test data with one entry that has no id added to the games list; in a second run,
  `backupRoot` set to a path on a drive that is not mounted; in a third run, `backupRoot` set to a folder that does not exist
  on a connected drive.
- **Steps:**
  1. Start the application with the first catalog and read the dialog.
  2. Start it with the second catalog and read the band, the status bar and the state of every game.
  3. Start it with the third catalog and read the band and the status bar.
- **Expected:** first run: a dialog titled "Some games couldn't be loaded" reads "1 entry in {file} is damaged and was skipped:",
  lists the entry as "line {n} — the id is missing", then "The other 3 games loaded normally." and "{file} was left as it is, and
  SavegameBunker won't change it until the damaged entries are fixed." The default button is "Continue with 3 games", and
  the file is unchanged. Second run: the band reads "Can't check your games right now" with "Backup drive {0} isn't connected.
  Connect it, or choose another backup folder." and the buttons "Choose backup folder…" and "Check again", the status bar
  shows "Drive not connected" in the error colour, every game reads "Can't check" in the list, and nothing closes. Third
  run: the band says "The backup folder {0} isn't there. A backup creates it, or choose another backup folder." — a missing
  folder on a connected drive is not a missing drive (BHV-UI-186, BHV-UI-195, BHV-UI-137, BHV-UI-135).

### UIA-007 — Open the games list in the editor
- **Covers:** FI-019
- **Precondition:** the three-game test data; an editor is associated with `.json` files.
- **Steps:**
  1. Use "Open games list in editor" in the Settings menu.
  2. Repeat on a machine, or with the association removed, where no editor is set up for `.json`.
- **Expected:** the games list file opens in the associated editor. With no associated editor the folder opens in Explorer with the file
  selected and a message reads "No editor is set up for this file type — opened {0} in Explorer." A file that no longer
  exists says so in the red text of the status bar and nothing opens. No file other than a folder or a `.json` file is ever started
  (BHV-UI-147, BHV-UI-028).

### UIA-008 — Change the backup folder
- **Covers:** FI-020
- **Precondition:** the three-game test data; a second empty folder on the same drive as the save folders.
- **Steps:**
  1. Read the caption at the top of the Settings menu, then use "Change backup folder…" and cancel the picker.
  2. Use it again, choose the second folder and answer the offer that follows with "Start empty".
  3. Use it once more and choose the folder that is already the backup folder.
- **Expected:** the Settings menu starts with the caption "Backups go to {current folder}". The picker is titled "Choose the backup
  folder"; cancelling writes nothing and shows no message. The second folder is accepted without any warning, although it
  is on the save data's own volume. "Start empty" shows "Backups now go to {new}. Your earlier backups are still in {old};
  switch back to restore from them." Nothing already backed up is moved, the status bar and the caption now name the new
  folder, and every game is checked again against it (all three now read "Never backed up" or "No saves yet"). The
  current folder is answered with "{0} is already your backup folder." and nothing is compared (BHV-UI-205, BHV-UI-208,
  BHV-UI-135, BHV-UI-027).

### UIA-009 — Change a game's save folder
- **Covers:** FI-006
- **Precondition:** the three-game test data; a folder holding one file that Charlie should use.
- **Steps:**
  1. Open Charlie's menu (right-click) or the "more" menu of its detail pane and choose "Change save folder…".
  2. Read the dialog, then cancel it.
  3. Open it again, use "Browse…" and pick the prepared folder, then confirm. Repeat with a folder that is the backup folder or
     contains it.
- **Expected:** the dialog is titled "Change save folder for Charlie". It shows the current save folder with its problem and a "New save
  folder" field. Browse… opens a picker titled "Choose the save folder of Charlie" and writes the folder into the field. The live check
  reads "Folder found · 1 file, {size}" (or "Folder found · no files in it yet", "This folder isn't there.", "SavegameBunker can't
  read this folder."). The button "Use this folder" is off while the folder cannot be used, and a folder that overlaps the
  backup folder is refused with the overlap text. Cancel or Escape changes nothing. Confirming shows "Save folder of Charlie
  changed.", Charlie is checked again and now shows its files, and its name and backups are untouched. The same dialog opens from
  the notice of a blocked game (BHV-UI-203, BHV-UI-204, BHV-UI-007, BHV-UI-047, BHV-UI-040, BHV-UI-041).

### UIA-010 — Remove a game from the list
- **Covers:** FI-007, FI-039
- **Status:** Phase 8. Remove from list is visible in the menus of a game and disabled with the tooltip "Not available yet" (BHV-UI-142). The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
  1. Choose "Open save folder" in Alpha's menu (right-click, the Menu key, or the "more" menu of the detail pane).
  2. Choose "Open save folder" for Charlie.
- **Expected:** Alpha's save folder opens in Explorer; the folder the engine resolved is the only thing handed to Explorer. For
  Charlie the status bar reads "Can't find this game's save folder." in the red text. The action is in the menus and the
  detail pane's Open link only; a row has no buttons (BHV-UI-006, BHV-UI-147).

## Status of each game

### UIA-012 — Each game shows its state, group, facts and backups
- **Covers:** FI-027, FI-028, FI-029
- **Precondition:** the three-game test data; the application just started.
- **Steps:**
  1. Watch the rows from the moment the window opens until every state has settled.
  2. Select Alpha, then Bravo, then Charlie, and read the detail pane each time.
- **Expected:** every row reads "Checking…" first and then settles, in the group headers "Needs you" (Alpha, Bravo), "No save data yet"
  (Charlie), each with its count. A row is one line: monogram, name, state (Alpha "Changed", Bravo "Never backed up", Charlie "No
  saves yet"), and has no buttons. Alpha's pane shows the state line "Changed since last backup · last backup {relative time}", the facts
  Save folder (with an Open link), Save data (size, file count, last changed, in the form of the machine's culture) and the Backups card,
  "newest first", with one line per backup (age, date, time, size) and a "Restore…" button each. Bravo's pane says "No backups yet.
  The first one is made when you back up Bravo." Charlie's pane reads "No save data yet · the save folder doesn't exist yet" and "No
  backups yet. The first one can be made once Charlie has save data." The list cannot be sorted; the order is fixed by the group
  and the name (BHV-UI-120, BHV-UI-115, BHV-UI-128, BHV-UI-016, BHV-UI-017, BHV-UI-018).

### UIA-013 — A note for paths that could not be read
- **Covers:** FI-027
- **Precondition:** the three-game test data; in Bravo's save folder a subfolder whose read permission is denied to your
  user (01-UAT item 3).
- **Steps:**
  1. Start the application, select Bravo and read its pane.
  2. Press Refresh twice and read the pane after each.
  3. Back up Bravo.
- **Expected:** the Notes line of Bravo's pane reads "1 path could not be read and is not counted here or backed up: {path}" after startup and
  after each Refresh (at most five paths, then ", and {n} more"). The backup succeeds as a partial one: the message reads "Backed up Bravo, but
  1 file couldn't be read.", Bravo's state reads "Last backup incomplete", and a later restore of it warns that some files will be missing.
  The other games are unchanged (BHV-UI-119, BHV-UI-117, BHV-UI-058).

### UIA-014 — Search narrows the list by name
- **Covers:** FI-012, FI-034
- **Precondition:** the three-game test data.
- **Steps:**
  1. Read the search box before typing.
  2. Type "BRA", then clear the box with its clear button.
  3. Type "zzz" and press "Clear search".
- **Expected:** the box shows the placeholder "Search 3 games". Only Bravo is listed, whatever the letter case, and a group with no
  match disappears with its header. Clearing shows every game again. "zzz" replaces the list with "No game matches “zzz”" and the buttons
  "Clear search" and "Add game…" (disabled, "Not available yet"); the detail pane reads "Select a game to see its backups and restore
  them." Clear search brings every game back (BHV-UI-121, BHV-UI-014, BHV-UI-015).

### UIA-015 — Ticks are kept per game, across a search
- **Covers:** FI-011
- **Precondition:** the three-game test data.
- **Steps:**
  1. Select Alpha, then Ctrl+click Bravo. Read the rows and the detail pane.
  2. Type "bra" so only Bravo is visible, then clear the search box.
  3. Press Shift+click on Charlie, then press Refresh.
  4. Click one game without Ctrl or Shift, then repeat step 1 and press Esc.
- **Expected:** the selected games show a tick in place of their monogram and the detail pane switches to "{n} games selected" with a
  card per game, "Back up selected" and "Restore newest backups…". A search that hides a ticked game does not untick it, and
  the pane still counts it; after step 3 all three games are ticked. A Refresh keeps the ticks of the games that remain. A plain click or
  Esc ends the multi-selection, and Esc keeps only the focused game (BHV-UI-124, BHV-UI-232, BHV-UI-129, BHV-UI-013).

### UIA-016 — The status bar
- **Covers:** FI-032, FI-033
- **Precondition:** the three-game test data; settled states.
- **Steps:**
  1. Read the status bar, and rest the pointer on each fact in it.
  2. Start a second run with no backup folder set and read the status bar.
- **Expected:** the bar shows a drive icon and "Backups: {folder} · {size} free" with the full path as a tooltip, then "Games list: {file
  name}" with the full path as a tooltip. Without a backup folder it reads "Backups: not chosen yet · the first backup asks for a
  folder" and shows no free figure. The figure never blocks, warns about or refuses a backup (BHV-UI-135, BHV-UI-021, BHV-UI-022).

### UIA-017 — Refresh re-reads the games list
- **Covers:** FI-018
- **Precondition:** the three-game test data; Alpha is selected; while the application runs, add a game "Delta" to the games
  list file by hand.
- **Steps:**
  1. Use Refresh in the Settings menu and watch the rows and the band.
  2. Break the games list file so it is no longer valid JSON and use Refresh again.
- **Expected:** the list is rebuilt, every game returns to "Checking…" and settles again, Delta appears in its group, and Alpha stays
  selected. With the broken file the problem is reported as at startup (UIA-005), and the file is not touched. Refresh is disabled
  while a backup, a restore or a copy runs (BHV-UI-138, BHV-UI-147, BHV-UI-026).

### UIA-018 — The commands enable by state
- **Covers:** FI-035
- **Precondition:** Alpha and Bravo each have a backup newer than their last change (nothing needs a backup); Charlie
  has none.
- **Steps:**
  1. Look at the band and the detail pane of Alpha.
  2. Change a file in Bravo's save folder and press Refresh, then select Charlie and read its Back up button.
- **Expected:** with nothing needing a backup the band says that all games are backed up and has no Back up button (the caption names Charlie as
  having no save data). After the change the band gets the button "Back up 1 game". It is disabled while any game reads "Checking…". A
  disabled Back up or Restore says why in its tooltip: "Still checking this game.", "There's no save data to back up yet.", "This game is
  blocked. Fix what's blocking it first.", "This game can't be checked right now.", "Connect the backup drive first.", "This game has no backup
  to restore." (BHV-UI-127, BHV-UI-131, BHV-UI-102, BHV-UI-012).

## Backup

### UIA-019 — The first backup asks for a backup folder
- **Covers:** FI-020, FI-001
- **Precondition:** the three-game test data with `backupRoot` removed from the games list; two runs.
- **Steps:**
  1. Start a backup of Bravo and cancel the dialog "Where should backups go?".
  2. Start a backup of Bravo again, use "Browse…" and choose a folder, then "Use this folder".
  3. Repeat with a folder that is a save folder or lies inside one.
- **Expected:** the dialog is titled "Where should backups go?" with the sentence "SavegameBunker keeps a copy of every game's saves in this
  folder. You can change it later in Settings.", the note about a second drive, the drive kind and the free space of the folder. Cancelling shows
  "Backup cancelled — no backup folder chosen." and writes nothing. Choosing a folder stores it exactly as picked (backslashes written as
  forward slashes), the same backup continues and writes its archive there, and every other game is checked again against the new folder. No warning
  appears for a folder on the save data's own volume. A folder that equals, contains or lies inside a save folder is refused, and the text names both
  (BHV-UI-154, BHV-UI-155, BHV-UI-003, BHV-UI-059).

### UIA-020 — Back up one game
- **Covers:** FI-001
- **Precondition:** the three-game test data; Bravo is selected.
- **Steps:**
  1. Press "Back up" in Bravo's pane, and watch the band and the row.
  2. Select Alpha and press Ctrl+B.
- **Expected:** the band reads "Backing up Bravo" with "Checking what changed…" over an indeterminate bar, then a percent, bytes, a rate
  and the time left, and a Cancel button; Bravo's row shows its own progress. The result is a message "Backed up Bravo · {size} · just now" with
  "Show in folder", Bravo moves to the group "Backed up" and reads "Backed up · {time}". Ctrl+B acts on the selected game only. Pressing it
  for a game that is unchanged says "Already backed up · nothing in {0} changed since {1}" with "Back up anyway" (UIA-058) (BHV-UI-150,
  BHV-UI-153, BHV-UI-133, BHV-UI-145, BHV-UI-001).

### UIA-021 — A large backup shows a byte bar
- **Covers:** FI-030
- **Precondition:** the three-game test data plus Heavy; the states have settled.
- **Steps:**
  1. Start a backup of Heavy and watch its row, the band and its pane until it finishes.
  2. Start a backup of Bravo and watch the same places.
- **Expected:** Heavy's band shows a percent, "{done} of {total}", a rate and the time left ("about {n} s left") over a determinate bar, and its row
  shows a 40 px bar with its percent; both are gone when the backup ends. A small game finishes too fast to show more than the
  band's running line. No indicator stays visible after the operation ends, whatever its outcome (BHV-UI-133, BHV-UI-242, 01-UAT item 1).

### UIA-022 — Busy gating during one backup
- **Covers:** FI-035
- **Precondition:** the three-game test data plus Heavy; the states have settled.
- **Steps:**
  1. Start a backup of Heavy.
  2. While it runs, try Ctrl+B, Ctrl+R and the Back up button on Bravo.
  3. While it still runs, open the Settings menu, and try Add game, Find games and the menu items of a row.
- **Expected:** one operation runs at a time. While it runs, every command that starts something is off: Back up and Restore of every game,
  Ctrl+B and Ctrl+R, Back up selected, Restore newest backups…, Change backup folder, Refresh, the items of the row menu and the
  band button (it is Cancel). Selecting a game, searching, scrolling and the other Settings entries stay available. When the operation
  ends everything is available again (BHV-UI-102, BHV-UI-146, BHV-UI-159, BHV-UI-002, BHV-UI-012).

### UIA-023 — Closing while a backup runs asks first
- **Covers:** FI-036
- **Precondition:** the three-game test data plus Heavy.
- **Steps:**
  1. Start a backup of Heavy and close the window while it runs.
  2. Answer "Keep waiting". Close again and answer "Cancel and close".
- **Expected:** the question is titled "Stop the backup and close?" and reads "{game} is being backed up. Closing now cancels this backup." The
  buttons are "Cancel and close" and "Keep waiting", and Keep waiting is the default, so Enter and Esc leave the window open. Cancel
  and close stops the backup, leaves no new archive and closes the window. When nothing is running, or only a background check, the window closes at
  once. See UIA-063 for the other kinds of work (BHV-UI-180, BHV-UI-184, BHV-UI-023).

## Bulk runs

### UIA-024 — Back up all changed
- **Covers:** FI-008, FI-031
- **Precondition:** the three-game test data (Alpha changed, Bravo never backed up).
- **Steps:**
  1. Press the band's "Back up 2 games" and watch the band until the run ends.
- **Expected:** no confirmation appears. The band reads "Backing up 1 of 2 · Alpha", then "Backing up 2 of 2 · Bravo" in list order, with a bar
  over the overall bytes, the size and rate in the caption, and a Cancel button. The run ends in the result "This run: 2 backed up · 0
  already up to date · 0 blocked · 0 failed · 0 cancelled" with "Show in folder" and a dismiss button; the band's title says all games are
  backed up. Charlie, which has no save data, is not backed up. Alpha and Bravo now read "Backed up" and the button disappears (BHV-UI-158,
  BHV-UI-162, BHV-UI-163, BHV-UI-009, BHV-UI-020).

### UIA-025 — Back up the selected games, including hidden ones
- **Covers:** FI-009
- **Precondition:** the three-game test data; Alpha selected.
- **Steps:**
  1. Type "bra" in the search box and Ctrl+click Bravo.
  2. Read the pane and press "Back up selected".
- **Expected:** the pane reads "2 games selected" and "About {size} to back up. Restore asks about each game first.", counting Alpha, who is
  hidden by the search. Both games are backed up whatever their states, the result counts both, and the selection is kept afterwards
  (BHV-UI-162, BHV-UI-129, BHV-UI-010).

### UIA-026 — A bulk backup with one failed game
- **Covers:** FI-009, FI-038
- **Precondition:** the three-game test data; Alpha and Bravo selected; after the states have settled, put a plain file named like Alpha's archive
  folder (the game's id) into the backup folder, so Alpha's backup cannot be written.
- **Steps:**
  1. Press "Back up selected".
- **Expected:** Alpha fails and the run goes on to Bravo, which is backed up. The result reads "This run: 1 backed up · … · 1 failed …" and
  ends with "Failed: Alpha"; the reason of the failed game is readable in its detail pane. No progress stays visible and no row stays busy. A
  blocked game (an overlapping folder) is counted as blocked, not failed (BHV-UI-158, BHV-UI-160, BHV-UI-245, BHV-UI-054).

### UIA-027 — Busy gating during a bulk run
- **Covers:** FI-035
- **Precondition:** the three-game test data plus Heavy, so the run is long enough to watch.
- **Steps:**
  1. Press the band's Back up button.
  2. While the run is active, try Back up and Restore of any game, Ctrl+B, Ctrl+R, Refresh and Change backup folder.
- **Expected:** the running operation is the bulk backup. While it runs, every command that starts something does nothing and was told it
  is disabled, and the band shows the game that runs. When the run ends everything is available again (BHV-UI-159, BHV-UI-146,
  BHV-UI-002).

### UIA-028 — Restore the selected games, one question per game
- **Covers:** FI-010
- **Precondition:** Alpha and Bravo each have an ordinary backup; both are selected, Alpha first in the list.
- **Steps:**
  1. Press "Restore newest backups…".
  2. Confirm the question for Alpha and press "Skip this game" for Bravo.
- **Expected:** no picker appears: each game is restored from its newest ordinary backup, one at a time in list order. Each question is
  titled "Restore Alpha? 1 of 2", leads with what is lost ("Restoring undoes everything you played since {date} ({elapsed}).", when the
  saves are newer), names the backup ("Backup from {date} · {age} · {size}."), the folder that is replaced, the safety copy ("Your current saves
  are backed up first. If that fails, nothing changes."), "Next: Bravo.", and has the buttons "Restore backup" (not the default), "Skip this game" and
  "Cancel all". Enter presses Cancel. The band reads "Restoring 1 of 2 · Alpha". The result reads "Restored 1 of 2 games. Skipped: Bravo." and the
  selection is kept (BHV-UI-176, BHV-UI-177, BHV-UI-170, BHV-UI-011, BHV-UI-050).

### UIA-029 — Restore the selected games, every question declined
- **Covers:** FI-010
- **Precondition:** Alpha and Bravo each have an ordinary backup and are selected (01-UAT item 2).
- **Steps:**
  1. Press "Restore newest backups…" and answer the first question with "Cancel all".
  2. Repeat and answer each question with "Skip this game".
- **Expected:** "Cancel all" ends the run at once and says nothing; skipping both ends it with "Skipped: Alpha, Bravo". In both cases nothing
  in a save folder changes, every game's state settles afterwards and no bar is left visible (BHV-UI-177, BHV-UI-171, BHV-UI-011).

### UIA-030 — Restore the selected games, one without an ordinary backup
- **Covers:** FI-010
- **Precondition:** Alpha has an ordinary backup; Bravo has none; both are selected.
- **Steps:**
  1. Press "Restore newest backups…" and confirm the question for Alpha.
- **Expected:** a game with no restorable backup is left out before the run and named: the caption reads "Bravo has no backup to restore." (or
  "{n} games have no backup to restore."), and the question covers Alpha only. The result reads "Restored Alpha." A game with an unfinished
  restore is left out the same way ("{0} has an unfinished restore."). The window never claims a game has no backup when its list could
  not be read (BHV-UI-178, BHV-UI-248, BHV-UI-011).

## Restore

### UIA-031 — Restore one game from its detail pane
- **Covers:** FI-002, FI-030
- **Precondition:** the three-game test data; the save folders hold content you can tell apart from the older backup of Alpha.
- **Steps:**
  1. Select Alpha and press "Restore…" on its older backup in the Backups card.
  2. Read the question, then confirm it while watching the band and Alpha's row.
  3. Select Alpha again, press Ctrl+R, and answer Cancel.
- **Expected:** the question comes before anything is written (OD13): "Restore Alpha?", the warning about what is lost, the backup, the folder,
  the safety-copy line, and the buttons "Restore backup" and "Cancel" with Cancel the default. After confirming, the band reads "Restoring
  Alpha" with "putting back the backup from {date}" and a percent, with Cancel until the final step, and then "This step takes a few seconds
  and can't be stopped." The result reads "Restored Alpha from {date}. Your saves from before the restore are kept as the newest backup." and
  Alpha's save folder holds the older backup's files. The safety copy appears in the Backups card with "your saves from before the restore"
  for this session. Ctrl+R takes the newest ordinary backup and asks the same question; Cancel changes nothing and says nothing
  (BHV-UI-170, BHV-UI-171, BHV-UI-172, BHV-UI-175, BHV-UI-004, BHV-UI-019, BHV-UI-050; 01-UAT item 1).

### UIA-032 — The backups list shows the backups
- **Covers:** FI-003
- **Precondition:** the three-game test data (Alpha has two backups); in a second run Bravo has exactly one.
- **Steps:**
  1. Select Alpha and read its Backups card.
  2. Select a game with no backup and read the same place.
  3. Disconnect the backup drive (or point `backupRoot` to an unmounted drive) and select Alpha.
- **Expected:** the card is headed "Backups" and "newest first". Each row shows the age ("14 days ago"), then the date, time and size on a second
  line, a note when there is one, and a "Restore…" button with the tooltip "Restore this backup" (the newest also says "Ctrl+R restores the
  newest"). A game without a backup shows one sentence saying why and what happens next (UIA-012). With the drive disconnected the card says "No backups to
  show while the backup drive is disconnected. Connect it to see them." There is no separate picker window: choosing a backup is the Restore… button of
  its row (BHV-UI-128, BHV-UI-130, BHV-UI-048).

### UIA-033 — Declining the restore question changes nothing
- **Covers:** FI-002
- **Precondition:** the three-game test data (Alpha has two backups); a note of the content of Alpha's save folder.
- **Steps:**
  1. Press Restore… on a backup of Alpha and answer Cancel at the question (also with Esc and with the window's close button).
- **Expected:** the band and the row are not busy any more, no message appears, and Alpha's save folder is unchanged (BHV-UI-171, BHV-UI-050).

### UIA-034 — A restore is refused with a named reason
- **Covers:** FI-002, FI-038
- **Precondition:** the three-game test data; run the cases one after the other, resetting between them: Bravo (never backed up); Alpha
  with the backup drive disconnected; Alpha with the backup folder overlapping its save folder; Alpha while a save file is held open by another
  program.
- **Steps:**
  1. Select the game of the case and look at its Restore buttons and Ctrl+R; for the last case, confirm the question.
- **Expected:** for the first three cases no question and no dialog appear: Restore is disabled and its tooltip names the reason ("This game has
  no backup to restore.", "Connect the backup drive first.", "This game is blocked. Fix what's blocking it first."). For the last case a dialog titled "Alpha
  couldn't be restored" names the reason ("The save folder "{0}" is in use by another program, so it could not be moved aside. Close the game and try again.
  Your saves were not changed.") and nothing in the save folder changed (BHV-UI-127, BHV-UI-174, BHV-UI-247, BHV-UI-005).

### UIA-035 — Delete one backup from the restore list
- **Covers:** FI-004, FI-039
- **Status:** Phase 8. The pane's Backups card has a Restore… button per backup and no delete button yet; deleting one backup is built in Phase 8. The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
- **Status:** Phase 8. Add game is visible and disabled in the window (list footer, first-run centre, "Add game…" of an empty search) with the tooltip "Not available yet". The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
- **Status:** Phase 8. Part of the Add game dialog, built in Phase 8. The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
- **Precondition:** the three-game test data; the name of a game that the known-games table holds.
- **Steps:**
  1. In the Add Game dialog type the first letters of the known game and move through the list with Down and Up.
  2. Press Escape, type again and take a suggestion with Enter.
- **Expected:** a list of up to 8 suggestions opens for the field, earliest match first and then by name; a blank field shows
  none. Down and Up stop at the ends, Escape closes the list, Enter takes the highlighted suggestion and fills the
  name and the save folder. A name that equals a table entry exactly fills the folder by itself but never replaces a
  folder the user typed (BHV-UI-038).

### UIA-038 — Look up a game on PCGamingWiki
- **Covers:** FI-015
- **Status:** Phase 8. Part of the Add game dialog, built in Phase 8. The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
- **Status:** Phase 8. The window accepts no dropped folder until Phase 8 (BHV-UI-142). The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
- **Status:** Phase 8. Find games is visible and disabled with the tooltip "Not available yet"; the scan window is built in Phase 8. The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
- **Status:** Phase 8. Part of the Find games window, built in Phase 8. The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
- **Precondition:** as UIA-040.
- **Steps:**
  1. Press Scan and press Cancel in the Find games window.
  2. Press Scan, press None and confirm.
- **Expected:** the first run reads "Scan cancelled." and the second reads "Nothing selected — nothing added." No game is
  added in either (BHV-UI-046).

### UIA-042 — Find known games: what the scan left out
- **Covers:** FI-017
- **Status:** Phase 8. Part of the Find games window, built in Phase 8. The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
- **Status:** Phase 8. Part of the Find games window, built in Phase 8. The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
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
  2. Rest the pointer on the message, then move away. Back up Alpha while the first message is still shown.
  3. Use "Change backup folder…" and cancel the picker.
- **Expected:** the result shows as a snackbar at the bottom of the window for six seconds. The timer stops while the pointer is over it or it has
  the keyboard focus, and a new message replaces the old one with a full six seconds. It has a dismiss button (tooltip "Dismiss") and Esc
  closes it; it needs no click and never blocks the window. A long text wraps and keeps its buttons. A cancelled picker shows nothing
  (BHV-UI-149, BHV-UI-250, BHV-UI-053).

### UIA-045 — A failure is a blocking dialog
- **Covers:** FI-038
- **Precondition:** the three-game test data; disconnect the backup drive (or make the backup folder unusable) after the states have settled.
- **Steps:**
  1. Start a backup of Alpha.
  2. Read the dialog and try to use the window behind it.
- **Expected:** a dialog titled "Alpha can't be backed up" shows the cause in plain words ("The backup folder "{0}" is not available right now.") with
  one fix button ("Choose backup folder…"), and a Close button. It is drawn inside the window, which is dimmed behind it and does not react, and
  it is not a system message box. Several failures queue and show one after another. Every failed action gives visible feedback, never silence
  (BHV-UI-150, BHV-UI-148, BHV-UI-054).

### UIA-046 — A confirmation only agrees through its named button
- **Covers:** FI-039
- **Precondition:** the three-game test data (Alpha has two backups).
- **Steps:**
  1. Start a restore of Alpha and close the question with Esc.
  2. Repeat and close it with the dialog's close button, then press Enter on a fresh question without moving the focus.
  3. Repeat and press "Restore backup".
- **Expected:** the question titled "Restore Alpha?" has the buttons "Restore backup" and "Cancel", and only "Restore backup" agrees. Esc, the close button and
  Enter (which presses the default, Cancel) all count as no and change nothing. The accent button of any other dialog is the one Enter presses
  (BHV-UI-170, BHV-UI-249, BHV-UI-148, BHV-UI-055).

### UIA-047 — An unexpected failure is reported and the app stays up
- **Covers:** FI-040
- **Precondition:** a build with a diagnostic hook that raises an unhandled error on the UI thread and one that faults an unawaited background
  task. The v2 build of Phase 7 has no such hook (the automated tests BHV-UI-227 and BHV-UI-228 raise the errors in-process); if the build
  under test lacks the hook this item is recorded as blocked, not passed.
- **Steps:**
  1. Raise the unhandled UI-thread error.
  2. Raise the faulted background task, and then both at once.
- **Expected:** a dialog titled "Something went wrong" reads "Something went wrong while carrying out that action." (and "…while finishing something in the background."),
  then the innermost error message (or "No further detail was given."), then "SavegameBunker is still running. Check that the last thing you did came out the way you
  expected before carrying on.", then "The log has the details. If it happens again, include it when you report the problem." The buttons are "Show details" (opens
  the log folder and leaves the dialog open) and "Close". Two reports come one after the other in the order they came. The application does not close and shows no stack
  frame (BHV-UI-227, BHV-UI-228, BHV-UI-057).

### UIA-048 — The About dialog
- **Covers:** FI-023
- **Precondition:** the application is running.
- **Steps:**
  1. Use "About SavegameBunker" in the Settings menu and read the dialog.
  2. Close it with the Close button, then open it again and close it with Esc.
  3. Use "Open the log folder" in it.
- **Expected:** a dialog titled "About SavegameBunker" shows the app icon, "SavegameBunker {version}" (the version the title bar shows), "Built {date} · © ArgusLoom"
  (an unknown part is left out together with its separator), the sentence "Copies your game saves to a folder you choose and puts them back when you ask. No account,
  nothing to install.", the link "Open the log folder" and a Close button, which is the default. The log folder opens in Explorer, also when no entry has been
  written yet. Before Phase 8 the dialog has no user guide link (UIA-049) (BHV-UI-226, BHV-UI-225, BHV-UI-051).

### UIA-049 — Open the user guide from About
- **Covers:** FI-024
- **Status:** Phase 8. The v2 About dialog has no user guide link until Phase 8 (BHV-UI-226). The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
- **Precondition:** the About window is open; run once with the offline guide next to the executable and once without it.
- **Steps:**
  1. Use "Open the user guide".
- **Expected:** with the offline guide, it opens in the browser in the language Windows runs in (English or German) and a
  brief message reads "Opened the user guide." Without it, the online guide opens and the message reads "Opened the online
  user guide — no offline copy was found next to the SavegameBunker executable." A failure reads "Could not open the
  user guide: {0}" in an error dialog. The message and the dialog appear inside the About window (BHV-UI-052).

## Scaling and theme

### UIA-050 — Tooltips on the buttons and menus
- **Covers:** FI-042
- **Precondition:** the three-game test data; Alpha is selected.
- **Steps:**
  1. Rest the pointer on Back up and the "more" button of the pane, on a backup's Restore…, on a group's chevron, on a disabled button of Phase 8
     and on a truncated name or path, and wait for the tooltip.
- **Expected:** each shows a one-sentence tooltip: Back up "Back up this game (Ctrl+B)"; the more button "More actions for Alpha"; Restore… "Restore this backup" (the newest
  adds "Ctrl+R restores the newest"); the chevron "Collapse {group}" or "Expand {group}"; a disabled Back up or Restore says why it is disabled (UIA-018); a Phase 8
  entry says "Not available yet"; a truncated name or path shows its full text. Every icon-only button has a tooltip (BHV-UI-128, BHV-UI-142, BHV-UI-033).

### UIA-051 — The window stays usable at 125 and 150 percent
- **Covers:** FI-043
- **Status:** Phase 8. The check at 125 and 150 percent of the whole window is assigned to Phase 8 with the dialogs it adds; the Phase 7 dialogs are checked at 1000 by 500 in both themes (see How to run it). The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
- **Precondition:** the three-game test data plus Heavy; Windows display scale or text size set to 125%, then to 150%.
- **Steps:**
  1. At each setting, open the main window at its minimum size and look at the toolbar, a row and the status cell.
  2. At each setting, open every dialog: Add Game, Change Save Folder, the restore list, the Find games window and About.
- **Expected:** nothing is clipped or pushed out of the window: toolbar labels, the row actions, the status cell and each
  dialog's buttons stay readable and reachable, including the More actions button at the minimum width of 1000
  (BHV-UI-031).

### UIA-052 — The theme follows Windows
- **Covers:** FI-021
- **Precondition:** Windows set to dark; then to light. The application is not running; then running.
- **Steps:**
  1. Start the application with Windows in dark mode and look at the window.
  2. Close it, set Windows to light and start it again.
  3. With the application running, change the Windows setting.
- **Expected:** the window starts in the mode Windows is set to, with the fixed indigo accent and the Mica backdrop, and follows a change of the Windows setting while it runs. Text and
  background pairs stay readable in both modes (BHV-UI-113, BHV-UI-114, BHV-UI-030).

### UIA-053 — Switch between dark and light for the session
- **Covers:** FI-022
- **Status:** Phase 8. The theme entries of the Settings menu (Follow Windows, Light, Dark) are visible and disabled in Phase 7 (BHV-UI-225). The steps and texts below are the v1 ones, kept as the starting point; the item is rewritten when Phase 8 builds the surface and is not run before then.
- **Precondition:** the application is running; Windows is set to dark.
- **Steps:**
  1. Rest the pointer on Switch theme, then press it.
  2. Close the application and start it again.
- **Expected:** the tooltip reads "Switch between light and dark for this session". The window flips to light without a visible
  flash of the window frame. The choice is not saved: the next start follows Windows again (BHV-UI-030).

## What v2 added

These items have no feature of the v1 inventory behind them, or extend one. Where a **Covers** line names no FI ID the item covers a requirement of the v2.0 milestone
that v1 did not have (APP-xx).

### UIA-055 — The copy offer, its cancel and its resume
- **Covers:** FI-020
- **Precondition:** the three-game test data; a second empty folder; Alpha has two backups and Bravo one.
- **Steps:**
  1. Use "Change backup folder…" and choose the second folder. Read the offer, then answer Cancel.
  2. Choose the folder again and answer "Copy backups". Cancel the copy while it runs (use Heavy to make it long enough).
  3. Choose the folder a third time and answer "Copy backups" again; let it finish. Then switch back to the first folder.
  4. Make one archive in the old folder unreadable and copy again.
- **Expected:** the offer is titled "Copy your backups to the new folder?" and shows "New folder" with its free space and "Current folder" with "{n} of {m} · {size}"
  (backups, games), with the buttons "Copy backups" (the default), "Start empty" and "Cancel". Cancel changes nothing and says nothing. The copy dialog is titled "Copying backups
  to {folder}", shows a progress line "{n} of {m} backups", a bar and "If you cancel, nothing is removed from {old} and the backup folder stays as it was." A cancelled
  copy says "Copy cancelled. Backups still go to {old}; what was already copied stays in {new}." and a second run copies only what is missing. A finished copy says
  "Copied {what} to {new}. The originals are still in {old}." and every game lists its backups in the new folder. Switching back to the first folder finds the old backups.
  With an unreadable archive the dialog "Some backups weren't copied" lists each with its reason and offers "Use new folder" and "Keep current folder" (the default). The old folder is
  never changed or deleted (BHV-UI-206, BHV-UI-207, BHV-UI-208, BHV-UI-209, BHV-UI-210, BHV-UI-212; BHV-BACKUP-355).

### UIA-056 — Recovery after an interrupted restore
- **Covers:** FI-002
- **Precondition:** the three-game test data; an interrupted restore of Alpha: start a restore of Alpha and end the application process during the swap, so its journal remains. Run the
  items below one after the other, with a new interrupted restore for each answer.
- **Steps:**
  1. Start the application and read the first dialog.
  2. Answer "Finish restore", then repeat with "Put old saves back", then with "Keep the folders and stop asking".
  3. While the dialog is open, change a folder it names by hand and press the action.
- **Expected:** the dialog is titled "A restore was interrupted" and says "SavegameBunker closed while it was restoring Alpha from the {date} backup ({age}).", then either "Your saves from
  before the restore are safe: they were backed up just before it started." (only when that is proven) or nothing of the kind. It offers cards with the choices the situation allows, "Finish
  restore", "Put old saves back", a link "Keep the folders and stop asking", "Open folder" and "Not now"; no card is the default. The band reads "Looking after an interrupted restore",
  with the bytes read or "Waiting for your answer". Only a pressed choice runs. If the folders changed while the dialog was open, it says "The folders changed while this was open. This is
  what SavegameBunker found now." and shows the new choices. A choice that cannot be done says "The interrupted restore of Alpha couldn't be dealt with" with "SavegameBunker will ask again at the
  next start." A record that cannot be read says "The record of an interrupted restore can't be read, so SavegameBunker can't tell which game it belongs to. Nothing was changed." A folder
  that keeps changing is left alone ("Nothing was changed"). Two interrupted restores are asked one after the other, the older first (BHV-UI-188, BHV-UI-189, BHV-UI-190, BHV-UI-191, BHV-UI-192,
  BHV-UI-196).

### UIA-064 — Not now leaves Restore off and Back up on
- **Covers:** FI-002, FI-001
- **Precondition:** an interrupted restore of Alpha exists (UIA-056).
- **Steps:**
  1. Start the application, answer the recovery question with "Not now", and select Alpha.
  2. Try Restore… on a backup, Ctrl+R and the several-games Restore with Alpha selected; then press Back up and Ctrl+B for Alpha.
  3. Restart the application.
- **Expected:** the window opens and works. Every Restore of Alpha is disabled and its tooltip reads "A restore of this game didn't finish. SavegameBunker will ask what to do at the next start; until
  then it can't be restored."; the several-games Restore leaves Alpha out ("Alpha has an unfinished restore."). Back up of Alpha stays enabled, because it does not change the saves, and
  a backup runs. Other games are not locked. The question is asked again at the next start (BHV-UI-191, BHV-UI-197, BHV-UI-236, BHV-UI-178).

### UIA-057 — A leftover folder of an earlier restore is a notice, not a dialog
- **Covers:** FI-002
- **Precondition:** the three-game test data; next to Alpha's save folder a folder that an earlier restore left (its name carries the restore's marker), and in a second run a folder left by a restore
  that finished.
- **Steps:**
  1. Start the application and select Alpha.
  2. Press "Open folder" in the notice.
  3. Start a restore of Alpha and, after it ends, read the pane.
- **Expected:** no dialog appears at the start. Alpha's pane shows a warning notice: "A folder from an earlier restore of Alpha is still at {path}. SavegameBunker left it as it is. It may hold saves
  that are in no backup, so check it before you delete it." (or, after a restore of this session, "Alpha was restored. A folder from this restore is still at {path}…") and the button "Open folder" opens it. SavegameBunker never
  deletes it (BHV-UI-193, BHV-UI-173, BHV-UI-230).

### UIA-058 — Back up anyway
- **Covers:** FI-001
- **Precondition:** the three-game test data; Alpha is backed up and unchanged.
- **Steps:**
  1. Back up Alpha and read the message.
  2. Press "Back up anyway" in the message, then use "Back up anyway" from Alpha's menu.
- **Expected:** the first backup says "Already backed up · nothing in Alpha changed since {date}" and writes no archive. Each "Back up anyway" writes a new archive although nothing changed, and the Backups
  card lists it (BHV-UI-151, BHV-UI-150).

### UIA-059 — Cancel of a backup and of a bulk run
- **Covers:** FI-001, FI-008
- **Precondition:** the three-game test data plus Heavy.
- **Steps:**
  1. Start a backup of Heavy and press Cancel in the band.
  2. Press the band's Back up button for several games and press Cancel while the second game runs.
  3. Look at the backup folder.
- **Expected:** the single backup stops, leaves no new archive and no partial file in the backup folder, and the game keeps the state it had; nothing is said. The bulk run stops, the finished game keeps its archive and
  its new state, the game that was running and those waiting keep their states, and the result counts them as cancelled ("… · 2 cancelled") so the five counts add up to the games of the run (BHV-UI-152, BHV-UI-161,
  BHV-UI-158).

### UIA-060 — The games list was changed outside while the window was open
- **Covers:** FI-026, FI-038
- **Precondition:** the three-game test data; the window is open.
- **Steps:**
  1. Edit the games list file by hand (add a game) and save it.
  2. In the window, start an action that writes the list (change the save folder of Charlie).
  3. Look at the file.
- **Expected:** the change is refused: a dialog titled "The games list was changed outside SavegameBunker" says "{file} was changed after SavegameBunker loaded it, so your change wasn't saved. The list has been reloaded with
  the new contents." and "Please change the save folder of Charlie again." The window shows the reloaded list, the file holds the bytes the other editor left, and nothing was backed up. A damaged entry in the file refuses
  the change the same way with "The games list can't be changed right now" (BHV-UI-156, BHV-UI-157).

### UIA-061 — Reopen the last games list
- **Covers:** FI-018
- **Precondition:** the application ran before against a second games list (so a settings file holds it as the last list); start it now against the three-game list.
- **Steps:**
  1. Open the Settings menu and read "Reopen last games list" and its tooltip, then choose it.
  2. Open the menu again; delete the second file and read the entry.
  3. Start the application with the same list as last time and read the entry.
- **Expected:** the entry names the file as its gesture text and shows the path as its tooltip. Choosing it loads that list through the steps of the start (report of damaged entries included, no recovery, no reminder), the status bar
  names the new file, and the list that was open becomes the offer. The entry is off, with the reason as its tooltip, when there is no offer ("No earlier games list is known."), when it is the list that is open ("That is
  the games list that is open now."), when the file is gone ("The file {0} is not there any more.") and while something runs. A start never loads the offer by itself (BHV-UI-224, BHV-UI-022).

### UIA-062 — The window opens where it was closed, and the settings and log are kept apart
- **Covers:** FI-041
- **Precondition:** no settings file; the three-game test data.
- **Steps:**
  1. Move and resize the window, maximize it, close it, start it again; repeat after un-maximizing.
  2. Close it on a second screen, disconnect that screen and start it again.
  3. Replace the settings file with text that is not valid (or add a comment to it) and start the application; read the message and look at the file.
  4. Select Bravo, close, start again.
  5. Use "Open log folder" in the Settings menu, also on a machine where no log was written yet.
- **Expected:** the window comes back at its place, size and maximized state; un-maximizing gives the size it had before. A place that is gone gives the default size, centred on the main screen. The last selected game is selected
  again (a game that is gone gives the first game). A settings file that does not parse (a file with comments counts as one that cannot be read) is reported once by a message "The settings file couldn't be read, so default settings are used. The file was left as it is." with the button "Open folder", the file is not changed, and the app
  runs with defaults. A settings file or a log that cannot be written never keeps the window open. The log folder opens in Explorer (BHV-UI-220, BHV-UI-221, BHV-UI-222, BHV-UI-223, BHV-UI-225).

### UIA-063 — Closing during a restore, a bulk run, a copy and the last step
- **Covers:** FI-036
- **Precondition:** the three-game test data plus Heavy; a second backup folder with a long copy ahead for the copy case.
- **Steps:**
  1. Start a restore of Alpha and close the window; answer "Keep waiting", then close again and answer "Cancel and close".
  2. Start a bulk backup and a bulk restore and close the window.
  3. Start the copy of UIA-055 and close the window.
  4. Close the window during the final step of a restore ("This step takes a few seconds and can't be stopped.") and while an interrupted restore is being finished.
- **Expected:** a restore asks "Stop the restore and close?" with "Restoring Alpha from {date} is under way. Closing now cancels it; your current saves stay as they are."; a bulk backup asks "Stop the backup and close?" with the place of the run ("{game} is being
  backed up (1 of 2). Closing now cancels this backup; the one already finished is kept."); a bulk restore says the games already restored stay restored; a copy asks "Stop copying and close?" and names both folders ("Your backups are being
  copied to {new}. Closing now cancels the copy; nothing is removed from {old}."). The buttons are "Cancel and close" and "Keep waiting" with Keep waiting the default. In the final step, and while an interrupted restore is finished, the window does not close:
  a dialog titled "SavegameBunker can't close yet" explains it takes a few seconds. After the answer "Cancel and close" the wait ends after ten seconds at the latest, never inside the final step (BHV-UI-180, BHV-UI-183, BHV-UI-184, BHV-UI-211, BHV-UI-175).

### UIA-065 — Ctrl+B and Ctrl+R behind an open dialog
- **Covers:** FI-001, FI-002
- **Precondition:** the three-game test data; a game is selected.
- **Steps:**
  1. Open any dialog (the restore question, the About dialog, the copy offer) and press Ctrl+B and Ctrl+R, then use the right-click menu and the Settings menu of the dimmed window.
  2. Close the dialog and press Ctrl+B.
- **Expected:** while a dialog is open nothing starts behind it: Ctrl+B, Ctrl+R and every item of the row menu, the more menu and the Settings menu do nothing, also over an idle queue; the dimmed window already says so. After the dialog is closed, Ctrl+B
  starts the backup of the selected game. Cancel is not affected (BHV-UI-235, BHV-UI-148).

### UIA-066 — A keyboard run through the window
- **Covers:** FI-001, FI-012
- **Precondition:** the three-game test data.
- **Steps:**
  1. With the keyboard only, go through search, list, detail pane, Settings; press Shift+F10 on a game and Menu on another; back up a game with Ctrl+B from the search box.
- **Expected:** the tab order is search, list, detail (Back up, more, Open, each backup's Restore…), Add game, Find games, Settings, and Enter presses the focused button. Shift+F10 and the Menu key open the menu of the game that has the focus;
  Ctrl+B backs up the selected game from the list, the pane and the search box alike (BHV-UI-144, BHV-UI-145).
