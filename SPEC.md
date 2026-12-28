# SavegameBunker – Specification

**Revised 2026-12-28.**

## Purpose
Windows 11 application that keeps a list of PC games in one window and does two things with each of
them: back up its save data as a ZIP to a folder the user chooses, and restore a chosen backup again.

## Scope
This file describes version 2. The text that describes version 1.0.x is `SPEC.md` at tag `v1.0.2`.

- Game list maintained by the user, from the UI or by hand. The only detection is **Find games**, which
  checks the bundled known-games table against this PC and offers what it finds; games outside that
  table are never detected.
- The backup destination is user-configurable and may be any folder, including one on the same disk
  as the save data.
- Backup and restore ship together. A backup that has never been restored is an unverified backup,
  so the round trip is the core feature and ships as one unit.
- Every action works regardless of whether the game is currently installed. Save data outlives an
  uninstall, and archiving the saves of a game you just removed is a primary use case.
- No cloud sync, no auto-update, no localization (UI text language doesn't matter, code/comments in English).

## Tech Stack
- .NET 10 (LTS, pinned by `global.json`), C#
- WPF (desktop GUI)
- Target platform: Windows 11

## Data Model: games.json

A catalog file holding where backups go and which games exist. By default it lives next to the
executable; a different one can be passed on the command line, so one `SavegameBunker.exe` can drive any
number of catalogs.

```json
{
  // Where backups are written. A relative path is resolved next to THIS file,
  // so an .exe and its catalog on a USB stick keep working whatever drive
  // letter Windows assigns them. Omit it and SavegameBunker asks on first backup.
  "backupRoot": "SavegameBunkerBackups",

  "games": [
    // { "id": "witcher3",
    //   "displayName": "The Witcher 3: Wild Hunt",
    //   "saveDirTemplate": "%DOCUMENTS%/The Witcher 3/gamesaves" }
  ]
}
```

Fields:
- `backupRoot`: destination folder for all backups. Absolute (`E:/SavegameBunkerBackups`) or relative to
  the catalog file. Supports the same variables as `saveDirTemplate`. Optional. A drive without a root
  (`E:backups`) is refused as not a full path. A root without a drive (`/backups`) is resolved against
  the drive the app is currently on, so the result depends on how the app was started; write a full path
  such as `E:/backups`, or a relative one such as `backups`.
- `games[].id`: stable internal key, used as the backup subfolder name. Restricted to `a-z`, `0-9`
  and `-`, so it can never escape `backupRoot`.
- `games[].displayName`: name shown in the UI
- `games[].saveDirTemplate`: absolute path, optionally with `%APPDATA%`, `%LOCALAPPDATA%`,
  `%USERPROFILE%`, `%DOCUMENTS%` or `%SAVEDGAMES%`. No other variable is expanded: a path that names
  one is reported as unusable. It names **one** directory — see *Why one save directory per entry* below

**Forward slashes are accepted and preferred in every path.** Windows APIs take `/` as a separator,
and it removes JSON's one genuine hand-editing hazard: `"C:\\Users\\..."` requires doubling every
backslash and is the mistake everyone makes. Both forms work; the seeded template shows the slash
form. Paths are normalised on load.

`%DOCUMENTS%` is not a Windows environment variable. It is substituted from
`SpecialFolder.MyDocuments`, because Windows 11 with OneDrive Known Folder Move relocates Documents to
`%USERPROFILE%\OneDrive\Documents` — a hardcoded `%USERPROFILE%\Documents` is wrong on those machines.

`%SAVEDGAMES%` is not one either, and unlike Documents it has no `SpecialFolder` member at all — it
is read from `SHGetKnownFolderPath(FOLDERID_SavedGames)`, a P/Invoke into `shell32`. It exists for
the same reason `%DOCUMENTS%` does: Saved Games is a relocatable known folder, so hardcoding
`%USERPROFILE%\Saved Games` is wrong wherever the user or a sync client has moved it. It earns its
place because a large share of modern titles save there rather than in Documents. Both
pseudo-variables beat `%USERPROFILE%` when a path is converted back into a template, since both
normally sit *inside* the profile and the longest match is the portable one.

### Why one save directory per entry
`saveDirTemplate` names a single directory. Some games do split their data — saves in Documents,
settings in `%LOCALAPPDATA%` — and a list of named sources was designed for this: one archive per
backup with a subfolder per source and an in-archive manifest mapping subfolders back to templates.
It is rejected on two grounds. Most apparent splits are not splits: Bethesda, Paradox,
Larian and the `Saved Games` titles all keep everything under one parent folder, and naming that
parent covers both. The genuine exceptions hold *settings*, whose loss costs a few adjusted sliders
rather than progress. Against that, N directories mean N swaps during restore, and restore's
strongest guarantee — the save directory afterwards holds either entirely the old set or entirely
the new one — degrades from guaranteed to merely likely. Trading the app's only hard safety promise
for a convenience in the rare case is the wrong direction. A game that genuinely needs two folders
gets two catalog entries, which already works.

The file supports `//` comments and trailing commas, so the seeded template can explain itself.
**Comments do not survive a write from the app** (adding a game re-serialises the file); the
template says so where the user will read it.

The app rewrites the catalog only when that cannot lose a hand edit:

- **A changed file is never overwritten.** A save goes ahead only when the file on disk is
  byte-identical to what the session loaded or last wrote. Otherwise nothing is written or merged, the
  change is not applied, and the catalog is reloaded so the user sees the other edit and repeats the
  action. Refusing and reloading cannot silently merge two states, which re-applying onto the fresh file
  could.
- **A safety copy comes first.** Before the first write to an existing catalog, and again before the
  first write after a reload adopts a version of the file the session did not write (a hand edit made
  while the app runs), the current file is copied byte for byte to `<catalog file name>.bak` beside it,
  replacing an older one, so the comments the rewrite drops stay in the `.bak`. Other writes leave it
  alone, and a reload that finds the bytes the session itself wrote does not count as a new version, so
  the `.bak` always holds the file as it was before the app last changed a version of it. It is written
  through a temp file and a rename like the catalog itself, and if it cannot be written the catalog is
  not written either. Seeding an absent catalog needs no `.bak`.
- **Unknown fields are kept.** A field this version does not know, in the file or in a game's entry, is
  written back unchanged; it may be the user's note or belong to a newer version.
- **Damaged entries block a save.** If the last load dropped an entry, every save is refused: a
  rewrite would drop the entry for good, which is a lost hand edit. The refusal names the damaged lines.
  A reload that comes back clean lifts the block. The changed-file check runs first, so a user who fixed
  the file and did not refresh gets the reload instead of a stale refusal. An unresolvable `backupRoot`
  alone does not block, because it is written back unchanged.
- **A malformed catalog is never written.** The session has no games and nothing to compare with, so no
  save can arise.
- **A catalog that is a link is written at its target** and the link stays a link; a read-only or locked
  catalog is refused with the file left as it was.

Documented limit: the byte comparison runs once at the start of a save and again right before the
first write, after the slow layout check, and the safety copy is cut from the bytes the second comparison
read. An editor that saves between that second comparison and the replace is not detected; the window is a
few milliseconds, and the `.bak` still holds the bytes that were on disk when the comparison passed.

### Why JSON and not XML or INI
XML removes the backslash problem but costs roughly three times the typing per entry and introduces
its own escaping (`&`, `<`). INI would be the most hand-editable format for a flat list of two-field
records — no quoting, no escaping, native comments, section name *is* the id — but there is no INI
parser in the BCL, and the engine takes no package, so it would mean hand-rolling one. Given that the
"Add a game" dialog makes hand-editing optional rather than mandatory, hand-editing ergonomics is a
second-order criterion, and accepting forward slashes removes the only first-order JSON problem at a
cost of two lines. JSON also keeps `System.Text.Json`, universal editor support and validation.

### Which catalog is loaded
Resolution is stateless, in this order:

1. A path passed on the command line — `SavegameBunker.exe D:\retro-games.json`
2. Otherwise `games.json` next to the executable

The status bar names the loaded file, with the full path as its tooltip, so it is never ambiguous which
catalog is being edited or backed up. One executable therefore drives any number of independent
catalogs, each with its own `backupRoot` and its own backups.

The previous run's catalog is only offered again, never loaded by itself. The Settings menu has "Reopen
last games list", which names the file and is off when there is no offer, when the offer is the list
that is open, when its file is gone and while something runs. A start never reads the offer, so a
settings file can never choose which catalog loads. Choosing it loads that list through the steps of the
start (the report of damaged entries included, no recovery, no reminder) and turns the list that was
open into the offer.

### Settings and the log
Preferences that belong to the machine live in `%LOCALAPPDATA%\SavegameBunker\settings.json`. It holds
`windowState` (`left`, `top`, `width`, `height`, `maximized`, `lastGame`), `lastCatalog` (the Reopen
offer) and `logLevel` (`error`, `warning`, `info` or `debug`, default `info`), and nothing else.
`backupRoot` is not in it, because it belongs to the catalog and not to the machine: pointing the app at
a different catalog brings that catalog's backup destination with it. No setting chooses which catalog
loads.

- Every entry is optional, so a first start, a hand-trimmed file and a file written by a later version
  load without a message.
- An invalid value falls back to the default of that entry alone, and the log names the entry, never its
  value.
- An entry the app does not know survives a save with its value and its place. A save that changes
  nothing changes no byte, and the file is replaced atomically, so a crash leaves the old file or the
  new one.
- **No comments.** The file is documented as comment-free: it is read strictly and written back through
  a JSON object that cannot keep a comment, so a comment would be lost without a word at the next save.
  A file with a comment or a trailing comma therefore counts as a file that cannot be read. Such a file
  is reported once ("The settings file couldn't be read, so default settings are used. The file was left
  as it is."), the defaults are used, and the file is never written, because the player may have it open
  in an editor.
- A settings file that takes longer than 500 ms to read does not hold the start: the run uses the
  defaults. The save at exit then reads the file again and changes only what the run noted, so those
  defaults never replace an entry.
- A settings file or a log that cannot be written never keeps the window open and never stops a backup.

The log is `%LOCALAPPDATA%\SavegameBunker\logs\savegamebunker.log`, written by hand without a logging
library, rotated at 1 MB with the newest five files kept, one whole line per entry even from many
threads, at the level `logLevel` names. It holds paths, game ids, counts and codes, never file contents,
and no personal data beyond paths. "Open log folder" in the Settings menu and the link in About open the
folder, also before the first entry. The log also holds one `window usable` line per start with the
milliseconds from the first line of the start to the first rendered frame.

### Catalog bootstrap
Three cases, deliberately distinct:

| State at startup | Behaviour |
|---|---|
| `games.json` absent | Write a commented template, start with an empty list, name the path in the UI |
| `games.json` present and valid | Load it |
| `games.json` present and malformed | Show an error naming the path, **leave the file untouched**, keep running with an empty list |

A malformed file is never overwritten by the template. Absent and broken are different situations,
and silently replacing a broken catalog would destroy the user's own configuration.

The download holds no `games.json`: unzipping a new version over an old folder must never replace the
user's list. A first start therefore finds the file absent and writes the template.

A missing folder is a different case again. When the catalog's folder does not exist or does not answer,
the app reports it and neither creates the folder nor seeds a file somewhere else, because a catalog
path on a disconnected drive is the user's catalog, not an empty start. Resolving the path runs behind a
time limit, so a dead network share reads as an unreachable folder instead of freezing startup. A catalog
file over 4 MiB is reported as malformed before it is read, so a wrong file cannot exhaust memory.

### One copy per user
Only one copy of the app runs per Windows user. The guard is a named mutex,
`Global\SavegameBunker.<user SID>`, so it holds across sessions and two users on one machine do not
block each other; a copy that cannot open the mutex because an elevated or other-session copy owns it
counts as a second copy. The second copy shows a plain warning box, "SavegameBunker is already running
with the games list <path>." (or "SavegameBunker is already running." when the path is not known), and
exits with code 0. The path comes from `open-catalog.txt` under `%LOCALAPPDATA%\SavegameBunker`, which
the first copy writes at start and clears at exit; a copy that crashed leaves a stale marker until the
next start rewrites it, and the notice then names the previous catalog. The box goes through the one
file allowed to call `MessageBoxW`, because no window or dispatcher exists yet when it is shown. Two
copies would both write the catalog and run operations on one save folder, which the writer rules above
cannot make safe.

## Features

### 1. Catalog
- The list of games comes from the loaded catalog file and nowhere else.
- **Backup folder**: `backupRoot` is written into the catalog. Until one is set, the status bar reads
  "Backups: not chosen yet · the first backup asks for a folder", and the first backup asks "Where
  should backups go?"; cancelling that question cancels the backup. A folder that is a save folder, lies
  inside one or contains one is refused, naming the folder and the game. The folder can be changed at any
  time with "Change backup folder…". Existing backups are never moved or deleted; the app offers to copy
  those the new folder lacks (see *Backup destination*).
- **Add game**: the button opens "Add a game", which asks for a name and a save folder, typed or
  picked with "Browse…". SavegameBunker derives an `id` from the name (or takes the known-games table's stored `id` verbatim when the user
  picked a suggestion or typed a known game's name exactly), converts the folder back into a template
  (`%SAVEDGAMES%`, `%DOCUMENTS%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%USERPROFILE%`, longest match
  wins) so the entry stays portable, and appends it to `games.json`. The `id` is not shown or
  edited in the UI — it is an implementation key, and implementation keys stay off the screen. It is
  still validated against `a-z0-9-` (and against Windows reserved device names) and against the
  ids already in the catalog; a collision is refused by asking for a different name, never
  silently renumbered, because the `id` is the name of the folder that will hold their backups. When
  the backup folder already holds backups under that `id`, the dialog says that they will show up with
  this game.
- **Finding the save folder**: a folder picker only helps someone who already knows the path, and
  most players do not. SavegameBunker therefore ships an embedded table of known games — display name and
  aliases mapped to a `saveDirTemplate` — that the name field suggests from, the games found on this PC
  first. A game that is already in the list is marked "In your list" and cannot be picked. Picking a
  suggestion fills in the folder; it does not replace a folder the user typed unless that folder was
  refused. Two properties keep this honest. It is never the only route: browsing is always
  available, and a game missing from the table costs nothing but a manual pick. And it is never
  trusted blindly: the folder is checked while the dialog is open and the dialog reports what is
  actually there (file count and size, or no files yet), so an outdated or simply wrong entry is
  visible before it is saved rather than discovered at the first backup. A folder that does not exist
  is accepted only when a suggestion filled it in, and the dialog says it does not exist yet. A file, a
  folder that cannot be read and a folder that overlaps the backup folder are refused; a folder that
  another game shares, the top of a drive or share and the whole Windows folder get a warning. A link,
  "Look up the save location on PCGamingWiki", opens a web search in the browser and changes nothing in
  the form.

  This is deliberately close to a non-goal. *Automatic detection of unknown games* stays out of
  scope — nothing outside the table is guessed or matched against the machine. A static shipped
  table is a starting point for typing, and it is the one artifact in the project that decays on its
  own as games change where they save.
- **Find games**: checks every known-games entry on this PC, shows how many are checked and found, and
  can be cancelled. It lists the games whose folder holds at least one file it can read, most recently
  played first, each ticked. Entries already in the catalog, and entries whose folder is shared with
  other titles, are left out (and can be shown on demand). The user adds the ticked games in one
  step; a game that is in the list by then, or whose folder overlaps the backup folder, is left out and
  named. Find games only reads; it never adds anything without that confirmation, and it never looks
  beyond the table. When it finds nothing new, it offers "Add a game manually…".
- **Drop a folder**: one folder dropped onto the window opens "Add a game" with that folder filled in. A
  file or several items are not accepted.
- **Change save folder…**: gives a game another save folder and keeps its `id` and name, so its backups
  stay with it. The folder must exist, be readable and not overlap the backup folder.
- **Remove from list…**: after a question, removes the entry from the catalog and nothing else. Save
  data and backups are not deleted.
- **Open games list**: opens `games.json` in the system default editor for hand editing. When no
  application is associated with `.json`, SavegameBunker opens Explorer with the file selected instead of
  reporting a failure the user can do nothing with.
- **Refresh**: reloads the catalog from disk and checks the games again, without restarting.
  One action, because "does the screen match the file" is one question. A file that has become
  malformed or cannot be reached empties the list, and the window says why. Refresh shows no report of
  damaged entries: they are missing from the list, and the next save is refused with their lines.

### 2. Save status and backup comparison
- Per game, resolve `saveDirTemplate` and report whether that directory exists, with file count,
  total size and **last-modified date** (the newest modification time inside it).
- Per game, report when the **newest backup** was taken, read from `backupRoot`.
- Per game, compare the two and state the result in plain language, so the user can judge *before*
  acting whether either operation is worth doing:

| Situation | Shown as | What it means |
|---|---|---|
| Newest backup taken at or after the save directory's last change | **Up to date** | Backup already holds the current state; a restore would change nothing meaningful |
| Save directory changed after the newest backup | **2 days of play not backed up yet** | Backing up captures those changes; restoring rolls them back by that much |
| No backup for this game | **Never backed up** | Restore is not possible |
| No save directory | **No save data yet** (or *No save data right now — you can still restore* when backups exist) | Restore would recreate it from scratch |
| `backupRoot` unset or unreachable | **Backup folder unavailable** | Backup state is unknown, not "missing" |
| Template unresolvable | **No save data yet** (name cell is the error) | The comparison column does not grow a sixth kind; the Game cell already names a path error, and a second, possibly contradictory sentence here would be worse than sharing the no-save-data bucket |

  The comparison is `save directory last-modified` vs `time the backup was taken` (the backup's
  own timestamp, which is exactly the state it captured). A backup can never hold *newer* data than
  the saves it was made from, so the only two meaningful directions are "up to date" and "saves have
  moved on since".

  This is an honest heuristic, not an oracle: a save directory that was corrupted or reset a minute
  ago also reads as "saves changed since backup", and there a restore is exactly right. What the
  comparison reliably answers is *how much recent play a restore would undo* — which is the question
  the user actually has, and the risk the automatic pre-restore backup covers.

> **v2.0: status reads the manifest, never a file (BAK-09, OD24, A1, A8).** For a game whose newest
> complete archive is a v2 archive, status compares the save folder's files with that archive's
> `manifest.json` by path, length and the exact last-write time, and never opens a save file, so a
> status sweep neither fails on a running game nor downloads an online-only OneDrive file. The time is
> compared exactly because the manifest keeps the source file's own time rather than the ZIP's
> two-second entry time; a false "changed" costs one Backup press, whereas a tolerance could call a
> same-length edit up to date (planner default A1, owner to confirm). Legacy archives keep the rule
> above until the first v2 backup, because a v1 archive holds no per-file times to compare; a game
> with a v2 archive whose manifest cannot be read (locked, corrupt, offline) shows **not fully checked**
> instead of falling back to that rule. A save folder
> with a path the walk could not read shows **not fully checked** instead of "up to date", and it
> counts as needing a backup (planner default A8, owner to confirm), because a status that cannot see
> part of the data must not say nothing changed. A content proof is stronger than this hint: when a
> Backup press has just proved a game equal to its newest archive by SHA-256, the game reads "up to
> date" from then on, remembered by path, length and last-write time (OD24), so the row, the summary and
> the startup reminder agree and the hint does not contradict the proof the user just watched. The proof
> outlives the session (owner decision 2026-12-24): it is kept as hashes, with no name and no path, in
> `%LOCALAPPDATA%\SavegameBunker\proven-equal.txt`, a cache whose loss costs one re-check. Any changed
> length or time is a new key.

- Installation status is not shown. It is irrelevant to backing up save data.

### 3. Backup
- Resolve `saveDirTemplate`. Missing or empty directory → error naming the path, abort, write nothing.
  A save directory whose only content is the backup folder counts as empty too: the backup fails
  and no archive is written, because an archive with nothing in it would otherwise verify and be
  reported as a backup.
- Resolve `backupRoot`. If none is configured, ask for one via a folder dialog; cancelling aborts the
  backup cleanly. The folder dialog opens on a detected external volume when one is present, so the
  common case stays one click.
- Target path: `<backupRoot>\<id>\<yyyy-MM-dd_HHmmss>.zip`. The folder is created if missing. The
  timestamp is taken after the archive is written and verified, not before, so a long backup never
  dates itself earlier than the save files it just captured.
- The destination's volume is never inspected: a `backupRoot` on the save data's own volume is
  written to exactly like any other. See *Backup destination* below.
- If `backupRoot` is unreachable (drive not connected, path gone, not writable), say which path
  failed and abort without writing.
- The archive is written under a temporary name and renamed only after it is complete, so a failed
  or interrupted backup leaves no partial `.zip` behind.
- After writing, the archive is reopened and its entries checked against the source before success
  is reported. An archive nobody can read is not a backup.

> **v2.0: manifest, content verification, skip-if-unchanged (BAK-01, BAK-04, BAK-06, BAK-08, BAK-10, OD8,
> OD12, OD15, OD18).**
>
> - **Manifest (OD12).** A v2 archive holds the game's files at its root and one reserved entry,
>   `.savegamebunker/manifest.json`, that lists every packed file with its length, source time and
>   SHA-256, plus the empty folders, the unreadable paths and the files that changed while they were
>   read. The reserved path keeps the v1 layout intact, so a v1 reader still sees the same files. A
>   `.savegamebunker` folder at the save-folder root is never packed (it would collide with the
>   manifest), and the success message names it in a plain note, as it names a left-out backup folder.
>   v1.0.2 does not know the reserved path: v1.0.2 restoring a v2 archive leaves `.savegamebunker/` in
>   the save folder and packs it into its next backup, whose list of files is then about another backup
>   (§4 *Restore* says when such a backup is restored).
> - **Staging.** The archive is staged in the destination folder under a hidden `.zip.tmp` name,
>   flushed to disk and renamed into place without overwriting an existing file, so an interrupted run
>   never leaves a half-written `.zip` and two backups in the same second never replace each other.
>   Stale staging files of a game (the exact `.<32 hex digits>.zip.tmp` names the app writes, nothing else
>   ending in `.zip.tmp`) are deleted at the start of that game's next backup.
> - **Verification by content.** After staging, the archive is reopened, every entry is read to the
>   end and its SHA-256 is compared with the manifest, and the manifest is checked against the entries.
>   The check is independent of the writer: it trusts nothing the writer computed in memory. Name and
>   length checks alone cannot see a flipped bit, and .NET 10 does not check an entry's CRC-32 on read.
> - **Unchanged means no new archive (OD8).** When the save folder's files equal, by full SHA-256, those
>   of the newest archive of the game, no archive is written and the result reads "Already backed up —
>   nothing changed since <time>". The newest archive must be a complete, verified v2 archive; the
>   decision is never taken against a legacy, `-partial`, renamed or broken-manifest archive, so a
>   skipped backup is only ever justified by an archive that can be restored. Only a content check may
>   say "unchanged": time and length are used to prove "changed" without reading a file, never to
>   prove "same". **Back up anyway** skips only this check; the new archive is still verified (the
>   reading of BAK-07 recorded as a planner default). An online-only OneDrive file is downloaded to be
>   hashed (OD18) rather than guessed at, because a placeholder's length proves nothing about content;
>   a file that cannot be downloaded makes the backup partial like any other unreadable file.
> - **No new `-pre-restore` names (OD15).** The safety backup before a restore is an ordinary archive
>   with an ordinary name. Archives named `-pre-restore` by v1 stay listed and restorable. Why: the
>   file name is the only statement of what an archive is, and a second marker inside the manifest
>   could only disagree with it.
> - **Unreadable files and access denied.** A file the backup cannot read is named in the manifest and
>   in the warning, the archive is named `-partial`, and the cause is kept (access denied, sharing
>   violation, cloud file unavailable, other). Access denied on a save folder or a subfolder is a
>   partial backup or a failure that names the path, never an empty archive and never silence.
> - **Relocating archives.** A relocator copies a game's archives to a new backup folder: each copy is
>   staged, verified and published without overwriting, a file already present with identical content is
>   counted as present, and a different file under the same name is reported as a conflict and left
>   alone. One bad archive never stops the others.
- A file the backup cannot read (locked by a running game, access denied) is left out with a
  warning naming it, and the archive's name carries `-partial`. A partial archive stays listed and
  restorable by hand, but it never makes a game "up to date" and bulk restore never picks it
  automatically. When no file at all could be read, the backup fails and writes nothing: an empty
  archive would otherwise become the newest backup. A bulk backup keeps those warnings, and the
  one for an archive larger than restore accepts: its closing message lists each affected game's
  warning, so "Backed up all N games" is never the whole story for a game that was only partly
  captured.
- A `backupRoot` inside the game's own save directory, or equal to it, is honoured for Backup —
  the archive walk leaves out exactly the folders that hold backups: the subfolder that is
  `backupRoot` or the game's archive folder `<backupRoot>\<id>`, and, when the save directory is
  itself `backupRoot`, every subfolder of it, because other games' archive
  folders cannot be told apart from save data there. A subfolder that merely contains `backupRoot`
  (save folder `S`, backup folder `S\data\Backups`) is walked, so save files beside the backup
  folder (`S\data\slot.sav`) are archived — pruning the whole `data` folder would leave them out
  of every archive while verification still passed. Nothing else is left out, so a save
  directory that merely sits inside `backupRoot` (backup folder `Documents`, save folder
  `Documents\My Games\X`) or inside its own archive folder (`<backupRoot>\<id>\saves`) is archived
  with all its subfolders, since no archive of this app lives below it. The success message names
  each left-out backup folder in a plain note (example: "Left out: backups (backup folder).") which
  describes what the archive holds and is not a warning about the destination, so the *Backup
  destination* rule still holds; left-out backup folders are not unreadable paths and never raise
  the "NOT in this backup" warning. Subfolders left out only because the save directory is itself
  the backup folder are different: they may be real save data, so they are named in a warning
  ("… subfolder(s) are NOT in this backup: …") and never called backup folders; when they are all
  the save directory holds, the backup fails and names them. When the save directory is the game's
  own archive folder `<backupRoot>\<id>`, the archives and staging files this app writes directly
  in it (timestamp-named `.zip` files, `.zip.tmp` files) are never packed, so a backup never
  contains the earlier ones, while any other file there — a game's own `slot1.zip` — is save data
  and is archived; its subfolders are all archived, since this app never writes subfolders there.
- Restore is refused for a game whose archive folder `<backupRoot>\<id>` lies inside, or is, its
  save directory — this covers every `backupRoot` inside or equal to the save directory — because
  restore renames the save directory aside and deletes it, which would delete the archives with
  it, including the safety backup taken a moment earlier. The same refusal applies when the save
  directory sits directly in `backupRoot` and holds archives this app wrote — another game's
  archive folder — so restoring one game never deletes another game's backups; a save directory
  that merely sits inside `backupRoot` and holds no archives stays restorable. Backing up in such a
  layout stays supported; the error names the cause and the fix (move the backup folder).
- **Startup reminder.** Once per start, after the first status scan, if any game has saves changed
  since its last backup or has never been backed up, one confirmation asks whether to back those
  games up now. Yes runs the same bulk backup as *Back up all changed*; No does nothing and is not
  asked again until the next start. This is a one-time nudge, not a schedule: the tool still never
  backs up on its own.

#### Backup destination
The destination is a plain folder the user chooses. Any folder: a USB stick, an external SSD, a NAS
share, a second internal disk — or the same disk the saves are on.

Same-disk backups are explicitly allowed, because they still cover the failure modes that actually
destroy save data most often: the game overwriting a save, a corrupted save file, a bad patch or mod,
an uninstall that cleans up the save folder, or simply wanting to keep a state before trying
something. The one thing they do not survive is the disk itself failing — the rarest of that list.
Refusing them would trade the common cases for the rare one.

SavegameBunker states the trade-off here, in this document, and respects the choice at runtime without
comment: it never warns, never silently redirects and never blocks.

> **v2.0: overlapping folders are refused (OD1, CAT-03, CAT-04).** One layout is refused. The backup root, a
> game's archive folder `<backupRoot>\<id>` and a save folder must not be equal to, inside or contain one
> another. The rule compares resolved paths, so a junction, a `subst` drive, an 8.3 name, a link or a loopback
> share gives the verdict of the plain path, and `Backup` is not inside `Backups`. v1 stepped over the
> backup folder while packing; that exclusion took nine review passes to get right, and refusing the layout
> removes the whole class. A save is refused when it would add or change an overlapping game, and a backup
> or restore is refused before any file is touched. The verdict has three states. Unknown means a path
> could not be resolved within the time limit (3 seconds); it never blocks a load or a save and never drops
> a game, but it blocks an action that would move save data, because an action never runs on a layout it
> could not check. Same-volume layouts stay fine: the rule above is unchanged, and volume type is still
> never a rule.

> **v2.0: changing the backup folder (APP-08, OD1, G11, G17, PA-14, Phase 7).** The first backup of a catalog with no folder asks
> "Where should backups go?" and stores the answer with forward slashes; the Settings menu, the verdict band, the notice of an
> overlap and the fix of a failed backup offer "Change backup folder…" as one command. A folder that overlaps a save folder is
> refused with a text that names both paths, and the notice of the blocked game offers "Change save folder…" as the guided
> fix and "Choose another backup folder…" as a link. A folder on the save data's own volume is accepted without a word.
>
> When the folder changes, the app compares the old and the new folder. **The copy is offered whenever the new folder lacks at least one
> archive of the old one**, compared by game and file name, so a cancelled or incomplete copy is resumed by choosing the folder again. A
> same-named archive with other contents counts as present: it is never overwritten and does not bring the offer back every time. Nothing is offered when the
> old folder is gone, offline or already covered. The offer has "Copy backups" (the default), "Start empty" and "Cancel"; Cancel changes
> nothing, "Start empty" switches without copying and says where the earlier backups stay, and switching back finds them. The copy is one operation of the queue
> with a dialog that shows its progress and cancels; it only adds archives, never deletes, moves or rewrites one in the old folder, and a cancelled copy leaves what it
> copied. Archives that were not copied are listed with their reasons, and "Keep current folder" is the default. Closing the window during a copy asks "Stop copying and
> close?" and names both folders.
>
> A backup folder that does not exist on a connected drive is told apart from a disconnected drive (PA-14): the first says "The backup folder {0} isn't there. A backup
> creates it, or choose another backup folder." and Back up stays available, because the engine creates the folder; the second says "Backup drive {0} isn't connected" and
> disables Back up and Restore until the drive is back. Nothing is offered for copying in either case.

`DriveType.Removable` is deliberately not a rule anywhere: external USB SSDs and HDDs report as
`DriveType.Fixed`, so it would reject the most common backup medium. Volume type is used only to
pick a sensible starting folder in the picker.

### 4. Restore
- Source: `<backupRoot>\<id>\`, the same destination the backups were written to.
- List the backups present for that game, newest first, by timestamp and size. **v2.0:** the archive file's last-write time (UTC) and the stamp in its name decide what is newest. Where the two give different orders (a zone change or the repeated hour of daylight saving time bends the stamp; a sync client, unpacking or a new PC resets the file time), an archive whose stamp and file time lie more than a day apart counts by its stamp, and any other by the creation time in its manifest, or by its file time without a readable manifest. An archive dated more than a day after the PC's clock was made with a wrong clock and is listed last.
- User picks one; cancelling the selection restores nothing.
- **Before anything is written, the current save directory is backed up automatically.** This is an
  ordinary backup written to the backup folder with a `-pre-restore` suffix, so it appears in the
  restore list like any other. If that safety backup fails, the restore aborts and nothing changes.
  The same holds when the safety backup succeeded but could not read every file (a locked or
  access-denied path): it would not cover what the restore is about to delete, so it is removed
  again, the restore aborts and nothing changes.
- The user confirms an explicit prompt naming the save directory, the safety backup that was just
  taken, and **the direction of the change**: when the current save data is newer than the selected
  backup, the prompt says so with the elapsed time ("your saves have changed in the last 2 days —
  restoring this backup undoes that"). Declining changes nothing: the save directory is untouched
  and the safety backup written for the declined restore is removed again.
- The archive is extracted into a temporary sibling directory, the old save directory is renamed
  aside (never recursively deleted — a locked file partway through a delete would leave a mixture
  of old and new content), and the new one is renamed into its place. The save directory is
  therefore never left half-written, and afterwards it holds exactly the archive contents — no
  leftovers from the previous save set mixed in with the restored one. If that final rename fails
  (the save folder is in use), the old directory is renamed straight back rather than left aside
  under a temporary name, so a failed restore leaves the save directory exactly as it was.
- Unreachable `backupRoot`, no backups for that game, or a corrupt archive: distinct visible error,
  save directory untouched.
- Each entry in the restore list has a delete button that removes exactly that one archive after a
  confirmation. It is the only way the app deletes a backup; there is no automatic pruning.

Deleting the current save set is only acceptable because the step before it put that set on the
backup destination. The safety backup is what makes "exactly the archive contents" a safe promise.

> **v2.0: restore (RST-01 to RST-07, RST-09 to RST-13).** The list above describes the shipped v1 app
> (`legacy/`). v2 (`src/`) restores as follows, and where the two differ this block holds for v2.
>
> **Order.** The steps are: ask first, then `EnsureBackup`, then extract to a staging sibling, move the
> live folder aside, move the new one in, prove by content that the safety copy holds the aside folder,
> rename the aside folder to trash, and delete it;
> without that proof the aside folder stays and is named in the result.
>
> - **Ask first (OD13).** The question comes before anything is written. A declined restore writes
>   nothing, and restore never deletes an archive.
> - **Refused before the question.** A save folder that is a volume root or whose parent folder is
>   missing. An archive that declares more than 100,000 files outside `.savegamebunker/`, more than
>   100,000 folder entries or more than 32 GiB. A refused entry name, duplicate destination paths, a
>   file and a folder under one name, an empty archive, entries that do not match the manifest, an
>   unsupported or broken manifest, or an archive whose manifest names another game. An archive that
>   only cannot be read right now (a lock, access denied, an offline cloud file) does not stop the
>   question; it is inspected again after the safety copy.
> - **A v1 backup with a stale list.** One kind of archive whose entries do not match its manifest is
>   not refused: a backup v1.0.2 made of saves it had restored from a v2 archive. It is recognised only
>   when the ZIP is built the way v1 builds one (no folder entry; the files of a folder before its
>   subfolders, one subfolder after the other) and one of two things holds. Either a save is newer than
>   the list and not newer than the time in the archive's name, which must be a name the app gives. Or
>   only the empty folders of the list are missing: no save is newer than the list, and every file
>   matches it in name, spelling, count and length. The manifest must still parse, be supported and
>   name this game. The question says that the list does not match and is ignored, and, when the name
>   says partial, that files are missing. When such an archive could only be read after the safety copy,
>   the restore fails there, before the journal, and the next try asks. The status passes such an
>   archive over, because its list is not about its files. An older v2 backup that fits its list may
>   answer instead, so the game can read "changed" although nothing changed since the last v1 backup.
>   Without one the game reads "not fully checked". It never reads "backed up" because of the old list.
>   "Back up" writes a new archive in each case and settles it. A change of the backup folder leaves
>   such an archive in the old folder and names it.
> - **Readability probe (OD20).** After yes, every save file is opened once. A file that cannot be
>   opened stops the restore before any write and is named.
> - **Safety copy (OD15).** It is an ordinary backup through `EnsureBackup`, often a reused one, never
>   named `-pre-restore`. The result names the archive that served. If it cannot cover the current
>   saves, nothing is restored.
> - **Journal (RST-06).** After the safety copy and before the first restore mutation, a write-once
>   journal is flushed to `%LOCALAPPDATA%\SavegameBunker\journals\`. It is deleted when the restore
>   ends. An open journal for the same save folder, or a journals folder that cannot be listed, refuses
>   a new restore, and so does a journal that cannot be read; recovery never deletes such a file without asking.
> - **Extraction and verification (RST-03).** The app uses its own extractor, never
>   `ExtractToDirectory`, into a staging folder beside the save folder, and skips `.savegamebunker/`.
>   Each file gets its last-write time from the manifest. The staging tree is checked against the
>   manifest by SHA-256, with times within 2 s for FAT and exFAT volumes. A legacy archive has no
>   manifest, so each extracted file is checked by length and CRC-32 against the ZIP central directory.
>   A v1 backup with a stale list and changed saves is checked by length and CRC-32 like a legacy
>   archive (by SHA-256 when only the empty folders are missing). It is never counted as verified
>   against its manifest and is never reused as a safety copy.
> - **Linked save folder (OD17, RST-04).** The swap runs at the resolved target of a junction or
>   directory symlink, and the link itself is never moved. The folder is resolved again right before the
>   swap; a different target ends the restore with the saves untouched.
> - **Late writes.** A save written after the safety copy and before the old folder is moved aside puts
>   the old folder back, and the restore fails.
> - **Before the old folder is deleted** its content is checked against the safety copy. A folder that
>   is not fully in it stays beside the save folder and is named in the result. Links inside the save
>   folder and a top-level `.savegamebunker` entry are never in the safety copy, so a folder that holds
>   one stays too; the restored folder does not get them back.
> - **The trash rename.** The old folder is renamed to `<name>.savegamebunker-restore-trash-<id>` before
>   the delete. A folder still under its "old saves" name is therefore always complete, and a
>   half-deleted folder is never put back.
> - **Cancel (RST-13).** Cancel works up to the swap. Once the swap has begun it is ignored.
> - **A failed cleanup** after the swap is a successful restore with a named leftover, not a failed
>   restore (RST-12).
> - **Leftovers (RST-10).** Staging, old and trash folders of earlier restores, v1's included, are
>   reported and never swept.
>
> **Interrupted restore (RST-07, RST-09).** Recovery decides from the journal and the folders on disk
> only; it never resolves the catalog again. The prompt is asked at the next start (RST-08, Phase 7), see
> below. Until it is settled, no restore runs into the same save folder, a folder containing it or a folder inside it.
>
> - Cleanup without asking happens only where nothing can be lost: an unused staging folder, a journal
>   with nothing left to do, or an old or trash folder beside the restored save folder that the verified
>   safety archive provably holds.
> - Otherwise the choices are those the state allows: finish the restore, put the old saves back, or
>   keep every folder and forget the journal. The last is offered at every prompt, so no state blocks a
>   game for good.
> - "Put old saves back" uses the old folder while it exists. Without it, it uses the safety archive, and
>   only when that archive is verified and a live folder existed before; with only a trash folder left,
>   the archive must also hold the trash. A trash folder is never a source.
> - An aside folder is deleted, without asking or after a choice, only when the verified safety archive
>   provably holds it. Otherwise it stays and is named, so finishing a restore can leave the old saves in
>   their folder. Recovery checks the folder again right before it deletes it.
> - An unreadable journal, two journals for one folder, a folder that cannot be observed and a
>   combination the swap never produces are preserved and reported.
>
> **The recovery prompt and the lock (RST-08, R-01, Phase 7).** The prompt is the first dialog of a start, one for each
> interrupted restore, the older one first. It states what was interrupted and, only when the safety archive is proven, that the saves from before the
> restore are safe. It draws exactly the choices the state allows as cards, with no default card, and the link "Keep the folders and stop asking" at every prompt. Only a
> pressed choice runs, with the assessment just shown; when the folders changed while the dialog was open the prompt says so and shows what it finds now. "Not now", Cancel and
> closing the window change nothing, and the question is asked again at the next start. An unreadable journal, a journals folder that cannot be listed and
> folders that keep changing are said in plain words and change nothing. **An open interrupted restore disables only Restore of its game**, on every route (the pane, the row
> menu, Ctrl+R and the several-games restore, which leaves the game out and names it), with the reason as the tooltip; Back up of that game, and every other game, stays enabled,
> because a backup does not change the saves (owner, 2026-12-17). The reminder and the other dialogs of the start follow the order of the UI section below.
>
> **Restore in the window.** The question comes first and defaults to Cancel; it leads with what is lost, names the backup and the folder that is replaced and says whether a safety copy is made. Cancel is offered
> until the final step, which says "This step takes a few seconds and can't be stopped." and in which the window does not close. A folder that an earlier restore left behind is a warning in the pane of its game with "Open folder", never a startup dialog,
> so a player who chose "stop asking" is not asked again at every start.
>
> **Status after a restore.** Restored saves read "up to date" and name the restored archive, even though
> the safety copy is newer. The search covers complete v2 archives no more than 1 h 1 s older than the
> newest save, and reads at most 20 manifests. Three limits are known and each costs one Backup press: a
> restored legacy archive, a save file dated in the future, and a save folder on FAT32 or exFAT (which
> rounds times) still read "changed".

## UI (v1, minimal)
- One list of all games from `games.json`
- Per row: name, a merged Status cell (plain-language comparison plus relative time of the newest
  backup / last play, exact timestamp on hover), buttons: Backup, Restore, and an overflow for
  Open save folder / Change save folder. File count and size remain as their own columns; last
  modified does not — it lives in the Status cell's relative-time subline
- Save-directory status is gathered on a background thread as the window opens; rows appear
  immediately and fill themselves in. Startup is never blocked by a slow or absent volume
- Window actions: Add game, Scan, Refresh, Open the games list, Backup folder, Back up all
  changed, Back up, Restore, Switch theme (light/dark for the session) and About
  — the rightmost button, opening a small window with the app name, version, build date and a link
  to the user guide (the offline copy, falling back to the same guide on GitHub Pages when no
  offline copy is installed next to the executable). The header shows the catalog file name (full
  path in the tooltip) and the current backup folder path, since every error message in the app
  names one of the two
- Each row has a checkbox (with a select-all header) feeding the two "selected" actions, and a search
  box above the list filters rows by name without changing which ones are ticked
- Row buttons never depend on installation status; Restore is disabled only while `backupRoot` is
  unset or unreachable
- The window refuses to close while a backup, restore or bulk backup is running; it shows an info
  message and the user waits rather than the process being torn down mid-write
- No onboarding, no settings screen in v1

### UI (v2.0, Phases 7 and 8)
> **The window of `src/` (APP-01 to APP-14, UI-SPEC `06-UI-SPEC.md`).** The list above describes the shipped v1 app. v2 is one window in three zones: a verdict band that answers
> "is everything safe?" and carries the one main action ("Back up n games", Cancel while it runs), a middle with the grouped game list (Needs you, Can't check right now,
> No save data yet, Backed up) with search on the left and the detail pane of the selected game on the right, and a status bar with the backup folder and its free space, the games list file and the Settings menu. A row has no buttons.
> Back up and Restore are in the detail pane and the menus, and Ctrl+B backs up and Ctrl+R restores the newest backup of the selected game. Add game and Find games are under the list. Ctrl or Shift selects several games;
> the pane then offers "Back up selected" and "Restore newest backups…", and the restore asks before each game. The Settings menu holds the backup folder caption and Change backup folder…, Refresh,
> Open games list in editor, Reopen last games list, Open log folder, the theme entries and About.
>
> - **The window is usable first.** It is shown before the games are checked; the list is filled and can be searched and selected while the check runs. The scan for left-behind restore folders runs beside the check, so a save folder that does not answer holds nothing back. The log records the time to the first rendered frame.
> - **Order of the start's questions:** recovery of an interrupted restore, then the report of the games list (damaged entries, or "The games list couldn't be loaded"), then the reminder. The reminder asks once per launch, last, after every game has a result, lists the games that changed or were never backed up and
>   offers "Back up n games" and "Not now"; it is skipped when an earlier dialog appeared, when the backup folder cannot be reached and when nothing needs a backup, and nothing about it is stored.
> - **A dialog is the only thing in play.** While one is open, no shortcut and no menu command of the window starts anything, also over an idle queue (O-01, owner rule, 2026-12-17).
> - **Closing.** With nothing running, or only a background check, the window closes at once. Work that can be stopped (a backup, a restore before its final step, a run of several games, a copy to a new backup folder) asks "Stop … and close?" with "Cancel and close" and "Keep waiting" (the default),
>   and the wait after "Cancel and close" ends after ten seconds at the latest, never inside the final step, where a dialog says the app can't close yet.
> - **Place.** The window opens where and as large as it was closed, and the game selected at close is selected again; a place that is gone gives the default size, centred.
> - **Theme.** The window follows Windows, also while it runs. The Settings menu offers "Follow Windows" (the default), "Light" and "Dark". The choice holds for the running session and is never saved, as in v1
>   (Phase 8 D-01).
> - **Add a game.** A dialog with the name and the save folder. While a name is typed, up to eight games of the known-games table are suggested: games whose folder is on this PC come first, then names that start with the text, then
>   the rest by name. Letter case, punctuation and a leading "the", "a" or "an" do not matter, other names of a game match too, and a game already in the list cannot be picked. A picked suggestion fills the folder, but never replaces a folder the user typed, unless that folder was refused because it is missing, invalid or overlaps the backup folder.
>   The folder is checked while the dialog is open (found, with file count and size, or why it cannot be used), and "Add game" stays off until name and folder can be used. A folder that does not exist is refused, except when a known-game
>   suggestion filled it in, because that game may not have saved yet (Phase 8 D-03).
> - **PCGamingWiki.** "Look up the save location on PCGamingWiki", in Add a game and in Change save folder, opens a search for the game in the browser. It never changes the form, also not for a known game: v1 filled the folder instead of opening the browser, which the link does not say.
> - **Dropping a folder.** One existing folder dragged over the window shows "Drop to add this save folder as a game", and dropping it opens Add a game with the folder filled in. A file, several items, or a moment at which Add game is off
>   are not accepted.
> - **Find games** (v1: Scan) checks the known-games table against this PC in a dialog that shows how many games are checked and found, and can be cancelled. The found games are listed, most recently played first (the newest file in
>   the save folder), each ticked, with "Select all" and "Select none". Games already in the list are only counted ("Already in your list"), and games left out because they share a save folder with another game are named
>   (Phase 8 D-06). The ticked games are added in one write, and nothing is added without that. A game that got into the list in the meantime is left out and named, and so is one whose save folder and the backup folder overlap. With nothing to offer, the dialog says so and offers to add a game by hand.
> - **Remove from list…**, in the menu of a game, asks first and removes the entry from the games list only. Saves and backups are not deleted.
> - **Deleting one backup.** Each backup in the detail pane has a delete button. The question names the date, size, game and folder, defaults to Cancel, and removes exactly that one file. The delete is one operation of the queue, so
>   nothing else runs beside it (Phase 8 D-05). It is refused while a restore of the game is unfinished. It is also refused, for every game, while the restore journals cannot be listed or one of them cannot be read or is not accepted, because
>   the app then cannot rule out an unfinished restore (Phase 8 D-02).
> - **Shortcuts.** Ctrl+B and Ctrl+R act only on the focused game while it is in view. A game the search hides is never their target, also when it was selected or ticked before (Phase 8 D-04).
> - **About** shows the version and build date, "User guide", "Open log folder" and "Copy version", which copies the product, its version, the build date and the Windows version for a problem report. The guide is the offline copy in the `help` folder beside the executable, else the same guide on GitHub Pages; the v2 build does not carry
>   an offline copy, so it opens the web guide.
> - **Small windows and large text.** Dialogs scroll between their title and their buttons, and a menu that is higher than the screen allows scrolls too.
> - **Deferred.** High Contrast, screen-reader support and Alt access keys are deferred (owner, 2026-12-07): v2 does not promise any of them.
> - **Status words** come from one function per game (Checking, Never backed up, Changed, Last backup incomplete, Not fully checked, No saves yet, Can't check, Blocked, Backed up), and unknown or blocked games are never folded into the backed-up number.
> - **A catalog is never overwritten** by the window when it was changed outside while open, or has damaged entries: the change is refused, the dialog names what was refused ("Please … again.") and the window shows the reloaded list.

## Error Handling
- All filesystem operations: guarded, errors shown as MessageBox or status line, app must never crash
- No silent failures – every failed action must give visible feedback
- Every operation that touches the filesystem runs off the UI thread, with a visible busy state

> **v2.0 (APP-03, APP-10, APP-12, Phase 7).** Services return typed results and error codes with parameters; the words come from the App's `Strings.resx` only. A success is a snackbar (six seconds, stopped by the pointer or the focus); a failure is a blocking dialog drawn inside the window that names the
> cause and, where one exists, offers one fix; a cancelled action says nothing. An action that failed never leaves a command disabled. An unexpected failure on any thread
> becomes the dialog "Something went wrong" (what was being done, the innermost message, that the app is still running, and "Open log folder", which opens the log folder), in the order it came and once while the same report is open or waiting, and the app stays up; the full
> exception goes to the log, whose entry may name a path. A step of the start that throws is reported and the later steps still run.

## Non-Goals (explicitly out of scope)
- **Launching games** — the Steam library, the Start menu and the desktop already do this. Keeping it
  would require the whole registry layer for one redundant button.
- **Uninstalling games** — Windows' own Apps & Features does this. Removed 2026-07-24.
- **Installation detection / registry scanning** — nothing left in the product needs it.
- Automatic detection of unknown games
- Cloud backup and cloud sync
- Backup management beyond the restore window (in v2, the detail pane): listing a game's backups and
  deleting a single archive there are part of restore; automatic pruning or retention rules are not
- Scheduled or continuous automatic backup (the startup reminder only asks; it never backs up by itself)
- Support for other operating systems
- Save data encryption — plain ZIP keeps manual recovery possible, which is the point of the backup

## Known limits of the promise
- Restoring a save on a *different* machine or account can fail at the game's own level: several
  titles bind saves to a Steam ID or checksum them (Elden Ring keeps saves under
  `%APPDATA%\EldenRing\<steamid64>\`). SavegameBunker restores the bytes faithfully; whether the game
  accepts them is outside its control. Same-machine reinstall is the case that always works.
- A backup stored on the same disk as the saves does not survive that disk failing. SavegameBunker states
  that limit here rather than at runtime; it is the user's trade-off to make, and it still covers the
  more common ways save data is lost.
- The known-games table is a hand-curated snapshot, not a maintained database. Entries can be wrong
  on a given machine (different store, modded install, relocated folder) and go stale as games change
  where they save. It is a shortcut past typing a path, and the dialog's resolve-and-report step is
  what keeps a wrong entry from becoming a wrong backup.
- A game writing to its save directory during a backup can produce an inconsistent archive. Locked
  files surface as a visible backup failure rather than a silent one, but the user is expected to
  close the game first.
- The save-vs-backup comparison uses local wall-clock times: the save directory's modification time
  and the timestamp in the backup's file name. Backups taken on another machine, or across a system
  clock change, can therefore compare wrongly. The comparison informs a decision; it never gates one,
  and every restore is preceded by a safety backup regardless of what it says.
- A save folder that contains a reparse point (a junction or symlink) is not followed into: the
  empty-check, the status scanner and the archive writer all skip a directory reparse point only
  when `FileSystemInfo.LinkTarget` proves it is a junction or directory symlink, and a *file*
  reparse point only when it proves it is an actual symbolic link. A OneDrive cloud folder is
  reparse-flagged too but resolves no link target, so it is walked and backed up like any folder —
  skipping it would leave it out of every backup while restore still replaces it.
  An all-junction save folder reads as empty and is refused. A mixed folder is backed up without
  the junction's target — so a link sitting next to the saves cannot silently pack Documents or SSH
  keys into the zip. A OneDrive Files On-Demand placeholder file also sets the reparse-point
  attribute but is not a symlink, so it is backed up like any other file — the OS transparently
  downloads it on read. Restore of an older archive that *did* follow junctions (built before this
  rule) still extracts whatever that archive holds.
- A restore whose archive declares more than 100,000 files or 32 GB uncompressed is refused before
  extraction. That cap is a zip-bomb guard, not a size limit on legitimate saves; SavegameBunker's own
  backups of a normal save folder sit far under it. .NET's `ExtractToDirectory` also refuses
  entries that would write outside the extraction folder (zip slip). Backup itself enforces no such
  cap — it never refuses to protect data because it is large — but a just-written archive that
  exceeds Restore's own caps gets a warning appended to its success message, since an archive this
  app can never restore back is worth flagging when it is created rather than when a later restore
  refuses it.
- A games list file or backup zip from someone else is untrusted input. SavegameBunker will not
  shell-execute a path that looks like a program (`.exe`, `.bat`, shortcuts, …) when you click Open.
  It will restore bytes from a zip you pick. Don't run SavegameBunker against a catalog or backup folder
  you would not open in Explorer.
- Backup verification of a **v2 archive** reads every entry to the end and checks its SHA-256 against the
  archive's `manifest.json`: .NET 10 does not validate an entry's CRC-32 on read (that arrived in .NET
  11), so the manifest is what makes a flipped bit visible at write time. **Legacy archives** (v1, no
  manifest) are still checked by entry names and uncompressed lengths only, so a bit flip inside an
  otherwise structurally valid legacy archive passes. **v2.0:** a restore of a legacy archive checks
  each extracted file by CRC-32 and length (§4 *Restore*); v1 keeps the name-and-length check. What stays
  uncovered at write time: silent bit rot on the storage medium afterwards (a v2 restore detects it
  before it swaps anything), and a manifest and archive that were edited together by hand. An
  incomplete or truncated write is covered on both sides.
- **v2.0:** a completed swap has no undo, and the engine has no bulk restore. The archive limits of §4
  also apply to the safety copy of a very large save folder: it stays a standard ZIP, but this app would
  refuse to restore it. Restore and recovery prove by content what they delete; a write between the hash
  of a file and its delete is not seen.
- **v2.0:** the app cannot prove who made an archive: entry times, entry order and file names can all
  be imitated. The same question, with the line about the list, therefore also restores a v2 archive
  that was changed later, keeps an order v1 could have written, has no folder entry and carries a
  changed save whose time lies between the list and the file name (the file renamed to a later name,
  a date set by hand, a file written while the backup ran); a v2 archive from which only the folder
  entries were removed; and a v1 backup that was edited or lost files in a repair, since v1 wrote no
  list of its own. The current saves are backed up first, and with changed saves each file is checked
  by CRC-32 and length instead of SHA-256. In the other direction, a v1 backup over a restored v2
  archive can stay refused: when its only change is deleted files, when its saves changed and the file
  was renamed, when a changed save carries an older time than the list, or when it was made after the
  clock was set back. Its files can still be copied out of the ZIP in Explorer.
- High Contrast support covers only dark contrast schemes: WPF-UI's `HighContrast` theme applies a
  single dark dictionary, so a user on a light contrast scheme still gets SavegameBunker's dark
  window rather than the OS palette. Adopting the light case properly means replacing the shell
  library's high-contrast dictionary rather than tinting it — out of scope for v1.
- The cross-process save guard (a catalog write refuses when the file's own last-write time no longer
  matches what this session last read, so a second running copy of SavegameBunker can't silently discard
  the first's change) compares a filesystem timestamp, not content. Two consequences follow from
  that choice: on a volume with coarser time resolution than NTFS — FAT32, the format most USB
  sticks ship pre-formatted with, records to 2 seconds — two processes that each load and then save
  within the same 2-second window can still collide undetected, because both see the identical
  stamp. And a background process that touches the file's timestamp without changing its meaning
  (a sync client, a search indexer) can trip the guard into refusing a save that was never actually
  in conflict. Both are the honest edges of a timestamp-based check; a content hash would close the
  first without helping the second, and closing both fully would need either a real file lock held
  for the session's lifetime or a merge strategy, neither of which fits a single-file, no-daemon tool.
