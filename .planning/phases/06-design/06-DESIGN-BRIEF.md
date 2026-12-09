# Design brief: SavegameBunker v2 main window

This brief is written to be handed to a designer (Claude Design) as is, together with the
screenshots in `screenshots/`. It asks for **two or three variants of the main window**, from
which the owner picks one. The chosen variant then becomes `UI-SPEC.md` (phase 6, DSGN-02/03).

## 1. The product in one paragraph

SavegameBunker is a small Windows desktop app for PC players. It copies each game's save folder
into a ZIP archive in a backup folder the player chooses (often an external drive), shows per game
whether the current saves are backed up, and puts an earlier backup back on request. No account,
no cloud, no installer, no background process: the player opens it, checks, backs up, closes it.
Version 2 rebuilds the engine for safety (verified archives, crash-safe restore, skip when nothing
changed) and is allowed to change the layout and presentation. Every function stays.

## 2. Who uses it and what they need to see

A PC player with a handful to a few dozen games (design for 5–50 rows, readable at 200). They open
the app to answer three questions, in this order:

1. **Is everything safe?** One overall answer, not a count of rows.
2. **What needs me?** Games with changes not backed up, games that cannot be checked, anything
   blocked.
3. **Do it:** back up what changed (the main action), or restore one game (rare, destructive).

## 3. Fixed constraints (every variant must be buildable within them)

- **WPF with WPF-UI 4.x** (Fluent, Windows 11 look). Only controls that WPF-UI 4.x or plain WPF
  provide: NavigationView is allowed but not expected, `ui:DataGrid`, `ListView`, `ItemsControl`,
  `ui:Button`, `ui:DropDownButton`, `ContextMenu`, `ui:InfoBar`, `ui:Snackbar`,
  `ui:ContentDialog`, `ui:ProgressRing`, `ProgressBar`, `ui:TextBox`, `ui:CardControl`, `ui:Card`.
- **Light and dark theme**, both following Windows at start, switchable for the session.
- **100 %, 125 % and 150 % display scale**; v1's window opens at and cannot shrink below 1000 × 500 (device-independent pixels); a
  variant may change that, but must work at that size.
- **Fully keyboard operable**: Ctrl+B backs up and Ctrl+R restores the selected game; every
  action reachable by Tab and Enter.
- **One main window** with the game list at its centre. Dialogs may be separate windows or
  in-window content dialogs.
- **No new dependencies**, no web views, no game artwork or cover images (there is no network
  source and no launcher integration), no charts, no tray icon, no notifications.
- **English UI**, but every string must survive a German translation (about 30 % longer).
- Accent colour: the current app uses a bright green; the variants may keep or replace it.
- Out of scope for v2.0: screen-reader work, High Contrast, Alt access keys (deferred, not dropped:
  do not design them away).

## 4. What is wrong with v1 (see `06-SCREENSHOT-INVENTORY.md` for the full review)

Start from `screenshots/dark-02-main-list.png` and `light-02-main-list.png`. The main problems:

- Nine toolbar buttons of equal weight: the main action "Back up all changed" looks like "Switch
  theme"; developer tools ("Open the games list", "Refresh") sit beside it.
- Backup and Restore are icon-only up/down arrows of equal weight; the destructive one is as loud
  as the safe one.
- The status column, the most important information, mixes a verdict and two different times
  ("4 days of play not backed up yet / backed up 5 days ago").
- No overall summary ("4 of 6 games backed up").
- Files and Size columns take a third of the width for low-value facts; "Last changed" competes
  with the status time.
- Busy rows go blank; bulk progress pushes the list down and has no Cancel.
- A refusal ("can't close while running") appears in the same green as a success.
- Every dialog is titled "SavegameBunker" instead of naming the act.

What works and should survive: the empty first-run state (`dark-24-empty-state.png`), the specific
startup reminder (`dark-01-startup-reminder.png`), complete light and dark themes.

## 5. Status vocabulary (decide in the variants)

A closed set. Each row shows exactly one of these. Proposed wording from research; the variants
should show all seven, and the owner decides the words.

| State | Proposed wording | Meaning | Counts as backed up in the summary |
|-------|------------------|---------|------------------------------------|
| Current | "Backed up" + relative time of the last backup | Saves match the newest complete backup | Yes |
| Changed | "Changed since last backup" | Saves changed after the newest backup | No |
| Partial | "Last backup was incomplete" | The newest backup missed files that could not be read | No |
| Never | "Never backed up" | Save data exists, no backup | No |
| No saves | "No save data yet" | Save folder missing or empty | Left out of the count |
| Unknown | "Can't check right now" + reason | Backup drive not connected, files unreadable | No; shown separately |
| Attention | "Needs attention" + reason | Blocked until the player acts (backup folder inside a save folder, interrupted restore) | No; shown separately |

Rules for the design:

- **Open decision: "backed up" or "protected"** for the headline ("4 of 6 games backed up").
  Research recommends "backed up": "protected" implies resilience against disk failure the app
  does not promise.
- The summary never hides Unknown and Attention inside one green number.
- "Backed up" is about content, not age: a game untouched for two years is current. Show the
  last-backup time as secondary text.
- Never use "verified" in a status; only an explicit content check earns that word.
- A row right after a restore must not read as "changed" (v1 does: `dark-23-restore-done.png`).

## 6. What each variant must show

Design the main window in these states, light and dark for at least the first:

1. **Normal**: mixed statuses (use the six demo games below), one row selected.
2. **Busy, one game**: one row backing up with in-row progress ("Checking what changed…" first,
   then percent and MB/s), the rest of the list visibly inert, a Cancel.
