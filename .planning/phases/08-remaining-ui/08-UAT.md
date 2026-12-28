---
status: testing
phase: 08-remaining-ui
source: [08-18-PLAN.md, 08-UI-REVIEW.md, 08-18-SUMMARY.md, ui-acceptance-script.md]
started: 2026-12-23
updated: 2026-12-27
---

# Phase 8 UAT: what only the owner can do

Every result below starts as `pending`. Nothing in this file was run, simulated or approved by an agent as an acceptance step. The phase is complete when you have answered every result, in your own words and with the date; a step you skip stays pending and the phase stays open.

## Gate before this file

Run on 2026-12-23 at commit `0e940d1`, Release configuration:

- `dotnet build SavegameBunker.sln -c Release`: 0 Warning(s), 0 Error(s).
- `dotnet test SavegameBunker.sln -c Release`, exit 0:
  - Acceptance (V2): Passed 421, Failed 0, Skipped 6, Total 427.
  - Acceptance.V1: Passed 349, Failed 0, Skipped 25, Total 374.
  - App.Tests: Passed 1349, Failed 0, Skipped 8, Total 1357.
  - Core.Tests: Passed 1492, Failed 0, Skipped 22, Total 1514.
- `scripts/check-test-skips.ps1` over that run: 3672 results, 3611 passed, 61 skipped, 0 failed. V2 progress: 355 of 358.
- Linux leg (`scripts/test-linux-leg.ps1`): Acceptance (V2) and Core.Tests, 1941 results, 1822 passed, 119 skipped, 0 failed; Core.Tests Passed 1448, Skipped 66, Total 1514. V2 results passing on Linux: 316 of 358.
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: 0 error(s), 0 warning(s).
- After the fixes of the code review (`a86af65`) the solution suites ran again: App.Tests Passed 1355, Failed 0, Skipped 8, Total 1363; the other suites as above. The Linux leg ran in CI.
- CI: see the SUMMARY.

A green gate is not your acceptance. The steps below are.

## How to use this file

- Answer each `result:` with `pass`, `fail` or `not possible` (for the questions and drafts: `confirm` or `change`). Add one sentence under `observed:` and the date under `date:`.
- **Test data only.** A restore replaces a folder and a delete removes a file for good. Use only the test folders of section 0, never a folder that holds real saves, and never the games list of your daily use.
- Start the app with a test games list as its argument, so your real `games.json` is never touched: `dotnet run -c Release --project src/SavegameBunker.App -- <games list>`. The app still writes its own settings and log under `%LOCALAPPDATA%\SavegameBunker`; that is by design.
- Close any other copy of the app first: a second copy is turned away by the single-instance guard.
- Look at each dialog in the light and in the dark theme (Settings menu).

## 0. Test folder and test data

Pick an empty folder on a local drive for all test data and write it for `<test folder>` below (forward slashes are fine). This file contains no path of any machine. Run in PowerShell 7 (`pwsh`). The command makes `<test folder>/phase8` with the save folders, an empty backup folder, the folder `Delta saves` and two games lists: `three.json` (Alpha, Bravo, Charlie; Charlie has no save folder) and `heavy.json` (the same plus Heavy with 1 GB of data that does not compress).

```powershell
$T='<test folder>'
$w="$T/phase8" -replace '\\','/'; $null=New-Item -ItemType Directory -Force "$w/backups","$w/saves/alpha","$w/saves/bravo","$w/saves/heavy","$w/Delta saves"; foreach($g in 'alpha','bravo'){ foreach($f in 1..3){ Set-Content "$w/saves/$g/slot$f.sav" ("$g slot $f " * 200) } }; Set-Content "$w/Delta saves/slot1.sav" 'delta'; $r=[Security.Cryptography.RandomNumberGenerator]::Create(); $b=New-Object byte[] (16MB); $s=[IO.File]::Create("$w/saves/heavy/data.bin"); foreach($i in 1..64){ $r.GetBytes($b); $s.Write($b,0,$b.Length) }; $s.Dispose(); $all=[ordered]@{alpha='Alpha';bravo='Bravo';charlie='Charlie';heavy='Heavy'}; $games=@(foreach($k in $all.Keys){ [ordered]@{id=$k; displayName=$all[$k]; saveDirTemplate="$w/saves/$k"} }); [ordered]@{backupRoot="$w/backups"; games=$games[0..2]} | ConvertTo-Json -Depth 4 | Set-Content "$w/three.json"; [ordered]@{backupRoot="$w/backups"; games=$games} | ConvertTo-Json -Depth 4 | Set-Content "$w/heavy.json"
```

To reset, close the app and delete `<test folder>/phase8` (only that folder), then run it again.

Where a step says "three-game test data", start with `<test folder>/phase8/three.json`. Where it names Heavy, start with `heavy.json`. Then give Alpha its two backups: select Alpha and press Back up, add a line to a file in `phase8/saves/alpha`, press Refresh in the Settings menu, press Back up again, and change a file once more. UIA-035 wants two backups of Heavy too: back up Heavy, add a line to a new file in `phase8/saves/heavy`, press Refresh and back it up again. Where an item names `Delta saves`, it is `<test folder>/phase8/Delta saves`.

