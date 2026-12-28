---
status: complete
phase: 07-app-shell
source: [07-14-PLAN.md, 07-10-SUMMARY.md to 07-13-SUMMARY.md, 06-UI-SPEC.md, ui-acceptance-script.md]
started: 2026-12-18
updated: 2026-12-28
---

# Phase 7 UAT: what only the owner can do

Every result below starts as `pending`. On 2026-12-28 the owner asked Claude to run the steps as far as possible; those results say "Run by Claude", were made with test data in the real app with real mouse and keyboard input, and are not the owner's own look. All other results are the owner's. The phase is complete when every result is answered; a step that is skipped stays pending and the phase stays open.

## Gate before this file

CI run 52196417356 on commit `3cf80c9`, 2026-12-28 (the commits after it change only `.planning/`):

- Windows: Acceptance (V2) 426 passed, 1 skipped; Acceptance.V1 352 passed, 22 skipped; Core.Tests 1528 passed, 3 skipped; App.Tests 1407 passed, 0 skipped. No failure.
- Linux: Core.Tests 1464 passed, 67 skipped; Acceptance (V2) 374 passed, 53 skipped. No failure.
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`, local: 0 errors, 0 warnings.

A green gate is not your acceptance. The steps below are.

## How to use this file

- Answer each `result:` with `pass`, `fail` or `not possible` (for assumptions and drafts: `confirm` or `change`). Add one sentence under `observed:` and the date under `date:`.
- **Test data only.** Every restore in this file replaces a folder. Run it only against the test folders named here, never against a folder that holds real saves, and never with the games list of your daily use.
- Start the app with a test games list as its argument, so your real `games.json` is never touched: `dotnet run -c Release --project src/SavegameBunker.App -- <games list>`. The app still writes its own settings and log under `%LOCALAPPDATA%\SavegameBunker`; that is by design.
- The three-game data and Heavy exist already in the test folder of the Phase 8 walk-through; a fresh copy for this phase is in `phase7` (`phase7/three.json`, `phase7/heavy.json`).
- Close any other copy of the app first: a second copy is turned away by the single-instance guard.

## Order of the walk-through (updated 2026-12-28)

Phase 8 was accepted on 2026-12-28, so this file was brought up to date and its items were put into steps that share one state of the test data. The sections below keep every item and its own result; an answer to a step is written to each item it covers, and an item the answer does not cover stays pending.

| Step | What you do | Items |
|------|-------------|-------|
| 0 | Decide the proposals P1 to P4 below | P1 to P4 |
| 1 | Start, reminder, list, facts, status bar, About, theme; look at the default size in light and dark | UIA-001, 002, 012, 016, 048, 052; 4.1, 4.2 |
| 2 | Back up one game, small and large; unchanged game; cancel; close while it runs | UIA-020, 021, 022, 023, 044, 058, 059 (step 1) |
| 3 | Back up several games, from the reminder, the band and a selection; one that fails | UIA-003, 015, 024, 025, 026, 027, 059 (step 2) |
| 4 | Restore one game and several; decline; a refused restore | UIA-028 to 034, 046 |
| 5 | First backup folder, change it, copy the backups, a failed backup | UIA-008, 019, 045, 055 |
| 6 | The games list file: absent, broken, damaged entry, changed outside, Refresh, reopen | UIA-004 to 007, 017, 060, 061 |
| 7 | Save folder of a game, open it, search, notes, switched-off buttons | UIA-009, 011, 013, 014, 018 |
| 8 | Interrupted restore, leftover folder, closing during long work | UIA-054, 056, 057, 063, 064 |
| 9 | Keyboard, shortcuts behind a dialog, window place and settings file | UIA-062, 065, 066 |
| 10 | Smallest window, 250 games, five start times | 4.3 to 4.6; 5 |
| 11 | Restore cases on the real file system | 1 (case 9), 2 (case 10), 3 (case 7) |
| 12 | A copy of a v1 backup folder | 6 |
| 13 | Assumptions, open points, texts, lines for CLAUDE.md | 7.1 to 7.3; 8 |
| 14 | Acceptance of the window | UI review findings; 4.8 |

Already answered in the Phase 8 walk-through and carried over below: UIA-047 and UIA-050.

### Proposals (accepted by the owner on 2026-12-28)

Every item of the script names behaviour entries that have automated v2 tests, so the tests alone are no reason to skip an item. The proposals pick the parts that are hard to do by hand or repeat another item.

#### P1: one theme per item

Run the items in the theme you use every day instead of twice. Light and dark are compared in 4.1 to 4.4 and UIA-052, and `ScalingTests` checks the dialogs and menus in both themes.

result: confirm
date: 2026-12-28
observed: "yes to all" (translated).

#### P2: items accepted on their automated tests

UIA-022 and UIA-027 (buttons off while something runs), UIA-029 and UIA-030 (several-games restore declined, or one game without a backup), UIA-065 (shortcuts behind an open dialog), and these parts: UIA-007 step 2 (no editor for `.json`), UIA-056 step 3 (folder changed while the question is open), UIA-062 step 2 (second screen removed), UIA-063 steps 2 to 4 (closing in a bulk run, a copy and the final step). Everything else is done by hand.

result: confirm
date: 2026-12-28
observed: "yes to all" (translated).

#### P3: another way to make an interrupted restore

For UIA-054, 056 and 064, end the process while Heavy is being restored and rename its save folder before the next start, as in 08-UAT.md test 2, instead of hitting the short moment of the swap. This shows only the choices that this state allows; the other choices then rest on the tests of BHV-UI-188 to 192.

result: confirm
date: 2026-12-28
observed: "yes to all" (translated).

#### P4: no separate UI review of Phase 7

The separate `/gsd-ui-review` for Phase 7 was not run. `08-UI-REVIEW.md` audited the Phase 8 surfaces and the parts of the window, menu and dialogs they share, not the whole main window. Either accept that together with your own look in 4.1 to 4.4, or have the review run before step 14.

result: confirm
date: 2026-12-28
observed: "yes to all" (translated).

### 0. Test folder, helper and the generated worlds

Pick an empty folder on a local NTFS drive for all test data and write it for `<test folder>` below (forward slashes are fine). Run the commands in PowerShell 7 (`pwsh`). Marks such as `<test folder>` are yours to fill in; this file contains no path of any machine.

**Helper** (run it again whenever you open a new terminal). It lists a folder as one line per entry; two listings of an unchanged folder are identical:

```powershell
$T='<test folder>'; $list={ param($p) Get-ChildItem $p -Recurse -Force -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch 'System Volume Information|\$RECYCLE' } | Sort-Object FullName | ForEach-Object { '{0}|{1}|{2:o}' -f $_.FullName,$_.Length,$_.LastWriteTimeUtc } }
```

**The 100-game and the 250-game test worlds** (one command; run it again as often as you like, it overwrites only `<test folder>/world100` and `<test folder>/world250`). Every 10th game gets no save folder, so the list also has the "No save data yet" group:

```powershell
$T='<test folder>'; foreach($n in 100,250){ $w="$T/world$n" -replace '\\','/'; $b="$w/backups"; $null=New-Item -ItemType Directory -Force $b; $g=foreach($i in 1..$n){ $id='game{0:D3}' -f $i; $s="$w/saves/$id"; if($i%10 -ne 0){ $null=New-Item -ItemType Directory -Force $s; foreach($f in 1..3){ Set-Content "$s/slot$f.sav" ("$id slot $f " * 200) } }; [ordered]@{id=$id; displayName="Test Game $i"; saveDirTemplate=$s} }; [ordered]@{backupRoot=$b; games=@($g)} | ConvertTo-Json -Depth 4 | Set-Content "$w/games.json" }
```

It writes `<test folder>/world100/games.json` and `<test folder>/world250/games.json`, each with an empty `backups` folder and 3 small files per save folder. The agent that prepared this file ran the same command once in a throw-away folder outside the repository to prove that it works; nothing of that is kept.

## 1. Case 9: restore over a save folder with an online-only OneDrive subfolder (RST-12, IN-04)

> **Warning: use test data only, never real saves.** The OneDrive folder below must be a new folder made for this test. If anything outside the old save folder changes, stop and do not run case 10 or case 7.

**Needs:** a signed-in OneDrive client and a test folder inside OneDrive, written `<OneDrive test folder>` here.

**Expected:** the old save folder, including the online-only subfolder, is deleted as content. Nothing outside it changes: the `outside` folder lists the same before and after, and no extra folder is left next to `saves` (a leftover would be named `saves.savegamebunker-restore-...`).

**Steps:**

1. Make the test files (PowerShell, after the helper of section 0):

```powershell
$b='<OneDrive test folder>/uat9'; $null=New-Item -ItemType Directory -Force "$b/saves/online","$b/outside/sub"; Set-Content "$b/saves/slot1.sav" 'original'; $r=New-Object byte[] 5MB; (New-Object Random).NextBytes($r); [IO.File]::WriteAllBytes("$b/saves/online/big.dat",$r); Set-Content "$b/outside/note.txt" 'keep'; Set-Content "$b/outside/sub/keep.txt" 'keep'
```

2. Write the games list `<test folder>/uat9.json` (the backups go to a local folder outside OneDrive):

```json
{ "backupRoot": "<test folder>/uat9-backups", "games": [ { "id": "uat9", "displayName": "UAT case 9", "saveDirTemplate": "<OneDrive test folder>/uat9/saves" } ] }
```

3. Start the app with `<test folder>/uat9.json` and press Back up for "UAT case 9". (Reading the files downloads `big.dat`; that is expected, OD18.)
4. In Explorer wait until OneDrive shows the files as synced, right-click the folder `uat9/saves/online` and choose "Free up space". The folder and `big.dat` now show the cloud icon (online-only). Then add a file `uat9/saves/changed.sav`, so the restore has something to put back.
5. List the folder outside the save folder and keep the listing: `& $list "$b/outside" > "$T/uat9-before.txt"` (with `$b` as in step 1).
6. In the app select the game, press Restore... on the backup, confirm the question, and watch the band until it ends.
7. List again and compare: `Compare-Object (Get-Content "$T/uat9-before.txt") (& $list "$b/outside")`. No output means nothing outside changed. Then list the folder `uat9` itself (`Get-ChildItem $b -Force | Select-Object Name`) and check that no `saves.savegamebunker-restore-...` folder is left.

**Write down:** the text the window showed at the end (one sentence), whether `changed.sav` is gone and `online/big.dat` is back, the output of the comparison (empty or the lines), and whether a leftover folder or a leftover notice appeared.

### 1.1 Case 9 result

result: not possible
date: 2026-12-28
observed: "case 9 not possible" (translated): no OneDrive client is installed on this PC.

## 2. Case 10: restore over a save folder with a mounted volume inside (RST-12)

> **Warning: use test data only, never real saves, and never a real disk.** Use a small virtual disk (VHD) that holds nothing but test files. Do not mount a partition with data you need. If a file on the mounted volume changes, or anything outside the old save folder changes, stop and do not run case 7. Run this only after case 9 passed.

**Needs:** an elevated PowerShell and Disk Management (administrator), and `<test folder>` on an NTFS drive.

**Expected:** the mount point is removed as a link and no file on the volume is touched, or the old folder stays and the window names it as a leftover. The listing of the volume, read through its own drive letter, is identical before and after.

**Steps:**

1. Make the folders (elevated PowerShell, after the helper of section 0): `$c="$T/uat10"; $null=New-Item -ItemType Directory -Force "$c/saves/mount","$c/outside"; Set-Content "$c/saves/slot1.sav" original; Set-Content "$c/outside/note.txt" keep`
2. Disk Management: Action, Create VHD, location `<test folder>/uat10.vhdx`, 100 MB, dynamic. Initialize the new disk, make a simple NTFS volume and give it a drive letter, written `<spare letter>` here.
3. Right-click that volume, Change Drive Letter and Paths, Add, "Mount in the following empty NTFS folder", and choose `<test folder>/uat10/saves/mount`. The volume now has two paths: the drive letter and the folder.
4. Put test files on the volume through the drive letter: `Set-Content "<spare letter>:/canary1.txt" volume; $null=New-Item -ItemType Directory -Force "<spare letter>:/dir"; Set-Content "<spare letter>:/dir/canary2.txt" volume`. Check that `<test folder>/uat10/saves/mount/canary1.txt` shows the same file.
5. Write the games list `<test folder>/uat10.json` with the game id `uat10`, the display name `UAT case 10`, `saveDirTemplate` `<test folder>/uat10/saves` and `backupRoot` `<test folder>/uat10-backups`. Start the app with it and press Back up. Write down what the window said (the backup may skip or report the mount; that is part of what you record).
6. Change `saves/slot1.sav`. List the volume and the outside folder and keep the listings: `& $list "<spare letter>:/" > "$T/uat10-before-vol.txt"; & $list "$T/uat10/outside" > "$T/uat10-before-out.txt"`.
7. In the app press Restore... on the backup, confirm, and watch the band until it ends. Write down any dialog or notice.
8. Compare: `Compare-Object (Get-Content "$T/uat10-before-vol.txt") (& $list "<spare letter>:/")` and the same for the outside folder. No output means no change. In Disk Management check that the volume is still there and which paths it lists now.
9. Clean up: Disk Management, right-click the disk, Detach VHD (do not tick delete), then delete `<test folder>/uat10.vhdx` and `<test folder>/uat10`.

**Write down:** what the window said at the end, whether the mount path is gone from the new `saves` or an `...-old-...` leftover is named, both comparison outputs (empty or the lines), and the paths Disk Management lists after the restore.

### 2.1 Case 10 result

result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request. The owner allowed the script with administrator rights that made and removed the virtual disk. The backup held slot1.sav and nothing of the volume, and the window did not mention the mount. After the restore slot1.sav had its old content, and the window named the old folder as a leftover ("A folder from this restore is still at ..."). The mount point stayed in that leftover folder. Volume and outside folder: both comparisons empty, contents included. Paths after the restore: the drive letter and the mount inside the leftover folder. Run although case 9 was not possible.

## 3. Case 7: restore a game whose save folder is under a OneDrive-redirected Documents (RST-03, RST-12)

> **Warning: use test data only, never real saves.** The folder below is new and holds only files made for this test. Run it only after case 9 and case 10 passed.

**Needs:** a Windows account whose Documents folder is redirected into OneDrive (Known Folder Move) with the OneDrive client running. Check: `[Environment]::GetFolderPath("MyDocuments")` points into your OneDrive folder (write down only yes or no, not the path). Without that, record `not possible` and the reason.

> **Note 2026-12-28:** on the development PC, Documents is not inside OneDrive and the OneDrive client was not running. Case 7 is `not possible` there unless you turn the folder backup of OneDrive on, which would move your real Documents; do not do that for this test. Case 9 needs the client started and signed in.

**Expected:** the restore works (the saves are the backup's files), or it fails with a dialog that names the locked file and leaves the saves as they were.

**Steps:**

1. Make the test files: `$d=Join-Path ([Environment]::GetFolderPath("MyDocuments")) "SavegameBunkerUAT7"; $null=New-Item -ItemType Directory -Force "$d/saves","$d/outside"; Set-Content "$d/saves/slot1.sav" original; Set-Content "$d/saves/slot2.sav" original; Set-Content "$d/outside/note.txt" keep`
2. Write `<test folder>/uat7.json` with the game id `uat7`, the display name `UAT case 7`, `saveDirTemplate` `%DOCUMENTS%/SavegameBunkerUAT7/saves` and `backupRoot` `<test folder>/uat7-backups`. Start the app with it and press Back up.
3. Change `slot1.sav` and add `changed.sav`. List the outside folder: `& $list "$d/outside" > "$T/uat7-before.txt"`.
4. Press Restore... on the backup right away (OneDrive is probably still syncing the new files, which is the case that matters), confirm, and watch the band.
5. Compare the outside folder as in case 9 and look at `saves`: it holds the backup's files and no `changed.sav`.
6. Optional lock probe: hold a file open with `$f=[IO.File]::Open("$d/saves/slot1.sav","Open","Read","None")`, press Restore... again, confirm, and read the dialog. Release with `$f.Dispose()`. Expected: a dialog "UAT case 7 couldn't be restored" names the folder in use and says your saves were not changed.

**Write down:** the end text of the window for step 4, whether the saves and the outside listing are right, and the dialog text of step 6 if you ran it.

### 3.1 Case 7 result

result: not possible
date: 2026-12-28
observed: "enter not possible" (translated): the Documents folder of this PC is not redirected to OneDrive.

## 4. Acceptance of the window against 06-UI-SPEC.md

Walk the window as the owner, not as a checklist of green marks. Compare it with `.planning/phases/06-design/06-UI-SPEC.md` and the artboards in `.planning/phases/06-design/ui-spec`. Start `dotnet run -c Release --project src/SavegameBunker.App -- <test folder>/world100/games.json` for 4.1 to 4.4 (the reminder dialog asks first; answer Not now) and `<test folder>/world250/games.json` for 4.5 and 4.6. After "Back up all" once, the "Backed up" group exists too; change a few `slot1.sav` files by hand to fill "Needs you" again. Switch Windows between light and dark for each pair.

### 4.1 Default size, light theme

What to judge: layout, colours, text, spacing and the three zones agree with the spec and the artboards; nothing is cut off; every button is reachable without scrolling the title out of view.

result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole.

### 4.2 Default size, dark theme

What to judge: layout, colours, text, spacing and the three zones agree with the spec and the artboards; nothing is cut off; every button is reachable without scrolling the title out of view.

result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole.

### 4.3 Smallest size 1000 x 500, light theme

What to judge: layout, colours, text, spacing and the three zones agree with the spec and the artboards; nothing is cut off; every button is reachable without scrolling the title out of view.

result: pass
date: 2026-12-28
observed: Judged by Claude from a screenshot at 1000 x 500 with 100 games, at the owner's request: nothing cut off, every button in view.

### 4.4 Smallest size 1000 x 500, dark theme

What to judge: layout, colours, text, spacing and the three zones agree with the spec and the artboards; nothing is cut off; every button is reachable without scrolling the title out of view.

result: pass
date: 2026-12-28
observed: Judged by Claude from a screenshot at 1000 x 500 with 100 games, at the owner's request: nothing cut off, every button in view.

### 4.5 250 games: scrolling

Scroll the whole list with the wheel and by dragging. It should scroll smoothly, without a stall or a blank area.

result: pass
date: 2026-12-28
observed: "yes, scrolls smoothly" (translated). Seen by Claude: 250 games scrolled with the wheel from top to bottom, no blank area in the screenshots.

### 4.6 250 games: group headers (sticky or plain)

UI-SPEC section 5 asks for sticky group headers and allows plain headers as the fallback. Say which you see (sticky or plain) and whether you accept it. The spec accepts both; a header that jumps or draws over the rows is a fail.

result: pass
date: 2026-12-28
observed: Plain headers, "headers ok" (translated). Seen by Claude: plain headers, none drawn over the rows.

### 4.7 Every main-window item of the acceptance script

The script is `docs/wiki/behaviors/ui-acceptance-script.md`. The script has 66 items. The 53 below belong to this phase; the other 13 were answered in 08-UAT.md. Read the texts from the script, which was updated with Phase 8. Use the "Test data" section of the script (three games and a heavy one) and run each item in light and dark. The result is `pass` only if both pass, and `observed:` names the theme that failed. P1 proposes one theme per item.

#### UIA-001: Window title, size and icon

script: UIA-001
result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole.

#### UIA-002: The startup reminder, declined

script: UIA-002
result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole.

#### UIA-003: The startup reminder, accepted

script: UIA-003
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Back up 2 games in the reminder backed up both.

#### UIA-004: An absent games list is created from a template

script: UIA-004
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-005: A malformed games list is reported and left alone

script: UIA-005
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-006: Skipped entries and an unreachable backup folder are reported

script: UIA-006
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Three runs.

#### UIA-007: Open the games list in the editor

script: UIA-007
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Step 1: the list opened in the editor. Step 2 rests on its tests (P2).

#### UIA-008: Change the backup folder

script: UIA-008
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-009: Change a game's save folder

script: UIA-009
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-011: Open a game's save folder

script: UIA-011
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. The folder opened in the file manager set on this PC, not in Explorer; a missing folder was named.

#### UIA-012: Each game shows its state, group, facts and backups

script: UIA-012
result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole.

#### UIA-013: A note for paths that could not be read

script: UIA-013
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. The note, the partial backup, "Last backup incomplete" and the warning before a restore were seen.

#### UIA-014: Search narrows the list by name

script: UIA-014
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-015: Ticks are kept per game, across a search

script: UIA-015
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. The ticks were kept across the search and Refresh.

#### UIA-016: The status bar

script: UIA-016
result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole.

#### UIA-017: Refresh re-reads the games list

script: UIA-017
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-018: The commands enable by state

script: UIA-018
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-019: The first backup asks for a backup folder

script: UIA-019
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-020: Back up one game

script: UIA-020
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-021: A large backup shows a byte bar

script: UIA-021
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-022: Busy gating during one backup

script: UIA-022
result: pass
date: 2026-12-28
observed: Not run by hand. The owner accepted the automated tests for it (P2).

#### UIA-023: Closing while a backup runs asks first

script: UIA-023
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-024: Back up all changed

script: UIA-024
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-025: Back up the selected games, including hidden ones

script: UIA-025
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-026: A bulk backup with one failed game

script: UIA-026
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Alpha's save files were locked: "1 failed", "Failed: Alpha", reason in the pane, Bravo backed up.

#### UIA-027: Busy gating during a bulk run

script: UIA-027
result: pass
date: 2026-12-28
observed: Not run by hand. The owner accepted the automated tests for it (P2).

#### UIA-028: Restore the selected games, one question per game

script: UIA-028
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-029: Restore the selected games, every question declined

script: UIA-029
result: pass
date: 2026-12-28
observed: Not run by hand. The owner accepted the automated tests for it (P2).

#### UIA-030: Restore the selected games, one without an ordinary backup

script: UIA-030
result: pass
date: 2026-12-28
observed: Not run by hand. The owner accepted the automated tests for it (P2).

#### UIA-031: Restore one game from its detail pane

script: UIA-031
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-032: The backups list shows the backups

script: UIA-032
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Found and fixed: with the backup drive disconnected the card said "No backups yet". Checked again after the fix.

#### UIA-033: Declining the restore question changes nothing

script: UIA-033
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-034: A restore is refused with a named reason

script: UIA-034
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Without a backup, with a locked save, with an overlap and with a disconnected drive nothing was asked or changed.

#### UIA-044: A success is a brief message, not a dialog

script: UIA-044
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-045: A failure is a blocking dialog

script: UIA-045
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-046: A confirmation only agrees through its named button

script: UIA-046
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-047: An unexpected failure is reported and the app stays up

script: UIA-047
result: pass
date: 2026-12-28
observed: Carried over from 08-UAT.md test 17: the owner accepted the automated tests (BHV-UI-227, BHV-UI-228) instead of a diagnostic hook. The owner also saw the real dialog in test 3.

#### UIA-048: The About dialog

script: UIA-048
result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole. Changed during the step: the layout of About, "Copy version", and the title "{n} games need a backup". The last finding, the dialog jumped when its line came, was fixed after the answer.

#### UIA-050: Tooltips on the buttons and menus

script: UIA-050
result: pass
date: 2026-12-28
observed: Carried over from 08-UAT.md test 12: "ok" (translated).

#### UIA-052: The theme follows Windows

script: UIA-052
result: pass
date: 2026-12-28
observed: "then test: pass" (translated), given for step 1 as a whole.

#### UIA-054: The start asks in one order

script: UIA-054
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Made as in P3: process ended during the restore of Heavy, save folder renamed. "Put old saves back" gave the same bytes back; "Not now" asked again at the next start.

#### UIA-055: The copy offer, its cancel and its resume

script: UIA-055
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Found and fixed: a locked backup was reported as a failed write of the new file. Checked again after the fix.

#### UIA-056: Recovery after an interrupted restore

script: UIA-056
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. "Keep the folders and stop asking" left every folder. Step 3 rests on its tests (P2).

#### UIA-057: A leftover folder of an earlier restore is a notice, not a dialog

script: UIA-057
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. The leftover folder is named in the pane, and Open folder was pressed.

#### UIA-058: Back up anyway

script: UIA-058
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-059: Cancel of a backup and of a bulk run

script: UIA-059
result: pass
date: 2026-12-28
observed: Step 1: the owner found that Cancel did nothing; fixed, then "ok, cancel works now" (translated). Step 2 run by Claude: 2 backed up, 1 cancelled, no partial file.

#### UIA-060: The games list was changed outside while the window was open

script: UIA-060
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme.

#### UIA-061: Reopen the last games list

script: UIA-061
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. The file was deleted between two runs; while the window is open the entry does not notice it.

#### UIA-062: The window opens where it was closed, and the settings and log are kept apart

script: UIA-062
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Steps 1, 3, 4 and 5. Step 2 rests on its tests (P2).

#### UIA-063: Closing during a restore, a bulk run, a copy and the last step

script: UIA-063
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Step 1, with Heavy in place of Alpha. Steps 2 to 4 rest on their tests (P2).

#### UIA-064: Not now leaves Restore off and Back up on

script: UIA-064
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. With the state of P3.

#### UIA-065: Ctrl+B and Ctrl+R behind an open dialog

script: UIA-065
result: pass
date: 2026-12-28
observed: Not run by hand. The owner accepted the automated tests for it (P2).

#### UIA-066: A keyboard run through the window

script: UIA-066
result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request, dark theme. Found and fixed: two Tab stops showed no focus. Checked again after the fix.

### 4.8 Acceptance of the window

Do you accept the window as complete for Phase 7, against 06-UI-SPEC.md? Say `accepted`, or list what has to change (each change with its UI-SPEC section).

result: pass
date: 2026-12-28
observed: "yes, app accepted, close Phase 7" (translated).

## UI review findings

Not run for Phase 7; see P4. The findings of `08-UI-REVIEW.md` were handled in Phase 8 (08-UAT.md tests 16 to 24).

result: pass
date: 2026-12-28
observed: No separate review, as accepted with P4; covered by "yes, app accepted" (translated).

## 5. Start time on the reference machine (APP-11, target at most 1 second)

The window must be usable at most 1 second after the start with 100 games. The app logs one line "window usable after N ms" per start, measured from the first line of the start to the first rendered frame.

Reference machine (as you word it): 

**Steps:**

1. Generate the worlds (section 0). Close the app if it runs.
2. Start the Release build: `dotnet run -c Release --project src/SavegameBunker.App -- <test folder>/world100/games.json`. A reminder dialog appears after the check; answer Not now and close the app completely.
3. Repeat until you have five starts, each a new process.
4. Read the last five lines: `Select-String "window usable" "$env:LOCALAPPDATA\SavegameBunker\logs\savegamebunker.log" | Select-Object -Last 5`

Write the five numbers (ms) below. The first start after a build or a reboot is cold; write it down anyway.

- start 1: 511 ms
- start 2: 517 ms
- start 3: 448 ms
- start 4: 473 ms
- start 5: 471 ms

### 5.1 Start time verdict

`pass` if you accept the five numbers against the target of 1000 ms. If not, say what follows (APP-11: you decide).

result: pass
date: 2026-12-28
observed: Measured by Claude with the Release build and world100: 448 to 517 ms, target 1000 ms. No start right after a reboot was measured.

## 6. A copy of a real v1 backup folder, opened in v2 (APP-08, manual part of the drill)

> **Warning: use test data only, never real saves.** Work on a copy of the backup folder. The games list used here points every save folder into `<test folder>`, so a restore can only write there.

**Expected:** both games and any archive you renamed by hand are listed with their backups, newest first. One restore into the test folder works. The original v1 folder is not touched.

**Steps:**

1. Copy your v1 backup folder and your v1 `games.json`: `Copy-Item "<your v1 backup folder>" "$T/v1-backups" -Recurse; Copy-Item "<your v1 games.json>" "$T/v1-catalog.json"`
2. Point the copied games list at test folders (this drops the comments of the copy only):

```powershell
$c=Get-Content "$T/v1-catalog.json" -Raw | ConvertFrom-Json; foreach($g in $c.games){ $d="$T/v1-saves/$($g.id)"; $null=New-Item -ItemType Directory -Force $d; Set-Content "$d/placeholder.sav" 'test'; $g.saveDirTemplate=$d }; $c.backupRoot="$T/v1-backups"; $c | ConvertTo-Json -Depth 6 | Set-Content "$T/v1-catalog.json"
```

3. Start the app with `<test folder>/v1-catalog.json`. Select each game and read its Backups card. Check that every v1 archive is listed, including one you renamed.
4. Press Restore... on one backup of one game, confirm, and watch the band. The save folder under `<test folder>/v1-saves` then holds the archive's files, and the earlier content is kept as a newer backup.
5. Check that your original v1 backup folder (not the copy) has no new file: `Get-ChildItem "<your v1 backup folder>" -Recurse | Measure-Object` gives the same count as before.

**Write down:** the number of games and of backups listed, whether the renamed archive is there, the text at the end of the restore, and the status the game shows afterwards (open point OP-12).

### 6.1 v1 folder result

result: pass
date: 2026-12-28
observed: Run by Claude in the real app at the owner's request. A copy of the owner's v1 backup folder and v1 games list, every save folder pointed into the test folder. 30 games and 34 backups listed, the same number as on disk for each game, among them one archive with the ending "-pre-restore". Two restores, one of them from that archive: the restored files (181 and 4) have the same content as the archive, the earlier content is the newest backup, and the message reads "Restored ... Your saves from before the restore are kept as the newest backup." Afterwards the games read "Changed since last backup" (OP-12, confirmed). The original folder is unchanged: 35 files, same sizes, times and contents.

## 7. Planner assumptions, open points and draft texts

Answer each entry with `confirm` or `change` (and what to change). PA-15 was withdrawn on 2026-12-17 and is not listed.

### 7.1 Planner assumptions PA-01 to PA-26 (without PA-15)

#### PA-01

Phase 8 entry points (Add game, Find games, Remove from list, delete a backup, Theme) are on the window but disabled, with one tooltip "Not available yet"; dropping a folder is not accepted. Owners of these surfaces: APP-13 and Phase 8 criteria 1 and 2

note 2026-12-28: out of date. Phase 8 built these surfaces; every entry point works and the text "Not available yet" is gone. Nothing is left to confirm except that the assumption is retired.
recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-02

"One-click backup and restore per row" means one click in the detail pane or the row menu: UI-SPEC section 5 allows no buttons in rows

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-03

Change save folder works in this phase (criterion 4, APP-07, G2): dialog with the current folder and its problem, Browse, live check, Use this folder. The PCGamingWiki link of that dialog and the rest of APP-13 stay in Phase 8; the typed Note is cut (G13)

note 2026-12-28: the PCGamingWiki link of this dialog exists since Phase 8. The typed Note stays cut.
recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-04

About is small in this phase: icon, name, version, build date, one sentence, log folder link, Close. The user guide link is Phase 8

note 2026-12-28: the user guide link exists since Phase 8.
recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-05

Bulk counts: Created and Partial are "backed up" (Partial adds "· n incomplete"), Reused and NothingToProtect are "already up to date", layout errors and BackupRootUnavailable are "blocked", every other Failed is "failed", Cancelled is "cancelled"

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-06

G14 (scan hit time, scan progress) is Phase 8, with its only consumer, the Find games dialog

note 2026-12-28: Find games and its progress exist since Phase 8, so this assumption is retired.
recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-07

The VM-boundary test is one ordinary App test that the ROADMAP requires, not a new guard under the tooling freeze

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-08

`settings.json` entries: `windowState` (left, top, width, height, maximized, lastGame), `lastCatalog`, `logLevel`. Log file `savegamebunker.log`, rotated at 1 MB, newest 5 files kept

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-09

MB/s appears once two reports at least one second apart exist. While hashing, the line reads "Checking what changed… · bytes · MB/s" over an indeterminate bar, because APP-05 asks for the figure there and UI-SPEC section 4 shows only the words

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-10

R2-IN-03 (hidden and system attributes of a copied archive) stays an accepted note

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-11

The "This folder contains links" text of table F is left out, as the table allows: it would need a Core walker change

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-12

A sweep result reaches the observer as `StatusChecked : GameOutcome` holding the `StatusReport`. The research default `StatusReport : GameOutcome` does not compile, because a record can inherit only from a record

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-13

The gate allows a start while a status sweep runs, since the queue pre-empts a sweep. The research sample (`Idle` only) would lock every button during the first sweep and break APP-11

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-14

A backup folder that does not exist on a connected volume is told apart from a disconnected volume (R2-IN-04). Back up stays available for the first, because the engine creates the folder; nothing is offered for copying

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-16

With no backup folder chosen yet, a game with save data reads "Never backed up" and Back up asks for the folder

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-17

Assumption-delta on "1 second" and "every entry optional": `no-change` for both, no value in the criteria is altered

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-18

`IFileOperations.CopyNewAsync` gains a byte-progress parameter, so a single large archive does not look like a hang while it is copied

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-19

The probe's unclassified edge rows (RST-08, APP-01, APP-03, APP-04, APP-05, APP-08, APP-11) are flagged assumptions in the plan that owns each

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-20

The DataGrid sort-glyph spike is dismissed: UI-SPEC section 5 chose ListView

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-21

"Reopen last games list" offers the list recorded by the previous run when it differs from the open one, and is never loaded by itself

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-22

New texts without an approved wording are drafts marked as such in UI-SPEC section 16; the owner confirms them at acceptance. A later plan that needs a text neither the spec nor section 16 words writes a draft, lists it under "Draft texts" in its SUMMARY, and 07-13 adds it to section 16

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-23

Closing the window while a restore or recovery question is open cancels that question, writes nothing and closes; for a recovery question that equals Not now. While a `Recovery` operation checks or finishes an interrupted restore (Running or Finishing) the window cannot be closed. "Cancel and close" waits without a limit in the final step of a restore and at most 10 seconds otherwise

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-24

At start the settings file gets 500 ms before the defaults are used. A recovery question whose folder changes three times in a row is left for the next start. Reopen asks no reminder

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-25

CLAUDE.md is the owner's file: the plans do not edit it, 07-14 lists proposed lines for the App architecture

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### PA-26

Cancel in the band during a recovery run ends the whole run: the open question and those not yet asked count as Not now. A restore that was cancelled with `RecoveryPending` shows the same sentence as one that failed with it

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### 7.2 Open points gathered from the summaries of 07-10 to 07-13

#### OP-01 (from 07-10)

Dates follow the Windows culture while the texts are English, so a German Windows shows "25 Nov. 2026" beside English sentences. This holds for every date in the app.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-02 (from 07-10)

While the games are checked at the start, every row sits under "Needs you".

note 2026-12-28: out of date. A game that has a backup starts under "Backed up" and moves when its check is done; only a game without a backup starts under "Needs you". So with no settings file the first start selects Bravo, not Alpha, in the three-game data.
recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-03 (from 07-10)

If the player cancels the start-up check, the startup reminder is never shown in that launch.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-04 (from 07-11)

Changing a backup folder that is already set shows the first-run chooser ("Where should backups go? ... You can change it later in Settings") and does not name the current folder.

recommendation: confirm. The caption at the top of the Settings menu names the current folder right above the entry.
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-05 (from 07-11)

Sizes follow the Windows culture ("2,2 GB" on a German Windows) beside English texts, as the dates do.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-06 (from 07-11)

The PCGamingWiki link of the Change save folder dialog (APP-13) is not built; it goes to Phase 8. Confirm.

note 2026-12-28: built in Phase 8.
recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-07 (from 07-12)

"Show details" in the unexpected-error dialog opens the log folder; the label promises the details themselves.

recommendation: change. Word the button "Open log folder", as About and the Settings menu do, because that is what it does.
result: change
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated). Done the same day.

#### OP-08 (from 07-12)

The status bar also says "The operation stopped because of an unexpected error." while the unexpected-error dialog is open.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-09 (from 07-12)

The operation-specific wording of artboard 39 ("The backup of X stopped because of an unexpected error. Your save folder wasn't changed.") is not built; the dialog is the generic report of v1.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-10 (from 07-12)

The title bar and About show the version as "2.0" (assembly version 2.0.0.0); the artboard shows "2.0.0".

recommendation: confirm. The code shows the third number only when it is not zero, so 2.0.1 would read "2.0.1".
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-11 (from 07-12)

The window placement keeps the window on the union of the screens; an L-shaped gap between monitors is not detected.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-12 (from 07-13)

The status after a restore of a v1 archive reads "Changed" (known limit of SPEC section 4, BHV-STATUS-146): the safety copy is the first archive with a manifest. One Back up press settles it and no data is at risk. Is that acceptable on the upgrade path, or should it read "up to date"? Changing it is a Core change.

recommendation: confirm. No data is at risk and one press settles it; the other way would open every archive at each check (BHV-STATUS-146).
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-13 (from 07-13)

The "This folder contains links" text of the restore prompt (PA-11) and the scan hit time, scan progress and dropped administrator-rights reason of Find games (G14) are not built; they are Phase 8 or later. Confirm.

note 2026-12-28: Find games shows scan progress since Phase 8. The "contains links" text is not built.
recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-14 (from 07-13)

R-05: no test fails when the flush to disk of an archive is removed, because process death is not power loss. Accept?

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-15 (from 07-13)

UIA-047 (an unexpected failure is reported and the app stays up) needs a diagnostic hook that the Phase 7 build does not have. Record it as blocked, or ask for a small hook in Phase 8 or later.

result: confirm
observed: Carried over from 08-UAT.md test 17, 2026-12-28: the automated tests are accepted, no hook.

#### OP-16 (from 07-13)

The leftover scan runs beside the check of the games. A restore started in that moment could in theory get a "left behind" notice for its own staging folder; the notice only offers Open folder and deletes nothing, and goes away at the next start. Accept?

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-17 (from 07-10)

Leftover-folder warnings are posted once at the start; a later Refresh drops them until the next start.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

#### OP-18 (from 07-13)

With a slow or unreachable volume the window is usable at once, but the end of the start (the reminder) waits for the scan of left-behind folders; the modelled numbers were 12 s for 4 slow volumes. A real network share was not measured.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### 7.3 Draft texts of UI-SPEC section 16

Section 16 of `.planning/phases/06-design/06-UI-SPEC.md` holds every text that no decision worded, written in Phase 7. They are drafts until you confirm or reword them. Recommendation: `confirm` for every group; you see most of these texts in steps 1 to 9. The texts reworded in Phase 8 (`Recovery_What`, `Open_Failed`; 08-UAT.md questions 20 and 22) are not in these groups. For each group say `confirm`, or `change` and list the keys that change with the wording you want.

#### First table of section 16

The eleven texts of the first table (disabled hint, unreadable journal, journals folder, missing backup folder caption, three folder-change messages, closing during a recovery, tooltip and caption of a Restore blocked by an open restore, running line while hashing, sort of "Not fully checked").

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

#### Plan 07-05 (8 texts)

Keys: `State_Unknown_List`, `State_Unknown_ListNoTime`, `State_Current_Restored`, `State_NoSaves_Detail`, `Note_UnusuallyLarge`, `Note_UnreadablePath`, `Note_UnreadablePaths`, `Note_NamesAndMore`.

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

#### Plan 07-06 (51 texts)

Keys: `Band_Checking_Title`, `Band_Running_CheckingBytes`, `Band_Running_CheckingRate`, `Progress_TimeLeftSeconds`, `Progress_TimeLeftMinutes`, `Progress_TimeLeftHours`, `Band_Unknown_One`, `Band_Unknown_Many`, `Band_NoSaves_Title`, `Band_AllBackedUp_One`, `Band_Cap_Counts`, `Band_Cap_Counts_One`, `Band_Cap_Attention_One`, `Band_Cap_Attention_Many`, `Band_Cap_Unknown_One`, `Band_Cap_Unknown_Many`, `Band_Cap_NoSaves_One`, `Band_Cap_NoSaves_Many`, `Band_Blocked_One`, `Band_Blocked_Many`, `Band_AndNeed_One`, `Band_AndNeed_Many`, `Band_Drive_Missing`, `Detail_Empty`, `Detail_NoBackups_Save`, `Detail_NoBackups_Blocked`, `Detail_NoBackups_NoSaves`, `Detail_NoBackups_Drive`, `Detail_Multi_Title`, `Detail_Multi_Caption`, `Detail_Multi_CaptionOne`, `Detail_Multi_CaptionMany`, `Reason_Checking`, `Reason_NoSaves`, `Reason_Blocked`, `Reason_CantCheck`, `Reason_DriveOffline`, `Reason_NoBackup`, `Row_Waiting`, `Row_Restoring`, `Row_NoChanges`, `Group_NeedsYou`, `Group_CantCheck`, `Group_NoSaveData`, `Group_BackedUp`, `List_SearchPlaceholder`, `StatusBar_Folder`, `StatusBar_FolderFree`, `StatusBar_NotChosen`, `StatusBar_FolderOffline`, `StatusBar_GamesList`.

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

#### Plan 07-08 (12 texts)

Keys: `FolderChoice_Invalid`, `FolderChoice_CannotCheck`, `FolderChoice_OverlapInside`, `FolderChoice_OverlapContains`, `Dialog_CatalogNotSaved_Title`, `Dialog_BackupFolderOverlap`, `CatalogDamagedLine_Unknown`, `Result_Nothing_Missing`, `Result_Nothing_Empty`, `Bulk_Summary_Incomplete`, `Bulk_Summary_Failed`, `Band_Dismiss_Tooltip`.

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

#### Plan 07-09 (24 texts)

Keys: `Restore_Prompt_Incomplete`, `Restore_Stopped_ReasonPartial`, `Restore_Stopped_ReasonCancelled`, `Restore_Cancelled_Title`, `Restore_Pending`, `Reason_RestoreOpen`, `Band_Cancel_FinalStep`, `Restore_Bulk_Single`, `Restore_Bulk_All`, `Restore_Bulk_Partial`, `Restore_Bulk_Failed`, `Restore_Bulk_Skipped`, `Restore_Bulk_NoBackup_One`, `Restore_Bulk_NoBackup_Many`, `Restore_Bulk_Unavailable_One`, `Restore_Bulk_Unavailable_Many`, `Restore_Bulk_Locked_One`, `Restore_Bulk_Locked_Many`, `Band_BulkRestoring_Title`, `Band_Restoring_From`, `Close_BulkRestore_Body`, `Close_Relocation_BodyNoFolders`, `Close_Final_BodyNoGame`, `Close_Recovery_Body`.

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

#### Plan 07-10 (24 texts)

Keys: `NotLoaded_Hint`, `Damaged_Loaded_None`, `Damaged_Reason_DuplicateId`, `Damaged_Reason_UnsafeId`, `Damaged_Reason_MissingId`, `Damaged_Reason_MissingDisplayName`, `Damaged_Continue_None`, `Recovery_Changed`, `Recovery_Unreadable_Body`, `Recovery_ListFailed_Title`, `Recovery_ListFailed_Body`, `Recovery_Failed_Title`, `Recovery_Failed_TitleNoGame`, `Recovery_Failed_Next`, `Recovery_Unsettled_Title`, `Recovery_Unsettled_Body`, `Band_Recovery_Title`, `Band_Recovery_Waiting`, `Reminder_Body_One`, `Reminder_Body_Many`, `Reminder_Entry`, `Reminder_Note`, `Reminder_NoteFree`, `Reminder_NotNow`.

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

#### Plan 07-11 (46 texts)

Keys: `Notice_Overlap_Contains`, `Notice_Overlap_Inside`, `Notice_PathError`, `Notice_ChooseOtherBackupFolder`, `ChangeSave_Title`, `ChangeSave_Current`, `ChangeSave_New`, `ChangeSave_PickTitle`, `SaveFolder_FoundOne`, `SaveFolder_FoundMany`, `SaveFolder_FoundEmpty`, `SaveFolder_Missing`, `SaveFolder_Unreadable`, `ChangeSave_Saved`, `RootChange_Switched`, `RootChange_StartedEmpty`, `RootChange_Offline`, `RootChange_Same`, `RootChange_Busy`, `RootChange_Refused_Title`, `RootChange_Offer_Title`, `RootChange_Offer_New`, `RootChange_Offer_Current`, `RootChange_Offer_Copy`, `RootChange_Offer_Empty`, `RootChange_Offer_Facts`, `RootChange_Backups_One`, `RootChange_Backups_Many`, `RootChange_Games_One`, `RootChange_Games_Many`, `RootChange_Offer_Note`, `RootChange_Offer_Unreadable`, `RootChange_Copying_Title`, `RootChange_Copying_Start`, `RootChange_Copying_Items`, `RootChange_Copying_Note`, `RootChange_Copied`, `RootChange_CopyCancelled`, `RootChange_Problems_Title`, `RootChange_Problems_Counts`, `RootChange_Problems_Note`, `RootChange_Problems_Use`, `RootChange_Problems_Keep`, `RootChange_Problems_Kept`, `Menu_ChangeSaveFolder`, `Menu_ChangeBackupFolder`.

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

#### Plan 07-12 (8 texts)

Keys: `Reopen_NoOffer`, `Reopen_SameList`, `Reopen_Gone`, `About_Sentence`, `Crash_Hint`, `Settings_Unparsable`, `Settings_OpenFolder`, `Menu_BackupsGoTo`.

result: confirm
date: 2026-12-28
keys to change: none. "yes, agree with all recommendations" (translated).

## 8. Proposed lines for CLAUDE.md, App architecture (PA-25)

CLAUDE.md is your file; no plan edited it. Each proposal is a line the App architecture section could carry, taken from what Phase 7 built and tested. Take it, change it, or leave it.

### CP-01

**App layers:** Views hold XAML and view-only code-behind; ViewModels name no WPF type (`ViewModelBoundaryTests`, BHV-UI-101); `Infrastructure` is the one folder that may name the dispatcher and other Windows types.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### CP-02

**Commands:** `CommandGate` is the only command factory; a command that starts work asks `Gate.CanStart`, and every command raises its state again on each change of the queue. The queue stays single-slot and its current item is the UI state.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### CP-03

**Dialogs:** one dialog at a time through the dialog host; nothing starts behind an open dialog (BHV-UI-235); a second question of the window (the close question) goes through `YieldingDialogs`.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### CP-04

**Threads:** never read the disk on the UI thread, not even one folder; use the pattern of `ShellViewModel.ListThen` (thread pool, then one UI turn that re-checks catalog, version and `Gate.CanStart`).

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### CP-05

**Texts:** only from `Strings.resx`; a text that no decision worded is a marked draft listed in UI-SPEC section 16. A failure goes to `StatusText` (red), a neutral message to the `Snackbar`.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### CP-06

**Settings and log:** `settings.json` (`windowState`, `lastCatalog`, `logLevel`) never chooses which catalog loads and is never written when it does not parse; the log (`logs/savegamebunker.log`, 1 MB, 5 files) holds ids, paths, counts and codes, never file contents.

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

### CP-07

**App tests:** wait for a state, never for a time; a view test asserts what the window shows; never assert a shown size above 1000 x 500; format expected dates and numbers with the app's own formatter (CI runs in en-US).

recommendation: confirm
result: confirm
date: 2026-12-28
observed: "yes, agree with all recommendations" (translated).

## Summary

total: 128
passed: 126
issues: 0
pending: 0
skipped: 2
blocked: 0

## Gaps

A failed case or a requested change becomes a gap for `/gsd-plan-phase 7 --gaps`; list each one here with the section it came from.