3. **Bulk run**: "Back up 3 changed games" running: overall progress, current game, per-row
   pending/running/done, a Cancel, and the closing summary with one count per outcome: backed up,
   already up to date (nothing changed), blocked, failed, cancelled.
4. **Attention**: one game blocked because the backup folder is inside its save folder, with the
   fix as one button; and the backup drive disconnected (every row Unknown, one banner, not a
   message on every row).
5. **Empty first run** and **search with no match**.
6. **Row actions**: Back up, Restore (quieter than Back up), and a menu with Back up anyway (new),
   Open save folder, Change save folder, Remove from list. Show how the menu opens and how
   keyboard focus works.

Demo data (fictional games; do not use real game titles or real user paths):

| Game | State |
|------|-------|
| Ember Hollow | Backed up 2 days ago |
| Tidewatch | Changed since last backup (backed up 5 days ago) |
| Iron Meridian: Siege Edition | Changed; 640 MB; used for busy and restore states |
| Lantern Road | Never backed up |
| Quiet Orchard | Backed up 2 minutes ago |
| Starfall Drift | No save data yet |

Backup folder `E:\SaveBackups`, save folders under `C:\Users\Player\Saved Games\…`.

## 7. Dialogs to sketch (lighter than the main window; one variant is enough)

| Dialog | v1 screenshot | What changes in v2 |
|--------|---------------|--------------------|
| Restore picker: list of backups, newest first, size, delete one | `dark-03`, `dark-04`, `dark-05` | Same function; delete is quieter and its confirmation is not green |
| Restore confirmation | `dark-21` | **Asked before anything is written.** Title "Restore <game>?"; body in this order: what is replaced (folder), which backup (date + relative), direction warning ("your saves changed in the last 2 days, restoring undoes that"), safety promise ("Your current saves are backed up first. If that fails, nothing changes."). Buttons "Restore" / "Cancel", Cancel default. Bulk restore adds "Skip this game". |
| Add game: name with suggestions, save folder with Browse, PCGamingWiki lookup, inline validation | `dark-09` | Also refuses a save folder that overlaps the backup folder, inline |
| Find games (scan) | `dark-25` | Results list with ticks; empty result without leftover controls |
| Change save folder | not captured | Same as the folder part of Add game |
| About | `dark-11` | Adds "Open log folder" |
| **Crash-recovery prompt (new)** | — | At startup, before anything else, one per interrupted restore: one sentence on what happened, what is safe, actions "Finish restore" / "Put old saves back" / "Open folder" / "Not now" |
| **Close while running (new)** | `dark-19` (v1 refuses) | "Cancel and close" / "Keep waiting"; during the final swap of a restore only "Keep waiting" |
| **Change backup folder with copy offer (new)** | — | After choosing a new folder that differs from one with backups: "Copy your existing backups to the new folder? 3 games, 18 backups, 412 MB" with free space, Copy / Not now; progress and Cancel while copying |
| **Second copy started (new)** | — | "SavegameBunker is already running" naming the catalog it has open |
| Success / failure messages | `dark-15`, `dark-12` | Success stays brief and non-blocking with one follow-up link ("Show in folder", "Show backups"); failures name the fix; unexpected errors offer "Show details" (opens the log folder) |

## 8. Feature checklist (every item needs a place in the chosen design)

Back up one game (button + Ctrl+B) · Restore one game (button + Ctrl+R) · pick which backup ·
delete one backup · open save folder · change save folder · remove game from list (deletes
nothing) · back up all changed · back up selected games · restore selected games from their newest
backups · multi-select for bulk actions · search by name · add game (name suggestions, PCGamingWiki
lookup, folder browse) · drop a save folder on the window to start adding · scan for known games ·
refresh · open the games list file in an editor · choose/change backup folder (first backup asks) ·
theme follows Windows, switch for the session · About with version and user guide link · startup
reminder for unsaved changes · startup report of a damaged games list · per-game save-folder
notes · per-game status and last backup time · size and last-changed time (may move to a tooltip
or details) · in-row progress · bulk progress · status line with free space on the backup drive ·
games-list file and backup folder named somewhere (full path on hover) · empty states · actions
disabled while something runs · close guarded while running · brief success messages · blocking
failure dialogs · confirmations naming one act · unexpected-error report · window title with
version · tooltips · usable at 125 % and 150 %.

New in v2: Cancel for every long operation · Back up anyway · skip notice ("Already backed up —
nothing changed since <time>") · overall summary · crash-recovery prompt · overlap block with fix ·
backup-folder copy offer · Open log folder · reopen last games list.

## 9. Guidance on the list control

v1 uses a `DataGrid`, which caused real bugs (sort arrow out of step with the data after a filter,
row menu bound to the wrong row, right-click not selecting the row, cell bindings never
committing). A `ListView`/`ItemsControl` with a row template avoids that whole class for a list of
a few hundred rows at most, at the cost of building column sorting. Variants may use either; a
card or two-line row layout is welcome if it makes the status clearer. If a variant has a row
menu, it must act on the row it opened from, and the keyboard shortcuts act on the selected row.

## 10. Deliverables

- Two or three main-window variants, each in the states of section 6, light and dark for state 1.
- For each variant, one sentence on its idea (for example "list first, summary bar" vs. "status
  cards") and what it trades away.
- The status vocabulary from section 5 shown in every variant, with the owner's open choice
  ("backed up" or "protected") visible in the summary.
- Dialog sketches from section 7 for the variant the owner leans to.

Not wanted: a new feature, a settings page beyond what section 8 lists, marketing copy, an
onboarding tour.