## Steps

### 1. UIA-010: Remove a game from the list

**Precondition:** the three-game test data, freshly reset; a list of the files in the three save folders and in the backup folder; Alpha is selected.

**Steps:**

1. Open Alpha's menu (right-click, or "More actions for Alpha") and choose "Remove from list…". Read the dialog, then press Enter. Open it again and press Esc.
2. Choose "Remove from list…" for Alpha again and press "Remove from list".
3. Remove Charlie the same way, then Bravo.
4. Compare the save folders and the backup folder with the list from before.

**Expected:** the dialog is titled "Remove Alpha from the list?" and reads "Nothing is deleted. The saves stay in {folder} and the backups stay in {folder}.", with the buttons "Remove from list" and "Cancel". Cancel is the default, so Enter and Esc change nothing and say nothing. Removing says "Removed Alpha from the list. Saves and backups were not deleted." and selects the next game of the same group (Bravo). Charlie is alone in its group, so removing it selects no game ("Select a game to see its backups and restore them."). Removing the last game shows the first-run window of UIA-004. No save file and no backup is deleted, changed or added. While a backup runs "Remove from list…" is off.

result: pass
observed: (translated from German) Steps 1 to 4 as expected. In the first run Bravo was not selected after Alpha; Alpha had been changed without a Refresh, so it probably still stood in another group. Repeated after a restart with both games under "Needs you": Bravo was selected, as expected. All 9 save and backup files unchanged by hash after the first run. "Remove from list…" was off while a backup of Heavy ran.
date: 2026-12-27

### 2. UIA-035: Delete one backup

**Use:** `heavy.json` for steps 4 to 8.

**Precondition:** **Do this only with test data: a confirmed delete removes a file for good.** The three-game test data (Alpha has two backups). For steps 4 to 8 a fresh copy with Heavy, whose save folder holds about 1 GB of data that does not compress, with two backups of it.

**Steps:**

1. Select Alpha. Rest the pointer on the delete button of its older backup, then press it. Read the question and press "Cancel". Open it again and press Enter, then Esc.
2. Open it again and press "Delete backup".
3. Look in Alpha's folder inside the backup folder.
4. Leave the application running. In `%LOCALAPPDATA%\SavegameBunker\journals` (create the folder if it is missing) make a new file `uia-broken.json` that holds the word `test`. Press delete on the remaining backup of Alpha, then on a backup of Heavy. Then remove `uia-broken.json` (only this file) and press delete on Alpha's backup once more and answer "Cancel". If the folder already holds another `.json` file, skip this step: a real restore is unfinished.
5. In Explorer open the folder that contains Heavy's save folder. In the application press "Restore…" on the older backup of Heavy and "Restore backup". As soon as a folder whose name contains `.savegamebunker-restore-tmp-` appears beside Heavy's save folder, end SavegameBunker in the Task Manager. If the restore finished first, start this step again.
6. Rename Heavy's save folder (add " moved" to its name). Start the application, answer "Not now" at "A restore was interrupted", and choose no other answer.
7. Select Heavy, press delete on one of its backups and read the dialog. Look in the backup folder.
8. Close the application, give the folder its old name back, start the application again, press delete on a backup of Heavy and answer "Cancel".

**Expected:** the button's tooltip reads "Delete the backup from {date}". The question is titled "Delete the backup from {date}?" (date and time), has a red warning sign, says "This permanently deletes the {size} backup of Alpha from {folder}. It can't be undone." and, below, "Your other backups and your current saves are not affected.". Its buttons are "Delete backup" (red, with a trash icon) and "Cancel", the default: Cancel, Enter and Esc delete nothing and say nothing. Confirming removes exactly that ZIP file and its row, says "Deleted the backup from {date}." and checks Alpha again; the other backup and the save folder are untouched. With the unreadable record of step 4 the dialog is titled "Backups of {game} can't be deleted right now", reads "SavegameBunker couldn't check whether a restore of this game is unfinished, so it deletes nothing. Close SavegameBunker and start it again: it then says what it couldn't read." and has Close as its one button, for Alpha and for Heavy. In step 7 it is titled "A restore of Heavy is unfinished" and reads "Its backups can't be deleted while that restore is unfinished, because one of them may be the only copy of the saves it replaced. To deal with that restore, close SavegameBunker and start it again.", with Close only, and no file is gone. In step 8 no recovery question comes, the leftover folder beside the save folder is gone and the delete question appears again.

result: pass
observed: Steps 1 to 3: ok (owner). Checked by hash: exactly the older ZIP of Alpha is gone, the other backup and the save folders are unchanged. Step 4: ok (owner) for Alpha and Heavy with the unreadable record; the normal question for Alpha came back after the record was removed. Steps 5 to 7: ok (owner); a script ended the app during extraction in place of the Task Manager. Step 8: ok (owner); the leftover folder and the restore record are gone and the save folder is complete.
date: 2026-12-27

### 3. UIA-036: Add a game by name and save folder

