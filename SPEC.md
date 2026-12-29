# SavegameBunker – Specification

**Revised 2026-12-29.**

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

### Release build
The download of a release is one ZIP with `SavegameBunker.exe` (one self-contained file, no .NET runtime
to install, not trimmed), the user guide in `help/en` and `help/de`, `LICENSE.txt` and
`THIRD-PARTY-NOTICES.txt`. It holds no games list (see *Catalog bootstrap*).

The exe of a release can be rebuilt byte for byte from its tag on the same CI image with the same SDK
version; the release notes name the SDK version and the image. The help pages and the ZIP are not part of
this claim, and neither is a build on another system.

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
  picked with "Browse…". SavegameBunker derives an `id` from the name (or takes the known-games
  table's stored `id` verbatim when the user picked a suggestion or typed a known game's name exactly),
  converts the folder back into a template
  (`%SAVEDGAMES%`, `%DOCUMENTS%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%USERPROFILE%`, longest match
  wins) so the entry stays portable, and appends it to `games.json`. The `id` is not shown or
  edited in the UI — it is an implementation key, and implementation keys stay off the screen. It is
  still validated against `a-z0-9-` (and against Windows reserved device names) and against the
  ids already in the catalog; a collision is refused by asking for a different name, never
  silently renumbered, because the `id` is the name of the folder that will hold their backups. When
  the backup folder already holds backups under that `id`, the dialog says that they will show up with
  this game.
- **Finding the save folder**: a folder picker only helps someone who already knows the path, and most
  players do not. SavegameBunker therefore ships an embedded table of known games — display name and
  aliases mapped to a `saveDirTemplate` — that the name field suggests from, the games found on this PC
  first. A game that is already in the list is marked "In your list" and cannot be picked. Picking a
  suggestion fills in the folder; it does not replace a folder the user typed unless that folder was
  refused. Up to eight games are suggested: those whose folder is on this PC, then names that start with
  the text, then the rest by name. Letter case, punctuation and a leading "the", "a" or "an" do not
  matter. "Add game" stays off until the name and the folder can be used. Two properties keep this honest.
  It is never the only route: browsing is always available, and a game missing from the table costs
  nothing but a manual pick. And it is never trusted blindly: the folder is checked while the dialog is
  open and the dialog reports what is actually there (file count and size, or no files yet), so an
  outdated or simply wrong entry is visible before it is saved rather than discovered at the first backup.
  A folder that does not exist is accepted only when a suggestion filled it in, and the dialog says it
  does not exist yet. A file, a folder that cannot be read and a folder that overlaps the backup folder
  are refused; a folder that another game shares, the top of a drive or share and a whole Windows folder
  such as Documents get a warning. A link, "Look up the save location on PCGamingWiki", opens a web search
  in the browser and changes nothing in the form.

  This is deliberately close to a non-goal. *Automatic detection of unknown games* stays out of
  scope — nothing outside the table is guessed or matched against the machine. A static shipped
  table is a starting point for typing, and it is the one artifact in the project that decays on its
  own as games change where they save.
- **Find games**: checks every known-games entry on this PC, shows how many are checked and found, and can
  be cancelled. It lists the games whose folder holds at least one file it can read, most recently played
  first, each ticked, with "Select all" and "Select none". Entries already in the catalog, and entries
  whose folder is shared with other titles, are left out (and can be shown on demand). The user adds the
  ticked games in one step; a game that is in the list by then, or whose folder overlaps the backup
  folder, is left out and named. Find games only reads; it never adds anything without that confirmation,
  and it never looks beyond the table. When it finds nothing new, it offers "Add a game manually…".
- **Drop a folder**: one folder dragged over the window shows "Drop to add this save folder as a game",
  and dropping it opens "Add a game" with that folder filled in. A file, several items, or a moment at
  which "Add game" is off are not accepted.
- **Change save folder…**: gives a game another save folder and keeps its `id` and name, so its backups
  stay with it. The folder must exist, be readable and not overlap the backup folder. The dialog has the
  same PCGamingWiki link.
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
- Per game, report when the **newest backup** was taken, read from `backupRoot`. Which archive is the
  newest is decided as in *Restore*.
- Per game, compare the two and state the result in plain language, so the user can judge *before*
  acting whether either operation is worth doing:

| Situation | Shown as | What it means |
|---|---|---|
| The save folder's files are those of a complete backup, the newest one or an older one, as after a restore of it | **Backed up** | A backup holds the current state; no play is waiting to be backed up |
| The save folder differs from the backup it is compared with | **Changed since last backup** | Backing up captures those changes; restoring rolls them back |
| The newest backup is missing files and the save folder matches no complete one | **Last backup was incomplete** | The newest backup does not hold everything |
| A save file or folder cannot be read, or the game has v2 backups but none with a list of files that can be used | **Not fully checked** | The app cannot see enough to say that nothing changed |
| No backup for this game, or no backup folder chosen yet | **Never backed up** | Restore is not possible |
| No save directory, or no file in it | **No save data yet** | A restore from an existing backup recreates it |
| `backupRoot` or the game's backups cannot be reached or read, or the folder layout cannot be checked | **Can't check right now** | Backup state is unknown, not "missing" |
| The template cannot be resolved, or the save folder overlaps a backup folder | **Needs attention** | Something has to be changed before the game can be backed up or restored. It never reads "No save data yet" |

  The list groups the games under "Needs you", "Can't check right now", "Backed up" and
  "No save data yet". A game that reads changed, incomplete, not fully checked or never backed up counts as
  needing a backup.

  The check of all games runs in the background after the window is shown. The list is usable while it
  runs, and a game reads "Checking…" until its result is there.

  **What is compared.** For a game with a complete v2 archive, status compares the save folder's files
  with that archive's `manifest.json` by path, length and the exact last-write time, and never opens a
  save file, so a status check neither fails on a running game nor downloads an online-only OneDrive
  file. The time is compared exactly because the manifest keeps the source file's own time rather than
  the ZIP's two-second entry time; a false "changed" costs one Backup press, whereas a tolerance could
  call a same-length edit up to date. A complete v2 archive is preferred over a newer legacy one. An
  archive whose list does not fit its files is passed over (see *Restore*). When a v2 archive exists but
  none has a list that can be used (locked, corrupt, offline), the game reads **not fully checked**
  instead of being judged by time. A save folder with a path the walk could not read reads not fully
  checked instead of "backed up", because a status that cannot see part of the data must not say that
  nothing changed.

  **Proof by content.** A content proof is stronger than these hints: when a Backup press has just
  proved a game equal to its newest archive by SHA-256, the game reads "backed up" from then on,
  remembered by path, length and last-write time, so the row, the summary and the startup reminder agree
  and the hint does not contradict the proof the user just watched. The proof outlives the session: it is
  kept as hashes, with no name and no path, in `%LOCALAPPDATA%\SavegameBunker\proven-equal.txt`, a cache
  whose loss costs one re-check. Any changed length or time is a new key.

  **Backups without a list.** A v1 archive holds no per-file times to compare. Until a game has its
  first v2 backup, it is judged by time: `save directory last-modified` vs `time the backup was taken`
  (the backup's own timestamp, which is exactly the state it captured). A backup can never hold *newer*
  data than the saves it was made from. A partial archive never counts as covering the saves. This is an
  honest heuristic, not an oracle: a save directory that was corrupted or reset a minute ago also reads
  as changed since the backup, and there a restore is exactly right.

- Installation status is not shown. It is irrelevant to backing up save data.

### 3. Backup
A backup checks the save folder, then either skips because nothing changed, or writes a temporary file,
verifies every entry and publishes it:

- **Where to.** Resolve `saveDirTemplate` and `backupRoot`. If no backup folder is configured, ask for
  one first (see *Catalog*); cancelling aborts the backup cleanly. "Browse…" in that question starts on
  an external or second drive when there is one. The destination's volume is never inspected: a
  `backupRoot` on the save data's own volume is written to exactly like any other. A layout in which the
  folders overlap is refused before anything is written. See *Backup destination* below. If the backup
  folder cannot be reached or written to, the app says which folder failed and writes no archive.
- **Nothing to back up.** A save folder that is missing or holds no file is not an error: the app says
  that there was nothing to back up and writes nothing, because an archive with nothing in it would
  otherwise verify and be reported as a backup.
- **Unchanged means no new archive.** When the save folder's files equal, by full SHA-256, those of the
  newest archive of the game, no archive is written and the result reads "Already backed up · nothing in
  <game> changed since <time>". The newest archive must be a complete v2 archive under a name the app
  wrote, and it is read back and verified first; the decision is never taken against a legacy,
  `-partial`, renamed or broken-manifest archive, so a skipped backup is only ever justified by an
  archive that can be restored. Only a content check may say "unchanged": time and length are used to
  prove "changed" without reading a file, never to prove "same". **Back up anyway** skips only this
  check; the new archive is still verified. An online-only OneDrive file is downloaded to be hashed
  rather than guessed at, because a placeholder's length proves nothing about content; a file that cannot
  be downloaded makes the backup partial like any other unreadable file.
- **Writing.** The archive is staged in the game's folder `<backupRoot>\<id>` under a hidden `.zip.tmp`
  name, flushed to disk and renamed into place without overwriting an existing file, so a failed,
  cancelled or interrupted backup leaves no partial `.zip` behind and two backups in the same second
  never replace each other. The folder is created if missing. Stale staging files of a game (the exact
  `.<32 hex digits>.zip.tmp` names the app writes, nothing else ending in `.zip.tmp`) are deleted at the
  start of that game's next backup.
- **Verification by content.** After staging, the archive is reopened, every entry is read to the end
  and its SHA-256 is compared with the manifest, and the manifest is checked against the entries. The
  check is independent of the writer: it trusts nothing the writer computed in memory. Name and length
  checks alone cannot see a flipped bit, and .NET 10 does not check an entry's CRC-32 on read. A new
  archive that does not pass is removed. An archive nobody can read is not a backup.
- **Name.** Target path: `<backupRoot>\<id>\<yyyy-MM-dd_HHmmss>.zip`. The timestamp is taken after the
  archive is written and verified, not before, so a long backup never dates itself earlier than the save
  files it just captured.
- **Too large to restore.** A backup over one of the limits that restore puts on an archive (more than
  100,000 files, 100,000 folder entries or 32 GiB, see *Restore*) is written, verified and kept like any
  other; it is never refused and no question comes before it. The result then also says that the app cannot
  restore it, names the limits and says that it can be unzipped by hand. The same holds for "Already backed
  up" and for a partial backup, and the result line of several games names the games. The count is the one
  restore makes, so a backup at a limit gets no warning. A restore says the same about a safety copy over a
  limit: in its result, and in the closing line of a restore of several games, which names the games. There is
  a second, higher limit that is not a warning: the manifest is capped at 64 MiB, so a save folder of several
  hundred thousand files gets no backup, because the new archive fails its verification.

**Manifest.** A v2 archive holds the game's files at its root and one reserved entry,
`.savegamebunker/manifest.json`, that lists every packed file with its length, source time and SHA-256,
plus the empty folders, the unreadable paths and the files that changed while they were read. The
reserved path keeps the v1 layout intact, so a v1 reader still sees the same files. A `.savegamebunker`
folder at the save-folder root is never packed, because it would collide with the manifest. v1.0.2 does
not know the reserved path: v1.0.2 restoring a v2 archive leaves `.savegamebunker/` in the save folder
and packs it into its next backup, whose list of files is then about another backup (*Restore* says when
such a backup is restored).

**Partial archives.** A file the backup cannot open or read (locked by a running game, access denied) is named
in the manifest and left out, the archive's name carries `-partial`, the result says how many files
could not be read, and the cause is kept (access denied, sharing violation, cloud file unavailable,
other). A partial archive stays listed and restorable by hand, but it never makes a game "backed up" and
bulk restore never picks it automatically. Access denied on a save folder or a subfolder is a partial
backup or a failure that names the path, never an empty archive and never silence. When no file at all
could be read, the backup fails and writes nothing: an empty archive would otherwise become the newest
backup.

**Safety copies and v1 names.** The safety backup before a restore is an ordinary archive with an
ordinary name. Archives named `-pre-restore` by v1 stay listed and restorable. Why: the file name is the
only statement of what an archive is, and a second marker inside the manifest could only disagree with
it.

**Progress.** While a backup runs, the window shows how far it is, with the bytes and a throughput
figure (MB/s), and offers Cancel, so "working" is never mistaken for "hung".

**Several games.** "Back up n games" takes every game that needs a backup, "Back up selected" the
selected ones. One game that fails does not stop the others. The result line counts the games backed up,
already up to date, blocked, failed, cancelled and incomplete, and names the failed ones, so a run with a
partly captured game never reads as complete.

**Startup reminder.** Once per start, after every game has a result, if any game needs a backup, one
question asks whether to back those games up now. "Back up n games" runs the same bulk backup as the
button in the window; "Not now" does nothing and is not asked again until the next start. It is left out
when the start has already asked something or the backup folder cannot be reached. This is a one-time
nudge, not a schedule: the tool still never backs up on its own.

#### Backup destination
The destination is a plain folder the user chooses. Any folder: a USB stick, an external SSD, a NAS
share, a second internal disk — or the same disk the saves are on.

Same-disk backups are explicitly allowed, because they still cover the failure modes that actually
destroy save data most often: the game overwriting a save, a corrupted save file, a bad patch or mod,
an uninstall that cleans up the save folder, or simply wanting to keep a state before trying
something. The one thing they do not survive is the disk itself failing — the rarest of that list.
Refusing them would trade the common cases for the rare one.

SavegameBunker states the trade-off here, in this document, and respects the choice at runtime without
comment: it never warns about the volume of the chosen folder, never silently redirects and never blocks
a folder for the volume it is on. The question for the first backup folder carries one general
recommendation of a second drive, the same whatever folder is chosen.

**Overlapping folders are refused.** One layout is refused. The backup root, a game's archive folder
`<backupRoot>\<id>` and a save folder must not be equal to, inside or contain one another. The rule compares
resolved paths, so a junction, a `subst` drive, an 8.3 name, a link or a loopback share gives the verdict of
the plain path, and `Backup` is not inside `Backups`. v1 stepped over the backup folder while packing; that
exclusion took nine review passes to get right, and refusing the layout removes the whole class. A save is
refused when it would add or change an overlapping game, and a backup or restore is refused before any file
is touched. The verdict has three states. Unknown means a path could not be resolved within the time limit
(3 seconds); it never blocks a load or a save and never drops a game, but it blocks an action that would
move save data, because an action never runs on a layout it could not check. Same-volume layouts stay fine,
and volume type is never a rule. The notice of a blocked game offers "Change save folder…" as the guided fix
and "Choose another backup folder…" as a link.

**Changing the backup folder.** The first backup of a catalog with no folder asks "Where should backups
go?" and stores the answer with forward slashes. The Settings menu, the band above the list, the notice
of a blocked game and the fix of a failed backup all lead to the same change of folder. A folder that
overlaps a save folder is refused with a text that names the folder and the game.

When the folder changes, the app compares the old and the new folder. **The copy is offered whenever the
new folder lacks at least one archive of the old one**, compared by game and file name, so a cancelled or
incomplete copy is resumed by choosing the folder again. A same-named archive with other contents counts
as present: it is never overwritten and does not bring the offer back every time. Nothing is offered when
the old folder is gone, offline or already covered. The offer has "Copy backups" (the default), "Start
empty" and "Cancel"; Cancel changes nothing, "Start empty" switches without copying and says where the
earlier backups stay, and switching back finds them.

The copy is one operation with a dialog that shows its progress and cancels. Each archive is staged,
verified and published without overwriting; a file already present with identical content is counted as
present, and a different file under the same name is reported as a conflict and left alone. One bad
archive never stops the others. The copy only adds archives, never deletes, moves or rewrites one in the
old folder, and a cancelled copy leaves what it copied. Archives that were not copied are listed with
their reasons, and "Keep current folder" is the default. Closing the window during a copy asks "Stop
copying and close?" and names both folders.

A backup folder that does not exist on a connected drive is told apart from a disconnected drive: the
first says "The backup folder <folder> isn't there. A backup creates it, or choose another backup
folder." and Back up stays available, because a backup creates the folder; the second says "Backup drive
<drive> isn't connected" and disables Back up and Restore until the drive is back. Nothing is offered for
copying in either case.

`DriveType.Removable` is deliberately not a rule anywhere: external USB SSDs and HDDs report as
`DriveType.Fixed`, so it would reject the most common backup medium. Volume type is used only to
pick a sensible starting folder in the picker and to name the kind of drive beside its free space.

### 4. Restore
Restore replaces a game's save folder with the content of one backup. It is the step that destroys data,
so it carries this guarantee: at every moment the save folder is either the old one or the complete new
one, or a record on disk says how to get there. The order below is what gives the guarantee.

**The backups of a game.** The detail pane lists the backups in `<backupRoot>\<id>`, newest first, with
their time and size. The archive file's last-write time (UTC) and the time stamp in its name decide what is
newest. Where the two give different orders (a zone change or the repeated hour of daylight saving time
bends the stamp; a sync client, unpacking or a new PC resets the file time), an archive whose stamp and
file time lie more than a day apart counts by its stamp, and any other by the creation time in its
manifest, or by its file time without a readable manifest or with a list of files that does not fit the
archive (a v1 backup over restored saves, see *Restore*: that list is about another backup). An archive dated more than a day after the PC's
clock was made with a wrong clock and is listed last. "Restore…" on a backup restores exactly that one.
"Restore newest backup…" and Ctrl+R take the newest backup that is neither partial nor a `-pre-restore`
copy of v1.

**Deleting a backup.** Each backup has a delete button. The question names the date, size, game and folder,
defaults to Cancel, and removes exactly that one file. It is the only way the app deletes a finished
backup; there is no automatic pruning. The delete is one operation, so nothing else runs beside it. It is
refused while a restore of the game is unfinished. It is also refused, for every game, while the restore
journals cannot be listed or one of them cannot be read or is not accepted, because the app then cannot
rule out an unfinished restore.

**Refused before the question.** These are checked first, and nothing is written:

- A backup folder that is not set or cannot be reached, and a layout in which the folders overlap (see
  *Backup destination*).
- A save folder that is the root of a drive or whose parent folder is missing: there is no place beside it
  to prepare the restore.
- An interrupted restore of this folder, of a folder around it or of a folder inside it. A journals folder
  that cannot be listed, or a journal that cannot be read, refuses every restore.
- An archive that declares more than 100,000 files outside `.savegamebunker/`, more than 100,000 folder
  entries, more than 16 entries in `.savegamebunker/` or more than 32 GiB.
- A refused entry name, two entries for one destination path, a file and a folder under one name, an empty
  archive, entries that do not match the manifest, an unsupported or broken manifest, or an archive whose
  manifest names another game.

An archive that only cannot be read right now (a lock, access denied, an offline cloud file) does not stop
the question; it is inspected again after the safety copy.

**Ask first.** The question comes before anything is written. A declined restore writes nothing, and
restore never deletes an archive. The question says, in this order:

- "Restoring undoes everything you played since <time> (<elapsed time>)." This line appears only when the
  saves are newer than the backup.
- The backup's time, age and size.
- The folder that is replaced. When the save folder is a link, the question names the link and the folder
  it points to.
- "Your current saves are backed up first. If that fails, nothing changes.", or "There are no current
  saves to back up first."
- For an incomplete backup, that the files that could not be read when it was made will be missing. Without a
  list of files in the ZIP (a backup by v1), the `-partial` in its name says so.
- For a backup with a stale list of files (below), that the list does not match and is ignored.

The default button is Cancel. A restore of several games ("Restore newest backups…") asks before each game,
in list order, with "Restore backup", "Skip this game" and "Cancel all", the last being the default. A game
without a backup to restore, or with an unfinished restore, is left out and named. A game that fails does
not stop the others, and the closing line counts what was restored, so declined games are never counted as
restored.

**After yes.** The steps are: check that the saves can be read, make sure a safety copy exists, record what
is about to happen, extract beside the save folder and check the result, move the old folder aside, move
the new one in, prove that the safety copy holds the old folder, and only then delete it.

1. **Read check.** Every save file is opened once. A file that cannot be opened stops the restore before
   any write and is named.
2. **Safety copy.** It is an ordinary backup of the current saves, often an existing one that already holds
   them (see *Backup*), and it is never named `-pre-restore`. It must cover the saves completely: a backup
   that would be partial is not kept, and the restore stops with nothing changed. With no saves there is
   nothing to copy.
3. **Journal.** After the safety copy and before the first restore mutation, a write-once journal is
   flushed to `%LOCALAPPDATA%\SavegameBunker\journals\`. It is deleted when the restore ends.
4. **Extraction.** The app uses its own extractor, never `ExtractToDirectory`, into a staging folder beside
   the save folder, and skips `.savegamebunker/`. Each file of a v2 archive gets its last-write time from
   the manifest.
5. **Check.** The staging folder is compared with the manifest by SHA-256, with times within 2 s for FAT
   and exFAT volumes. A backup of 1.0.x has no manifest, so each extracted file is checked by length and
   CRC-32 against the ZIP central directory. Nothing has moved yet if a check fails.
6. **The folder, once more.** The save folder is resolved and the layout checked again right before the
   swap. A different target ends the restore with the saves untouched.
7. **Move the old folder aside.** A folder that is in use is not moved, and the restore fails with the
   saves unchanged. A save that was added or changed since the read check puts the old folder back, and the
   restore fails.
8. **Move the new folder in.** If that fails, the old folder is moved back; where that is not possible, the
   journal stays and the next start takes over. After a success the save folder holds exactly the archive
   contents, with no leftover of the previous saves mixed in.
9. **Proof.** Each file of the old folder is compared with the safety copy by path, length and SHA-256. A
   folder that is not fully in it stays beside the save folder and is named in the result. Links inside the
   save folder and a top-level `.savegamebunker` entry are never in the safety copy, so a folder that holds
   one stays too; the restored folder does not get them back.
10. **Delete.** A proven old folder is renamed to `<name>.savegamebunker-restore-trash-<id>` and then
    deleted. A folder still named `…restore-old-<id>` is therefore always complete, and a half-deleted
    folder is never put back.

Deleting the old saves is acceptable only because a step before it proved that the safety copy holds them.

**A linked save folder.** The swap runs at the resolved target of a junction or directory symlink, and the
link itself is never moved.

**Cancel.** Cancel works up to the swap. Once the swap has begun it is ignored; the window says "This step
takes a few seconds and can't be stopped." and does not close.

**The result.** After a success the app says from which backup it restored and, when there is a safety copy,
that the saves from before are kept as the newest backup, with "Show in folder"; that copy is marked in the
backup list until the app is closed. A cleanup that fails after the swap is a successful restore with a
named leftover, not a failed restore. A folder left by this or by an earlier restore, v1's included, is a
warning in the detail pane of its game with "Open folder"; it is reported and never removed by a sweep.
A restore stopped because the safety copy could not be made says that nothing was changed, and a failed one
says why.

**A v1 backup with a stale list.** One kind of archive whose entries do not match its manifest is not
refused: a backup v1.0.2 made of saves it had restored from a v2 archive. It is recognised only when the ZIP
is built the way v1 builds one (no folder entry; the files of a folder before its subfolders, one subfolder
after the other) and one of two things holds. Either a save is newer than the list and not newer than the
time in the archive's name, which must be a name the app gives. Or only the empty folders of the list are
missing: no save is newer than the list, and every file matches it in name, spelling, count and length. The
manifest must still parse, be supported and name this game. The question says that the list does not match
and is ignored, and, when the name says partial, that files are missing. Each file is then checked by
length and CRC-32 (by SHA-256 when only the empty folders are missing). Such an archive never counts as
verified against its manifest and is never reused as a safety copy. When it could only be read after the
safety copy, the restore fails there, before the journal, and the next try asks. The status passes it over,
because its list is not about its files. An older v2 backup that fits its list may answer instead, so the
game can read "Changed since last backup" although nothing changed since the last v1 backup. Without one the
game reads "Not fully checked". "Back up" writes a new archive in each case and settles it. A change of the
backup folder leaves such an archive in the old folder and names it.

**Interrupted restore.** After a crash or a power cut, the next start finds the journal. What can be done is
decided from the journal and the folders on disk only; the games list is not consulted.

- Cleanup without asking happens only where nothing can be lost: an unused staging folder, a journal with
  nothing left to do, or an old or trash folder beside the restored save folder that the verified safety
  archive provably holds.
- Otherwise the choices are those the state allows: "Finish restore", "Put old saves back", or "Keep the
  folders and stop asking". The last is offered at every prompt, so no state blocks a game for good.
- "Put old saves back" uses the old folder while it exists. Without it, it uses the safety archive, and
  only when that archive is verified and a live folder existed before; with only a trash folder left, the
  archive must also hold the trash. A trash folder is never a source.
- An aside folder is deleted, without asking or after a choice, only when the verified safety archive
  provably holds it. Otherwise it stays and is named, so finishing a restore can leave the old saves in
  their folder. The folder is checked again right before it is deleted.
- An unreadable journal, two journals for one folder, a folder that cannot be observed and a combination
  the swap never produces are preserved and reported.

The prompt is the first dialog of a start, one for each interrupted restore, the older one first. It states
what was interrupted and, only when the safety archive is proven, that the saves from before the restore are
safe. No choice is the default, and only a pressed choice runs; when the folders changed while the dialog
was open, it says so and shows what it finds now. "Not now" and closing the window change nothing, and the
question comes again at the next start. A journal that cannot be read is said in plain words and is deleted
only when the user chooses to keep the folders. A journals folder that cannot be listed and folders that
keep changing are said too, and nothing is changed. An unfinished restore
disables only Restore of its game, on every route, with the reason as the tooltip; Back up of that game and
every other game stay enabled, because a backup does not change the saves.

**Status after a restore.** Restored saves read "Backed up" and name the restored backup, even though the
safety copy is newer. A later check finds that backup again by its manifest: it looks at complete v2
archives no more than 1 h 1 s older than the newest save and reads at most 20 manifests. Three limits are
known, and each costs one press of Back up: a restored backup of 1.0.x (it has no manifest), a save file
dated in the future, and a save folder on FAT32 or exFAT (which rounds times) can read "Changed since last
backup".

## UI
One window in three zones:

- A band at the top answers whether everything is safe and carries the one main action, "Back up n games",
  with its progress and Cancel while it runs. The result of a run of several games stays there, with "Show in
  folder", until it is dismissed or the next action starts.
- The middle holds the list of games on the left, with a search box, and the detail pane of the selected
  game on the right. The list is grouped: "Needs you", "Can't check right now", "Backed up", "No save data
  yet". A row has no buttons. "Add game" and "Find games" are under the list.
- A status bar names the backup folder and its free space and the games list file, and holds the Settings
  menu.

The detail pane shows the save folder, the save data and the backups of the game (the 50 newest, with "Show
older backups" for more). Back up and Restore are in the pane and in the menu of a game, which also holds
"Back up anyway", "Open save folder", "Change save folder…" and "Remove from list…". Ctrl+B backs up and
Ctrl+R restores the newest backup of the focused game while it is in view; a game the search hides is never
their target, also when it was selected before. Ctrl or Shift with a click selects several games, and the
pane then offers "Back up selected" and "Restore newest backups…".

The Settings menu holds the caption "Backups go to <folder>", "Change backup folder…", "Refresh", "Open
games list in editor", "Reopen last games list", "Open log folder", the theme entries and "About
SavegameBunker".

- **First run.** With no game in the list, the window shows "Keep your game saves safe" with "Find games on
  this PC", "Add a game manually…" and the hint that a save folder can be dropped onto the window.
- **The window is usable first.** It is shown before the games are checked; the list can be searched and
  selected while the check runs. The search for folders that earlier restores left behind runs beside the
  check, so a save folder that does not answer holds nothing back.
- **Order of the start's questions.** Recovery of an interrupted restore, then the report of the games list
  (damaged entries, or "The games list couldn't be loaded"), then the backup reminder (see *Backup*).
- **A dialog is the only thing in play.** While one is open, no shortcut and no menu command of the window
  starts anything, also when nothing else is running.
- **Closing.** With nothing running, or only a background check, the window closes at once. Work that can
  be stopped (a backup, a restore before its final step, a run of several games, a copy to a new backup
  folder) asks first, with "Cancel and close" and "Keep waiting" (the default). The wait after "Cancel and
  close" ends after ten seconds at the latest, but never inside the final step of a restore or a recovery,
  where the window says that it can't close yet.
- **Place.** The window opens where and as large as it was closed, and the game selected at close is
  selected again; a place that is gone gives the default size, centred.
- **Theme.** The window follows Windows, also while it runs. The Settings menu offers "Follow Windows" (the
  default), "Light" and "Dark". The choice holds for the running session and is never saved.
- **About** shows the version and build date, "User guide", "Open log folder" and "Copy version", which
  copies the product, its version, the build date and the Windows version for a problem report. The
  download carries the guide in the `help` folder, so "User guide" opens that offline copy, in German or
  English as Windows runs; without it, it opens the same guide on the web.
- **Small windows and large text.** Dialogs scroll between their title and their buttons, and a menu that is
  higher than the screen allows scrolls too.
- **Not included.** High Contrast, screen-reader support and Alt access keys (see *Known limits*).

## Error Handling
- All filesystem operations are guarded; the app must never crash.
- No silent failures: every failed action gives visible feedback. A success or a neutral message is a short
  message at the bottom of the window (six seconds, held while the pointer or the focus is on it). A failed
  backup, restore, delete or change of the games list is a dialog inside the window that names the cause
  and, where one exists, offers one fix. A games list that cannot be loaded is reported in a dialog; a
  folder or file that cannot be opened is said in red in the status bar.
- A cancelled or declined backup or restore that left nothing open raises no dialog, and an action that
  failed never leaves a command disabled.
- Every operation that touches the filesystem runs off the UI thread, with a visible busy state.
- The engine returns typed results and error codes with parameters; the words come from one string
  resource file only.
- An unexpected failure on any thread becomes the dialog "Something went wrong", which says what was being
  done, the innermost message and that the app is still running, and offers "Open log folder". Several come
  one after the other, the same one only once while its report is open or waiting, and the app stays up. The
  full exception goes to the log, whose entry may name a path. A step of the start that throws is reported
  and the later steps still run.

## Performance
The targets:

- The window is usable within 1 second of the start with 100 games in the list. The check of the games goes
  on in the background.
- The check of the games never runs on the thread that draws the window.
- While a backup hashes and copies, the window shows progress with a throughput figure (MB/s), so "working"
  is never mistaken for "hung".

Measured with 100 games, five starts: 511, 517, 448, 473 and 471 ms against the target of 1000 ms. One start
with 250 games took 1330 ms; no target covers that size. The times run from the first line of the start to
the first drawn frame, with a release build and test games of three small files each (every tenth game had
no save folder). No start right after a reboot was measured.

Reference machine: a mobile x86-64 processor with 4 cores and 8 threads, 32 GB of memory and
an NVMe solid-state drive, Windows 11.

## Non-Goals (explicitly out of scope)
- **Launching games** — the Steam library, the Start menu and the desktop already do this. Keeping it
  would require the whole registry layer for one redundant button.
- **Uninstalling games** — Windows' own Apps & Features does this.
- **Installation detection / registry scanning** — nothing in the product needs it.
- Automatic detection of unknown games
- Cloud backup and cloud sync
- Backup management beyond the detail pane: listing a game's backups and deleting a single one there are
  part of restore; automatic pruning or retention rules are not
- Scheduled or continuous automatic backup (the startup reminder only asks; it never backs up by itself)
- Support for other operating systems
- Save data encryption — plain ZIP keeps manual recovery possible, which is the point of the backup

## Known limits of the promise

### Backups and what they hold
- **Another machine or account.** Restoring a save on a *different* machine or account can fail at the
  game's own level: several titles bind saves to a Steam ID or checksum them (Elden Ring keeps saves under
  `%APPDATA%\EldenRing\<steamid64>\`). SavegameBunker restores the bytes faithfully; whether the game accepts
  them is outside its control. Same-machine reinstall is the case that always works.
- **Same disk.** A backup stored on the same disk as the saves does not survive that disk failing. That is
  the user's trade-off to make, and it still covers the more common ways save data is lost. Choose a second
  drive if the disk matters.
- **A game that writes during a backup.** Correct hashes do not make a consistent snapshot: each file can
  be verified and the set still not fit together. A locked file makes the backup partial and is named; a
  file that changed while it was read is listed in the manifest only, and the app does not report it. Close
  the game first.
- **What an archive does not carry.** A backup holds the content and the last-write time of files, and the
  empty folders. It does not carry an alternate data stream, hard links (each name is packed as its own
  file), file attributes or access lists (ACLs).
- **Unzipping by hand.** A backup is a plain ZIP, but a manual restore in Explorer can fail on paths over
  260 characters. Restore with the app, or unzip into a short path.
- **Times in the ZIP.** ZIP entry times are local DOS times with two-second steps and can be changed by any
  tool, so they are not trusted; the manifest is the truth for a v2 archive.
- **Checking a backup later.** A v2 archive holds a SHA-256 per file, so the app reads it again and compares
  before it skips a backup as unchanged and when it restores it. A backup of 1.0.x has no manifest: only
  length and CRC-32 can be checked, and only at a restore. .NET 10 does not check a CRC-32 on read, which is
  why the app relies on its own hashes and compares the CRC-32 itself. Silent bit rot on the storage medium
  is found at a restore before anything is swapped, and a manifest and archive that were edited together by
  hand are not found.
- **Wall-clock comparison.** A backup without a manifest is compared by local wall-clock times: the save
  folder's modification time and the time in the backup's name. Backups made on another machine, or across a
  change of the system clock, can therefore compare wrongly. The comparison informs a decision; it never
  gates one, and a restore makes its safety copy whatever it says.
- **Status of a backup with an odd list.** The status reads no file bytes from an archive. A backup that
  differs from its list only in the content of files of the same length, with times no newer than the list,
  is taken as fitting, so a game whose saves equal the list reads "Backed up". "Back up anyway" writes a new
  archive.
- **Untrusted files.** A games list or a backup ZIP from someone else is untrusted input. Only a folder and
  a `.json` file are handed to Windows to open; any other file is shown selected in Explorer and never
  started. The app will restore bytes from a ZIP you pick. Do not run SavegameBunker against a games list or
  a backup folder you would not open in Explorer.
- **The known-games table** is a hand-curated snapshot, not a maintained database. Entries can be wrong on a
  given machine (different store, modded install, relocated folder) and go stale as games change where they
  save. It is a shortcut past typing a path, and the check of the folder in "Add a game" is what keeps a
  wrong entry from becoming a wrong backup.

### Restore
- **Size.** A restore refuses an archive that declares more than 100,000 files, 100,000 folder entries or
  32 GiB, a guard against zip bombs that sits far above a normal save folder. A backup of a very large save
  folder is therefore a standard ZIP that this app will not restore; unzip it by hand. A backup says so when
  it is made, and a restore says so about the safety copy it takes.
- **No undo.** A finished swap has no undo button; the earlier saves are in the safety copy, which can be
  restored like any backup. Restore and recovery prove by content what they delete; a write between the hash
  of a file and its delete is not seen.
- **A folder `.savegamebunker/`.** v1.0.2 restoring a v2 backup leaves it in the save folder. v2 does not
  pack it into the next backup. While it is there, a v2 restore cannot prove that the old save folder is
  fully backed up, so it keeps that folder beside the new one and says so. Delete `.savegamebunker/` first
  to avoid that.
- **A v1 backup with a stale list** (see *Restore*). The app cannot prove who made an archive: entry times,
  entry order and file names can all be imitated. The same question, with the line about the list, therefore
  also restores a v2 archive that was changed later, keeps an order v1 could have written, has no folder
  entry and carries a changed save whose time lies between the list and the file name (the file renamed to a
  later name, a date set by hand, a file written while the backup ran); a v2 archive from which only the
  folder entries were removed; and a v1 backup that was edited or lost files in a repair, since v1 wrote no
  list of its own. The current saves are backed up first, and with changed saves each file is checked by
  CRC-32 and length instead of SHA-256. In the other direction, a v1 backup over a restored v2 archive can
  stay refused: when its only change is deleted files, when its saves changed and the file was renamed, when
  a changed save carries an older time than the list, or when it was made after the clock was set back. Its
  files can still be copied out of the ZIP in Explorer. A backup that only lost its empty folders is also
  passed over by the status, so the game can read "Not fully checked" although nothing changed.
- **Synced folders.** A restore into a folder that a sync client watches makes the client upload the change
  again.

### Folders and volumes
- **Three folders apart.** The backup folder, a game's archive folder and a save folder must not be equal
  to, inside or contain one another. The same volume is fine.
- **Links.** A save folder that contains a junction or symlink is not followed into: the empty check, the
  status check and the archive writer skip a directory reparse point only when `FileSystemInfo.LinkTarget`
  proves it is a junction or directory symlink, and a *file* reparse point only when it proves it is an
  actual symbolic link. A save folder that holds only junctions reads as empty. A mixed folder is backed up
  without the junction's target, so a link next to the saves cannot silently pack Documents or SSH keys into
  the ZIP. A v1 backup that did follow junctions still restores what it holds.
- **OneDrive.** Save folders with online-only OneDrive files were not checked with a real client. A cloud
  folder and a Files On-Demand placeholder carry the reparse attribute but resolve no link target, so they
  are walked and backed up like any folder or file; reading such a file downloads it.
- **Power loss.** Files are flushed to disk, but folder entries are not forced to disk, because .NET has no
  portable way to do it. exFAT and FAT32 have no journal that would repair them after a power cut.
- **Case-sensitive folders.** Folders with per-directory case sensitivity switched on are not supported: the
  app compares names without regard to letter case.

### This machine
- **A portable run** (the games list on a USB stick) still writes to each machine it runs on. Under
  `%LOCALAPPDATA%\SavegameBunker\` it leaves `settings.json`, `proven-equal.txt` (finished checks), restore
  records and logs, and while it runs the path of the open games list. The single-file exe also unpacks its
  native files under `%TEMP%\.net`.
- **Going back to 1.0.x.** When 1.0.x saves the games list, comments and entries it does not know are lost.
  v2 keeps unknown entries (comments survive in the `.bak` copy).

### Not supported
- High Contrast, screen-reader support and Alt access keys are deferred. 1.0.x had Alt keys and followed
  dark High Contrast themes. Ctrl+B and Ctrl+R still back up and restore.
