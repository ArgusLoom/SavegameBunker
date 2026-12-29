# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.0.0] - 2027-01-01

**Your saves, safer than before, and easier to look after.** SavegameBunker 2 is rebuilt from the ground up: one
clear window, more than 1,000 known games, and a restore that proves your old saves are safe before it lets go
of them. Your games list and your backups carry over.

### Highlights

- **See at once whether you're safe.** The top of the window says it in one sentence, with one button that backs
  up everything that needs it. Below, the games that need you come first.
- **Finds far more games.** The built-in list grew from 286 to more than 1,000 games.
- **Every backup is a click away.** Select a game and all its backups are listed beside it, newest first, each
  with its own **Restore…** button.
- **No more duplicate backups.** If nothing changed since the last backup, no new one is written.
- **Backups you can rely on.** Each new backup is read again and compared with your saves, file by file.
- **Prepared for a crash or a power cut.** If a restore is interrupted, the next start tells you and offers only the steps
  that are safe: finish it, or put your old saves back.

### Upgrading from 1.0.x

1. Close the old app.
2. Unzip 2.0.0 over the old folder. Or unzip it anywhere and copy your `games.json` next to the new
   `SavegameBunker.exe`.
3. Start it. Your games and your old backups are there, and the old backups can be restored.

The download holds no `games.json`, so it can't overwrite your list.

### Where things are now

| In 1.0.x | In 2.0.0 |
|---|---|
| **Scan** | **Find games**, under the list |
| **Back up all changed** | the button at the top, for example **Back up 3 games** |
| Arrows on each row | select the game: **Back up** and **Restore…** are on the right, and in its right-click menu |
| Tick boxes | Ctrl+click or Shift+click to select several games |
| Backup folder, Refresh, theme, About | **Settings**, at the bottom right |
| **Up to date** | **Backed up** |

### Added

- **Cancel.** You can stop a backup, a run over several games and a restore up to its last step. If you close the
  window meanwhile, it asks first.
- **Progress with numbers**: how much is done and how fast, so a large save folder doesn't look like a hang.
- **Take your backups along.** When you change the backup folder, the app offers to copy your backups there. The
  originals stay where they are.
- **A warning for very large backups.** The app can't restore a backup with more than 100,000 files, 100,000 empty
  folders or 32 GiB. It still makes and checks such a backup, and tells you that you would have to unzip it by
  hand.
- **It remembers its place.** The window opens where you closed it, with the same game selected. **Reopen last
  games list** brings back the list you used before.
- **A log for problem reports**: **Open log folder** in the Settings menu. It holds no contents of your files.

### Changed

- **Restore asks first.** The safety copy of your current saves is made after you say yes, so **Cancel** really
  changes nothing.
- **The theme follows Windows**, also while the app runs. A theme you pick yourself lasts until you close it.
- **The backup folder and a save folder must be apart.** Neither may lie inside the other. If a game breaks this
  rule, the app names both folders and helps you fix it. The same drive is still fine.
- **One copy at a time.** Starting the app twice tells you that it is already running.
- **Some files live on each PC now**, under `%LOCALAPPDATA%\SavegameBunker`: settings, log, finished checks and the
  record of an interrupted restore. This also applies when you run the app from a USB stick.

### Fixed

- **"Changed" now means changed.** The app compares your files one by one with the backup. 1.0.2 only looked at the
  newest date in the folder.
- **Linked save folders stay linked.** If your save folder is a link to another place, a restore goes to that
  place. 1.0.2 replaced the link with an ordinary folder.

### Removed

- **Alt access keys and dark High Contrast themes**, which 1.0.2 had. **Ctrl+B** and **Ctrl+R** still back up and
  restore. Screen readers are not supported either.

### Good to know

- Save folders with online-only OneDrive files were not tested with a real OneDrive client.
- A backup does not carry alternate data streams, hard links, file attributes or permissions.
- A backup is a plain ZIP. If you unzip it by hand, Explorer can fail on paths longer than 260 characters.

### Going back to 1.0.2