**Precondition:** the three-game test data; a new folder `<test folder>/Delta saves` with one file.

**Steps:**

1. Press "Add game" under the list. Read the dialog and try to use the window behind it.
2. Type the name "***", then "alpha", then "Delta test". Leave "Save folder" empty.
3. Type a folder that does not exist, then the folder that contains the backup folder. Then press "Browse…" and pick "Delta saves".
4. Press Esc and look at the games list file. Open the dialog again, fill it the same way and press "Add game".
5. Type "zzz" into the search box, press "Add game…" and close the dialog with "Cancel".

**Expected:** the dialog is titled "Add a game", with "Name", "Save folder", "Browse…", "Add game" and "Cancel"; the window behind it takes no input. "Add game" is off while the name is blank or the folder cannot be used. "***" says "SavegameBunker couldn't turn that name into a save-folder name — add a letter or number to it.", and "alpha" says "A game with a very similar name is already in your list. Try a slightly different name.", both with an error icon. The line under the folder reads "This folder isn't there." or the overlap text that names the backup folder. The picker is titled "Choose the save folder of the new game", and the picked folder reads "Folder found · 1 file, {size}". Esc leaves the games list file as it was. Adding says "Added Delta test.", lists and selects the game ("Never backed up") and writes it to the games list. In the smallest window at 150 percent "Browse…" is reached by scrolling inside the dialog (known limit, UIA-051).

result: fail
observed: (translated from German) "When C:/Dev/SavegameBunker-UAT/phase8 is in Save folder I cannot click Browse, only after I clear it first. Is that right? Everything else is fine from my side." Not right: gap G-08-3. After the dialog closed: "I just had an error message, something went wrong, with a link to the log file, that I had to click away several times, about 5 times, before I got back into the app": gap G-08-3-2. The games list file was unchanged after Esc (checked). Steps 4 (add) and 5: ok (owner); Delta test is in the games list file.
date: 2026-12-27

### 4. UIA-037: Suggestions while typing a game name

**Precondition:** the three-game test data; the application is running. Nothing needs to be added to the list in steps 1 to 3.

**Steps:**

1. Open "Add game", type "hi-fi" slowly, and move through the list with Down and Up. Press Esc once.
2. Type "a", read the line under the rows, then type "hi-fi" again and take a row with Enter. Take another one with a click.
3. Type your own folder into "Save folder" first, then take a suggestion.
4. Take a suggestion whose line says "no folder yet", press "Add game", open the dialog again and type the same name.

**Expected:** up to eight rows open under the name; a blank name shows none. A row shows the name, "also known as {name}" where another name matched, and the folder with "folder found" or "no folder yet". More matches than rows add "{n} of {m} matches · keep typing to narrow it down"; a text that matches nothing says "No known game matches. You can still add it by choosing its save folder.". Down and Up stop at the ends; Esc and Enter end the list, not the dialog. Taking a row fills the name and an empty folder field, never over a folder you typed. A folder that does not exist yet is accepted from a suggestion, with "This folder doesn't exist yet. That's fine if the game hasn't saved yet.". The highlighted row has an accent bar on its left. The added game has a grey name and "In your list" in the list and cannot be taken. "hi-fi", "hi fi" and "hifi" all find "Hi-Fi Rush". Known limit: "pokemon" does not find "Pokémon".

result: pass
observed: (translated from German) "ESC does nothing at all, no effect. When an invalid path is in Save folder, choosing something else under Name does nothing, the save folder no longer changes. Please fix." Both fixed on 2026-12-27 by request of the owner: Esc did nothing once the focus had left the content of a dialog, for example after a click on a free spot (BHV-UI-148); a picked suggestion now replaces a folder the check refused (BHV-UI-260). Repeat by the owner: Esc still does nothing ("not that dramatic"). An Esc sent by a script to the same open window, with the list open and the focus in Name, closed the list, so the cause is not found: gap G-08-4, minor. Repeat with the fixed build (translated): "The hi-fi suggestion cannot be clicked because it is already in our games list. Another suggestion replaces the save folder as expected. Everything else is fine." Passed except for the Esc key of the owner (G-08-4).
date: 2026-12-27

### 5. UIA-038: Look up a game on PCGamingWiki

**Precondition:** the three-game test data; a test folder with one file.

**Steps:**

1. Open "Add game". With the name blank, look at "Look up the save location on PCGamingWiki" and rest the pointer on it.
2. Type the test folder into "Save folder", type the exact name of a known game (take one from the suggestions, press Esc to close the list) and press the link.
3. Type the name "Zzyzx Test" and press the link. Then close the dialog.
4. Open "Change save folder…" for Alpha and press the same link there. Cancel the dialog.

**Expected:** with a blank name the link is greyed and off, and its tooltip reads "Find game on PCGamingWiki". An exact name fills the form as a suggestion does, replaces the typed folder where the game's folder can be worked out on this PC, and opens no browser. "Zzyzx Test" opens the default browser on the PCGamingWiki search for that name. In "Change save folder…" the link opens the search for Alpha, the dialog stays open and nothing changes. A browser that does not start is said in red, with an error icon, under the link ("Could not open PCGamingWiki: {reason}").

