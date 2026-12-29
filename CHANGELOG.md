# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.0.0] - 2027-01-01

SavegameBunker has been rebuilt from the ground up. It does the same job — back up your save
folders and bring them back — with a new window, and with much stricter checks around every step
that touches your saves. Your games list and your backups carry over.

### Added

- **A new main window.** A band at the top answers "is everything safe?" and carries the one main
  button, **Back up n games**. The list is grouped by what needs you, and a panel beside it shows
  the selected game with its backups.
- **Cancel.** A running backup, a run over several games and a restore (up to its final step) can
  be stopped. Closing the window during one of them asks first.
- **Progress you can read**, with the phase, the amount done and the speed, so a large save folder
  does not look like a hang.
- **Already backed up.** If nothing in a save folder changed, no new archive is written and you are
  told since when it is covered. **Back up anyway** forces one.
- **Help after an interrupted restore.** If a restore was cut off by a crash or a power failure,
  the next start says so and offers only the steps that are safe in that state.
- **Moving the backup folder** offers to copy your backups to the new place. The old ones are never
  deleted.
- **A warning for very large backups.** The app does not restore a backup with more than 100,000 files,
  100,000 empty folders or 32 GiB. It still makes and checks such a backup, and says that you have to
  unzip it by hand.
- **A settings file and a log.** The window opens where you closed it, **Reopen last games list**
  brings back the games list you used last, and **Open log folder** shows the log.
- **One copy at a time.** A second start says that SavegameBunker is already running.

### Changed

- **Rows no longer have buttons.** Back up and Restore are in the panel of the selected game and in
  its menu. Select several games with Ctrl or Shift instead of ticking boxes.
- **Scan is now called Find games.** Theme, Refresh, Change backup folder, the games list and About
  are in the Settings menu. The theme follows Windows unless you pick one for the session.
- **Restore asks first.** Only after your answer is a safety copy made, so a declined restore writes
  nothing. An existing backup that already holds your current saves serves as that copy.
- **Folders that overlap are refused.** The backup folder and a save folder must not be the same
  folder or lie inside one another. 1.0.2 accepted some of these layouts; 2.0.0 marks such a game,
  names both folders and offers to choose another. A backup folder on the same drive is still fine.
- **Every new backup is verified by content**, not only by file names and sizes, and carries a list
  of its files inside the ZIP, in a folder named `.savegamebunker`.

### Fixed

- A save folder that is a link to another place keeps its link: the restore happens where the link
  points. 1.0.2 replaced the link with an ordinary folder.
- Status now compares your save files one by one with the list inside the latest backup, by name,
  size and time. 1.0.2 only compared the newest date in the save folder with the time of the backup.

### Upgrading from 1.0.x

Close 1.0.2, then unzip 2.0.0 over the old folder, or unzip it anywhere and copy your `games.json`
into the new folder. The download holds no `games.json`, so your list and your backups stay as they
are. Older backups are listed and can be restored.

Unlike 1.0.2, the app now keeps files under `%LOCALAPPDATA%\SavegameBunker`: its settings, its
log, a small file of finished checks (`proven-equal.txt`) and the record of an interrupted restore.
It does so also when you run it from a USB stick.

### Going back to 1.0.2

[1.0.2 stays on the releases page](https://github.com/ArgusLoom/SavegameBunker/releases/tag/v1.0.2)
and keeps working with your games list and your backups. Before and after you switch:

- **Finish an interrupted restore in 2.0.0 first.** 1.0.2 does not know its record.
- 1.0.2 ignores the settings, the log and the remembered checks (`proven-equal.txt`).
- When 1.0.2 saves the games list, comments and entries it does not know are lost.
- **1.0.2 can restore backups made by 2.0.0**, but it then leaves a folder named `.savegamebunker`
  in the save folder. The game does not need it. Delete it right after the restore, and in any case
  before your first restore in 2.0.0 — otherwise that restore keeps the old save folder beside the
  new one and says that it may hold saves that are in no backup.
- If you did not delete it and backed up in 1.0.2 again, 2.0.0 can still restore that backup. If the
  saves changed in between, it asks first and says what is different about it. It cannot restore it
  if files were only deleted since the 2.0.0 backup, if you renamed the backup file, if a changed
  save carries an older time than the 2.0.0 backup, or if the PC's clock was set back in between.
  You can then still copy the files out of the ZIP by hand.
- The safety copies 2.0.0 makes look like ordinary backups to 1.0.2, so restoring several games in
  1.0.2 can pick one as the latest backup. Check the list when you restore.

### Good to know

- Save folders with online-only OneDrive files were not checked with a real OneDrive client.
- A backup does not carry alternate data streams, hard links, file attributes or permissions.
- To restore by hand, you unzip a backup in Explorer. Explorer can fail on paths longer than 260
  characters.
- High Contrast, screen reader support and Alt access keys are not part of 2.0.0. 1.0.2 had Alt
  keys and followed dark High Contrast themes. Ctrl+B and Ctrl+R still back up and restore.
- The exe can be reproduced by rebuilding on the same CI image with the same SDK version; both are
  named with the release.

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