[1.0.2](https://github.com/ArgusLoom/SavegameBunker/releases/tag/v1.0.2) stays available and works with your games
list and your backups. The essentials:

- **Before you switch**, finish an interrupted restore in 2.0.0. 1.0.2 doesn't know about it.
- **After restoring a 2.0.0 backup with 1.0.2**, delete the folder `.savegamebunker` that it leaves in the save
  folder. The game doesn't need it, and 2.0.0 would otherwise keep your old save folder beside the new one at its
  next restore.
- **When 1.0.2 saves the games list**, comments and entries it does not know are lost.

If you switch back and forth:

- To 1.0.2, the safety copies of 2.0.0 look like ordinary backups. Check the date before you restore
  several games there.
- If you did not delete `.savegamebunker` and backed up in 1.0.2 again, 2.0.0 can still restore that backup. If the
  saves changed in between, it asks first and says what is different about it. It can't restore it if files were
  only deleted since the 2.0.0 backup, if you renamed the backup file, if a changed save carries an older time
  than the 2.0.0 backup, or if the PC's clock was set back in between. You can then still copy the files out of the
  ZIP by hand.

## [1.0.2] - 2026-11-25

A reliability and polish release. No new way of using SavegameBunker — mainly fixes to backup
messages, a few folder-handling edge cases, and some UI rough edges.

### Added

- **An About window**, opened from a new About button at the far right of the toolbar (replacing
  Help). Shows the app icon, version and build date, and the user guide link.

### Changed

- **Shorter toolbar labels** — "Backup folder", "Back up", "Restore" — now that the button
  already shows how many games are ticked.
- A row's backup/restore progress now shows in its Status cell instead of its Actions cell, and
  the empty-state illustration moved into the About window.

### Fixed

- **Clearer backup messages.** Warnings no longer run into each other, and a bulk backup no
  longer says "Backed up all N games" when one of them was only partly backed up — it now says
  which, and why.
- **More reliable folder handling.** A folder that fails partway through being read (a dropped
  network share, a pulled drive) is skipped on its own instead of failing the whole backup or
  scan. Drive roots (`E:\`) now work correctly as save or backup folders. OneDrive-only folders
  are backed up. Save folders that sit next to, inside, or around your backup folder are now
  backed up completely and restored safely, instead of silently losing subfolders or — in one
  case — deleting another game's backups.
- **Correct dates on Thai, Persian and Arabic Windows.** Backups were named using the wrong
  calendar year, which could make "Back up all changed" think a game was already up to date when
  it wasn't.
- **More reliable restore.** A failed restore across several games no longer leaves rows stuck;
  restore never deletes a file its own safety backup couldn't read; an interrupted restore no
  longer leaves a stray temporary copy behind.
- **Fixed a few race conditions** where backing up could overlap removing a game, closing a
  dialog, or another catalog save — all now wait their turn.
- **UI fixes** — the row's overflow button no longer gets clipped at the window edge; the user
  guide link falls back to the online copy if the offline one is missing; the startup reminder no
  longer shows up late or gets skipped; restore-list dialogs now appear where you can see and
  click them.
- **Small fixes:** "Find Games" now says "1 file" correctly; the restore list's "safety backup"
  tag stays readable when selected; deleting a backup updates its row right away.

## [1.0.1] - 2026-11-18

A maintenance release: two clearer error situations and a lot of work under the hood. Nothing
about how you use SavegameBunker has changed.

### Fixed

- **A full backup folder now says so.** When a game's backup folder already holds an archive with
  today's name — and every numbered variant of it — the backup error now says exactly that
  ("rename retry limit reached") instead of reading like a disk failure. Your existing archives
  were never in danger; only the message was misleading.
- **A partly unreadable save folder is now visible.** Some save folders contain files Windows
  won't let SavegameBunker read. The game's row now names those paths and says how many there
  are, so the file count no longer looks complete while a backup would quietly leave those files
  out. You can spot the gap before you trust the backup.

### Changed

- Under the hood: the window's logic is now split into focused components (bulk runs, status
  scan, per-row actions), and the test suite grew from 629 to 689 checks. Every existing
  behavior is pinned by a test and unchanged.

## [1.0.0] - 2026-11-17

First release. SavegameBunker backs up and restores PC game save folders: pick a game, pick a
backup destination, back up and restore with a couple of clicks. One window, no account, no cloud,
nothing to install.

### Highlights

- **It finds your games for you.** One click on **Scan** checks a hand-curated list
  against your PC and shows every game with real save files on it. Tick the
  ones you want, add them all at once.
- **You see at a glance what needs attention.** Every game shows one clear verdict — up to
  date, *3 hours of play not backed up yet*, never backed up, no save data, or backup folder
  unavailable — plus file count and size.
- **Backing up is one click.** For one game, for the ones you tick, or with **Back up all
  changed** for everything you played since the last backup.
- **Restoring is safe by design.** Before anything is replaced, SavegameBunker takes a safety
  backup of your current saves, extracts to a temporary folder and only then swaps it in. An
  interrupted restore never leaves a half-written save folder, and it warns you when your current
  saves are newer than the backup you picked.
- **Your backups go where you want** — USB stick, external drive, network share or just another
  folder.
- **Single file, nothing to install.** Unzip, run `SavegameBunker.exe`. No .NET install needed.

### Added

- **Add Game dialog** — type a game's name and pick it from suggestions; the save folder fills in
  by itself. Not in the list? Browse to the folder, drag it onto the window, or look it up on
  PCGamingWiki with the built-in globe button. Every folder is checked (file count and size, or
  "not there yet") before you save it, and duplicates are caught.
- **Bulk actions** — tick games (or all of them) and use **Back up selected** or **Restore
  selected**, with a progress bar. A bulk restore still asks about every game separately.
- **Restore picker** — every backup listed newest first with its exact date and time, plus a
  delete button to remove a single old archive (after confirmation).
- **Startup reminder** — if games have unsaved changes, SavegameBunker asks once at startup whether
  to back them up now. No schedule, no nagging.
- **Search box** narrows the list as you type without touching your selection.
- **Free-space hint** before a backup compares the destination's room with what you are about to
  write.
- **Change save folder** — repair a row whose saves moved, from inside the app.
- **Oversized-folder warning** in case you picked the wrong folder.
- **Offline user guide** in English and German, opened from the toolbar help button in the
  language Windows runs in — no internet needed.
- **Keyboard first** — Ctrl+B / Ctrl+R back up or restore the focused row, Alt-mnemonics on every
  toolbar button, tooltips everywhere, usable at Windows text sizes up to 150%.
- **Light and dark theme** with a green accent. It starts in the mode Windows uses, **Switch theme**
  flips it for the session, and dark High Contrast mode is followed.
- **Portable mode** — `SavegameBunker.exe D:\retro-games.json` runs against another catalog, and a
  relative `backupRoot` resolves next to it. Exe, list and backups on one USB stick work on any PC.
- **One honest config file** — `games.json` holds the game list and the backup folder. A missing
  file is created with a commented template; a broken one is reported and never overwritten. Paths
  accept `%DOCUMENTS%`, `%SAVEDGAMES%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%USERPROFILE%` and forward
  slashes — and `%DOCUMENTS%` follows OneDrive's folder redirection.
- **Built to be trusted** — every backup is written under a temporary name and verified before it
  counts; backups skip links that point outside the save folder; tampered or absurdly oversized
  archives are refused on restore; an unexpected error shows a plain message instead of crashing.

### Known limitations

- **Windows High Contrast, light schemes.** Only dark High Contrast themes are followed correctly;
  a light contrast theme still renders the window dark, though accent colors follow the OS palette.
- Some games bind saves to a Steam ID or checksum them, so a save restored onto a *different*
  machine or account may be rejected by the game itself. SavegameBunker restores the bytes
  faithfully; same-machine reinstall always works.
- No scheduled or continuous auto-backup — beyond the one-time startup reminder, the tool is
  deliberately reactive.
- The known-games table is a bundled snapshot and is not updated online; other games are added by
  hand.

### What it deliberately does not do

Cloud backup or sync, automatic pruning of old backups, encryption, auto-update, a translated UI
(the user guide is bilingual; the app is English), launching games, and any operating system other
than Windows 11.