**The browser:** say whether the default browser opened the right PCGamingWiki search. No agent pressed this link with a name that opens the browser.

result: pass
observed: (translated from German) "At a click on the PCGamingWiki link the save folder is overwritten with the known Hades save folder from the known-games list, and after that the link does not work, nothing happens at a click." Only with Hades. Built as expected above, as in v1, but by owner decision of 2026-12-27 the link now always opens the search and never changes the form (BHV-UI-265); the expected text above about the exact name no longer holds. Repeated with the changed build: "ok, everything fits" (translated), also the greyed link with its tooltip and the search for "Zzyzx Test".
date: 2026-12-28

### 6. UIA-039: Start adding a game by dropping its save folder

**Precondition:** the three-game test data; in Explorer a test folder that holds a folder, a second folder, a file and a shortcut to a folder.

**Steps:**

1. Drag the folder over the window, also over the title bar and the search box, and move it off again.
2. Drop it on the window, read the dialog, and while it is open drag the folder over the window again. Cancel.
3. Drag the file, the shortcut and both folders together over the window and drop them.
4. Start a backup of Heavy and drag the folder over the window while it runs.

**Expected:** while one existing folder is over the window, the whole window is tinted with a dashed accent border and a card reads "Drop to add this save folder as a game" with the folder; it goes when the pointer leaves or on the drop, and does not flicker while the pointer moves. The drop opens "Add a game" with the folder in "Save folder" and the name empty. A file, a shortcut or two folders give the no-drop cursor, show nothing and open nothing. While a dialog is open or an operation runs, nothing is accepted.

**Drag from Explorer:** an agent tried the drop with a drag source of its own, not with Explorer.

result: pass
observed: "ok, everything fits" (translated). Dragged from C:\Dev\SavegameBunker-UAT\drop, with the list that holds Heavy.
date: 2026-12-28

### 7. UIA-040: Find known games: list the hits and add the ticked ones

**Precondition:** the three-game test data. At least two known games outside the list have save data on this PC. If there are none, make them: in "Add game" note the folder of a suggestion that says "no folder yet", close the dialog, create that folder with one small file, and delete it after the test. Find games only reads; do not back up, restore or delete anything of a real game.

**Steps:**

1. Press "Find games". Read the dialog while it runs.
2. Read the results. Press "Select none", then "Select all", untick one hit, and hover over a folder.
3. Press Enter.
4. Start a backup of Heavy and look at "Find games".

**Expected:** "Looking for games on this PC" shows "{n} of {m} known games checked · {k} found so far", "Checking {game}…", a bar and "Cancel". "Find games on this PC" then reads "{n} games with save data found" ("1 game with save data found") with "Select all" and "Select none". The games are listed with the last played first, each ticked, with its name, "played {when}", its size and its folder; the whole folder is the tooltip. The add button reads "Add {n} games" ("Add 1 game"), follows the ticks and is off at zero; it is the default. Adding writes the ticked games at once and says "Added {n} games." ("Added {name}." for one). While something runs "Find games" is off.

result: pass
observed: "ok, everything fits" (translated). No game is installed on this PC, so the three hits were test folders with one small file each (Hi-Fi Rush, Terminator: Resistance, The Banner Saga). The scan takes about 50 ms here.
date: 2026-12-28

### 8. UIA-041: Find known games: cancel and add nothing

**Precondition:** as UIA-040; a copy of the games list file.

**Steps:**

1. Press "Find games" and, while it runs, press "Cancel" (run again and press Esc). If the scan ends before you can, write that down.
2. Press "Find games" and press "Cancel" in the results.
3. Press "Find games", press "Select none" and press Enter.
4. Compare the games list file with the copy.

**Expected:** cancelling the scan says "Scan cancelled." and shows no results. Cancel in the results closes without a message. With no tick the add button reads "Add 0 games", is off, and Enter does nothing. The games list file is unchanged.

**Cancel on the running scan** was not reached by an agent.

**Owner, 2026-12-23 (translated from German):** "Cancel during the search" is impossible to test; all 1000 games are scanned within milliseconds. So step 1 needs no answer by hand. Steps 2 to 4 stay open.

result: pass
observed: "ok, everything fits" (translated) for steps 2 and 3. Step 1 was not done: the scan ends too fast (see above). Step 4 was checked by the agent: the hash of the games list file is the same before and after.
date: 2026-12-28

### 9. UIA-042: Find known games: what the scan left out

**Precondition:** as UIA-040.

**Steps:**

1. Press "Find games", leave one hit ticked and add it. Press "Find games" again.
2. Untick one hit, press the row "Already in your list {n}", then press it again.

**Expected:** the added game is not offered again. Below the list a row reads "Already in your list {n}"; opened, it shows "Not added again." and no name in place of the list, and closing it brings the list back with its ticks. A second row "Left out {n}", which names games that share a save folder, does not appear with the bundled table, which has none; its test is `FindGamesViewTests.The_results_dialog_has_two_closed_rows_for_what_was_left_out`.

result: pass
observed: "ok, everything fits" (translated). The hits were test folders with one small file each.
date: 2026-12-28

### 10. UIA-043: Find known games: nothing found

**Precondition:** as UIA-040.

**Steps:**

1. Press "Find games", press "Select all" and add every hit. Press "Find games" again and read the dialog.
2. Press Enter. Run it again and press "Add a game manually…".

**Expected:** the dialog is titled "No new games found" and reads "{n} known games checked." and "No save data for a game that could be added was found.", with "Add a game manually…" and "Close". Close is the default, so Enter and Esc end it without a change. "Add a game manually…" closes it and opens "Add a game".

result: pass
observed: "ok, everything fits" (translated).
date: 2026-12-28

### 11. UIA-049: Open the user guide from About

**Use:** the About dialog. The `help` folder of step 2 goes next to the built program, `src/SavegameBunker.App/bin/Release/net10.0-windows`.

**Precondition:** the About dialog is open. A v2 build ships no `help` folder, so it has no offline guide. For the offline run make `help/en/index.html` and `help/de/index.html` with any text next to the built `.exe`, and remove them after the test.

**Steps:**

1. Press "Open the user guide" without the `help` folder, then press it again.
2. Make the two files, start the application again and repeat.

**Expected:** About stays open and one line under the links says what was opened. Without the files the browser opens the guide on the web in the language Windows runs in (English or German) and the line reads "Opened the online user guide — no offline copy was found next to the SavegameBunker executable.". With them the file opens and the line reads "Opened the user guide.". A second press replaces the line and does not add one. A failure reads "Could not open the user guide: {reason}" in the error colour with an error icon; it cannot be produced by hand here and is held by the About tests.

**The guide link:** no agent pressed it.

result: pass
observed: "ok, everything fits" (translated), for the run without the help folder and for the run with it. The two help files were test pages and are removed.
date: 2026-12-28

### 12. UIA-050: Tooltips on the buttons and menus

**Precondition:** the three-game test data; Alpha is selected.

**Steps:**

1. Rest the pointer on Back up and the "more" button of the pane, on a backup's Restore… and delete buttons, on a group's chevron, on a truncated name or path, and on the PCGamingWiki link of "Add game", and wait for the tooltip.

**Expected:** each shows a tooltip: Back up "Back up this game (Ctrl+B)"; the more button "More actions for Alpha"; Restore… "Restore this backup" ("Restore this backup (Ctrl+R restores the newest)" on the newest); the delete button "Delete the backup from {date}"; the chevron "Collapse {group}" or "Expand {group}"; a disabled Back up or Restore says why it is disabled (UIA-018); a delete, "Add game" or "Find games" button that is off says why (SavegameBunker is busy, or for delete "Connect the backup drive first."); a truncated name or path shows its full text; the link "Find game on PCGamingWiki". Every icon-only button has a tooltip.

result: pass
observed: "ok" (translated). Done with the list that holds Heavy, so also with a backup running.
date: 2026-12-28

### 13. UIA-051: The window stays usable at 125 and 150 percent

**Precondition:** the three-game test data plus Heavy; a test folder in Explorer. Windows display scale set to 100%, then 125%, then 150%; repeat once with a larger Windows text size.

**Steps:**

1. At each setting, make the window as small as it goes (1000 by 500) and look at the band, the rows, the detail pane and the status bar, in both themes.
2. At each setting open the menu of a game, the "more" menu and the Settings menu, and the suggestion list under the name in "Add game".
3. At each setting open every dialog: "Add game", "Change save folder…", "Remove from list…", the delete question and its refusal (UIA-035), the restore question, "Find games" (while it runs, its results and "No new games found"), "Change backup folder…" with its copy offer, and About after "Open the user guide".
4. At 150%, drag a folder from Explorer onto the window (UIA-039).

**Expected:** nothing is clipped or pushed out of the window. Every menu entry and every suggestion row is whole and on the screen; a menu that is higher than the screen allows scrolls. A dialog keeps its title and buttons in view and its middle scrolls, opened at the top. The drop overlay stays inside the window. Known limits at 150% in the smallest window: "Add a game" needs scrolling to reach "Browse…", and "Find games on this PC" shows one game at a time.

Do the three scales (100, 125 and 150 percent) as written, and repeat once with a larger Windows text size.

result: pass
observed: "ok" (translated) at 150 percent, also in the light theme and with a folder dragged over the window; then "ok, the text in the app got larger" for 125 percent, 100 percent and a larger Windows text size.
date: 2026-12-28

### 14. UIA-053: Choose the theme for the session

**Precondition:** the three-game test data plus Heavy; Windows is set to dark; the application is running.

**Steps:**

1. Open the Settings menu and read the entries under "Theme".
2. Choose "Light". Open the Settings menu, a game's menu and About.
3. Change the Windows setting to light and back to dark.
4. Choose "Follow Windows", change the Windows setting again, then choose "Dark".
5. Start a backup of Heavy and choose "Light" while it runs.
6. Close the application, start it again and open the Settings menu.

**Expected:** the menu shows the caption "Theme" with "Follow Windows", "Light" and "Dark"; exactly one is checked, "Follow Windows" at the start. "Light" repaints the window, menus and dialogs at once, and nothing keeps the colours of the other theme. A chosen theme stays when the Windows setting changes. "Follow Windows" takes the setting at once and follows it again. The entries work while a backup runs. The choice is not saved: the next start follows Windows. The chosen entry has a check mark and the two others have no box.

**Live change of the Windows theme** (steps 3 and 4) was not tried by an agent.

result: pass
observed: "ok, everything fits" (translated), also for the live change of the Windows theme.
date: 2026-12-28

### 15. D-02: a restore was interrupted, so nothing of that game is deleted

**Use:** `heavy.json`, test data only. This is steps 5 to 8 of UIA-035; answer here for the refusal itself.

**Expected:** while the restore of Heavy is unfinished, delete on a backup of Heavy says "A restore of Heavy is unfinished", names the next step (close SavegameBunker and start it again) and has Close as its one button. No file is gone. Delete on a backup of Alpha still asks. The status bar names the backup folder while the recovery question is open.

result: pass
observed: ok (owner), tried together with test 2, steps 5 to 7. No backup file is gone (checked in the folder).
date: 2026-12-27

### 16. Keyboard focus in the dark theme

**Steps:** with the dark theme, use only the keyboard. Tab through one backup row of Alpha (Restore... and the delete button). Press "Find games" and Tab through the results, including the rows "Already in your list" (make one by adding a hit first). Open About from the Settings menu and Tab through its links and Close.

**Expected:** every control that has the focus shows a focus frame you can see.

result: pass
observed: "ok, everything fits" (translated).
date: 2026-12-28

### 17. UIA-047: the unexpected-failure report

The item needs a build with a diagnostic hook that raises an error on purpose. The v2 build has none, so the item stays blocked; the automated tests BHV-UI-227 and BHV-UI-228 raise the errors in-process.

**Question:** do you accept the automated tests for UIA-047, or do you want a diagnostic hook so you can try it yourself?

result: confirm
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". The automated tests are accepted. The owner also saw the real dialog in test 3.
date: 2026-12-28

### 18. Texts of Phase 8 that section 16 of the UI-SPEC does not list (review item 11, section 16)

These are drafts until you confirm or reword them. `{0}` marks a value.

| Key | Text |
|-----|------|
| `About_Guide` | Open the user guide |
| `About_GuideOpened` | Opened the user guide. |
| `About_GuideOnline` | Opened the online user guide — no offline copy was found next to the SavegameBunker executable. |
| `About_GuideFailed` | Could not open the user guide: {0} |
| `Wiki_Tooltip` | Find game on PCGamingWiki |
| `Wiki_Refused` | SavegameBunker can only open PCGamingWiki in the browser. |
| `Wiki_Failed` | Could not open PCGamingWiki: {0} |
| `Drop_Overlay` | Drop to add this save folder as a game |
| `Remove_Title` | Remove {0} from the list? |
| `Remove_Body` | Nothing is deleted. The saves stay in {0} and the backups stay in {1}. |
| `Remove_BodyNoBackups` | Nothing is deleted. The saves stay in {0}. |
| `Remove_Confirm` | Remove from list |
| `Remove_Saved` | Removed {0} from the list. Saves and backups were not deleted. |
| `Find_ScanningTitle` | Looking for games on this PC |
| `Find_Progress` | {0} of {1} known games checked · {2} found so far |
| `Find_Checking` | Checking {0}… |
| `Find_ResultsTitle` | Find games on this PC |
| `Find_AddOne` | Add 1 game |
| `Find_AddMany` | Add {0} games |
| `Find_Added` | Added {0} games. |
| `Find_Played` | played {0} |
| `AddGame_Busy` | SavegameBunker is busy. Add the game when it has finished. |
| `Find_Busy` | SavegameBunker is busy. Choose Find games again when it has finished. |
| `Find_NothingTitle` | No new games found |
| `Find_Found` | {0} games with save data found |
| `Find_Found_One` | 1 game with save data found |
| `Find_SelectAll` | Select all |
| `Find_SelectNone` | Select none |
| `Find_Already` | Already in your list {0} |
| `Find_AlreadyNote` | Not added again. |
| `Find_LeftOut` | Left out {0} |
| `Find_LeftOutShared` | Shares its save folder with another game |
| `Find_NothingBody` | {0} known games checked. |
| `Find_NothingBody_One` | 1 known game checked. |
| `Find_NothingReason` | No save data for a game that could be added was found. |
| `Find_TakenTitle` | Added {0} games |
| `Find_TakenTitle_One` | Added 1 game |
| `Find_TakenTitle_Nothing` | Nothing was added |
| `Find_TakenBody` | Already in your list: |
| `Find_LeftOutBody` | Not added: |
| `Find_LeftOutOverlap` | {0} · its save folder and your backup folder overlap |
| `Find_LeftOutTaken` | {0} · already in your list |
| `Find_Cancelled` | Scan cancelled. |
| `Delete_Title` | Delete the backup from {0}? |
| `Delete_Body` | This permanently deletes the {0} backup of {1} from {2}. It can't be undone. |
| `Delete_BodyOthers` | Your other backups and your current saves are not affected. |
| `Delete_BodyOthersNoSaves` | Your other backups are not affected. |
| `Delete_OnlyBackup` | This is the only backup of {0}. Your current saves are not affected. |
| `Delete_OnlyBackupNoSaves` | This is the only backup of {0}, and there are no saves on this PC. After this, nothing is left to restore. |
| `SaveFolder_WholeFolder` | This is a whole Windows folder, not the folder of one game. A restore replaces everything in it. |
| `SaveFolder_IsFile` | This is a file. Choose the folder it is in. |
| `FolderChoice_Variable` | SavegameBunker can't use a path with {0} in it. |
| `AddGame_BackupsWaiting_One` | Your backup folder already holds 1 backup under this name. It will show up with this game. |
| `AddGame_BackupsWaiting_Many` | Your backup folder already holds {0} backups under this name. They will show up with this game. |
| `Detail_Backups_ShowOlder` | Show older backups ({0} more) |
| `Detail_Backup_AheadNote` | Dated in the future, so it is listed last. The clock was probably wrong. |
| `Delete_Confirm` | Delete backup |
| `Delete_Done` | Deleted the backup from {0}. |
| `Delete_LockedTitle` | A restore of {0} is unfinished |
| `Delete_LockedBody` | Its backups can't be deleted while that restore is unfinished, because one of them may be the only copy of the saves it replaced. To deal with that restore, close SavegameBunker and start it again. |
| `Delete_CannotCheckTitle` | Backups of {0} can't be deleted right now |
| `Delete_CannotCheckBody` | SavegameBunker couldn't check whether a restore of this game is unfinished, so it deletes nothing. Close SavegameBunker and start it again: it then says what it couldn't read. |
| `Delete_Failed_Title` | The backup of {0} wasn't deleted |
| `Delete_NoAccess` | SavegameBunker couldn't get at the file. Check that you may delete files in the backup folder, then try again. |
| `Delete_Busy` | SavegameBunker is busy. Delete the backup again when it has finished. |
| `Delete_Tip` | Delete the backup from {0} |

result: confirm
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". The texts stay as they are, except the two of question 20.
date: 2026-12-28

### 19. Find games does not name the games already in the list (review item 12, section 10)

"Already in your list {n}" opens to "Not added again." without the games' names, while "Left out {n}" names its games. The reason given in the code is decision D-06. **Question:** keep it, or list the names?

result: confirm
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". Keep it without the names.
date: 2026-12-28

### 20. Wording of the guide and wiki failures (review item 13, section 9)

They say "Could not open ..." where the rest of the app writes "couldn't", append the raw Windows error text and give no next step. The tooltip of the wiki link ("Find game on PCGamingWiki") words the act differently from its label ("Look up the save location on PCGamingWiki"). **Question:** keep or reword?

result: change
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". `Wiki_Failed` and `About_GuideFailed` now read "Couldn't open ...". `Open_Failed` had the same wording and was changed with them. The Windows error text and the tooltip stay. Done on 2026-12-28.
date: 2026-12-28

### 21. Spacing off the 4/8/12/16/24/32 scale (review item 9, section 2)

Only the gap in the delete question was changed (it is now 8). Gaps and padding of 2, 6, 10, 20, 28 and 36, and 12 for the offsets of dialog body, content and links, remain: they sit in the dialog template and dialogs that are partly older than Phase 8 (`ShellDialog.xaml`, `AboutView.xaml`, `KnownGameNameBox.xaml`, `MainWindow.xaml`). **Question:** leave them, or bring them onto the scale in a later change?

**Changed on 2026-12-24, owner: "fix the spacing".** The gaps are on the scale: in every dialog 16 under the title, 16 before content and note, 24 before the buttons, and the text starts at 32, under the title. Kept off the scale on purpose: the 2 that sets a small icon on its line of text, the overlap of the stacked monograms, and the library's own 3 in the menus.

result: confirm
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". The spacing of 2026-12-24 stays.
date: 2026-12-28

### 22. The recovery question shows the time the restore began

The question reads "SavegameBunker closed while it was restoring {game} from the {date} backup ({date and time})." The time in brackets is when the restore began, not when the backup was made; it is right, but it reads like the backup's time. **Question:** keep the sentence, or change it (for example "... from the {date} backup. The restore started {date and time}.")?

result: change
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". The question now reads "... from the {date} backup. The restore started {date and time}." Done on 2026-12-28.
date: 2026-12-28

### 23. A very small save shows "0,0 KB"

A save folder of a few bytes shows "0.0 KB" (with your decimal sign). UI-SPEC section 12.3 asks for KB with one decimal below 10, so it was left. **Question:** keep it, or show small sizes differently (for example "0.1 KB" at least)?

result: confirm
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". At least "0.1 KB" for a folder that is not empty. That was already built on 2026-12-24 (commit 82c3046), so nothing had to be changed; the question above describes the state before it.
date: 2026-12-28

### 24. The drop overlay at the smallest window

In the smallest window the dashed border of the drop overlay runs through the text of the status bar and the window buttons (seen in the review's picture, without a finding number). **Question:** acceptable, or change it?

result: confirm
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". Acceptable as it is.
date: 2026-12-28

### 25. Ctrl+B and Ctrl+R on a game in a folded group (code review IN-02, decision D-04)

A game the search hides is never the target of the two shortcuts. A selected game whose group is folded still is: the detail pane shows it, but its row is not in view. **Question:** keep it, or should a folded group switch the shortcuts off too?

result: confirm
observed: The owner agreed with the recommendation (translated): "ok, I agree with all recommendations". Keep it: the shortcuts work on the game the detail pane shows.
date: 2026-12-28

### 26. Do you accept Phase 8 as complete?

Answer `confirm` to accept, or `change` with the list of changes.

result: pending
observed:
date:

## Summary

- total: 26
- pending: 1
- pass or confirm: 22
- fail or change: 3
- not possible: 0

## Owner feedback before the walk-through

2026-12-23, translated from German: "'Cancel during the search' is impossible to test; all 1000 games are scanned within milliseconds. The design as a whole could be better and is still somewhat imprecise / overloaded. Otherwise good work. I will do the UAT as soon as I have time."

This is not the acceptance: every result above stays as it is.

## Gaps

A failed case or a requested change becomes a gap for `/gsd-plan-phase 8 --gaps`.

- **G-1, design (owner, 2026-12-23):** the design as a whole is somewhat imprecise and overloaded. Open: which windows and elements are meant. The UI review points the same way for precision: spacing got its lowest score (2/4, finding 9). It has no finding about overload. The spacing was fixed on 2026-12-24 (question 21). **Closed on 2026-12-28 by the owner (translated):** "I no longer find the design overloaded, it is fine as it is, please close."

```yaml
- gap_id: G-08-3
  truth: "Browse… opens the folder picker whatever the Save folder field holds, and starts in the typed folder when it exists"
  status: resolved
  resolved: "2026-12-27, by request of the owner. PickerFolder turns the start folder into a full path with backslashes (BHV-UI-319); checked in the real app with /, \\\\?\\ and \\ paths: the picker opens each time, no error in the log. Confirmed by the owner on 2026-12-27."
  reason: "User reported (translated): when C:/Dev/SavegameBunker-UAT/phase8 is in Save folder I cannot click Browse, only after I clear it first"
  severity: major
  test: 3
  root_cause: "ShellPlatform.PickFolderAsync passes the typed folder to OpenFolderDialog.InitialDirectory as it is. With forward slashes the shell refuses the path and ShowDialog throws ArgumentException (app log, 5 times on 2026-12-27, 20:32 UTC), so no picker opens. A folder that does not exist is not passed on, so it does not fail."
  artifacts:
    - path: "src/SavegameBunker.App/Infrastructure/ShellPlatform.cs"
      issue: "InitialDirectory takes the start folder without turning / into \\"
  missing:
    - "Normalise the start folder before it goes to the picker; the first-backup folder dialog and Change save folder use the same method"
    - "A test of the start folder; the tests use FakePlatform, so the real picker call is not covered"
  debug_session: ""

- gap_id: G-08-3-2
  truth: "A failure that repeats while a dialog is open is reported once, and the player learns of it where it happened"
  status: resolved
  resolved: "2026-12-27, by request of the owner. The same report is shown once while it is open or waits (BHV-UI-228). A different failure still gets its own dialog, and a report still waits until an open dialog is closed. Accepted by the owner on 2026-12-28."
  reason: "User reported (translated): I just had an error message, something went wrong, with a link to the log file, that I had to click away several times, about 5 times, before I got back into the app"
  severity: major
  test: 3
  root_cause: "ShellViewModel.ReportUnexpected queues one report dialog per failure and merges none. While Add a game is open the reports wait, so a press on Browse… seems to do nothing, and all of them come one after the other when it closes."
  artifacts:
    - path: "src/SavegameBunker.App/ViewModels/ShellViewModel.cs"
      issue: "ReportUnexpected adds a dialog for every failure, also for the same one again"
  missing:
    - "Merge equal reports that are still waiting into one"
    - "Say a failure of Browse… in the open dialog"
  debug_session: ""

- gap_id: G-08-4
  truth: "Esc closes the suggestion list, and with the list closed the dialog"
  status: resolved
  resolved: "Closed without a fix on 2026-12-28 by decision of the owner (not important). The cause is not known. Checked on the PC: no program holds Esc as a global hotkey, and there is no key remap in Windows or PowerToys. A keyboard hook of another program was not ruled out."
  reason: "User reported (translated): no, Esc does nothing at all; it is not that dramatic"
  severity: minor
  test: 4
  root_cause: "Not found. A synthetic Esc works in the same state of the same window; the key press of the owner does not. Whether their Esc key works in other programs is not clear from the answer."
  artifacts: []
  missing:
    - "Find out whether the key press reaches the window"
  debug_session: ""
```
