# Design brief: SavegameBunker v2 main window

This brief is written to be handed to a designer (Claude Design) as is, together with the
screenshots in `screenshots/`. It asks for **three variants of the main window** that differ in
idea, not in detail. The owner picks one; it then becomes `UI-SPEC.md` (phase 6, DSGN-02/03).

**The owner wants to be surprised.** v1's layout (a toolbar over a data table) is not the starting
point; it is one possible answer among many. Section 3 lists the few limits that are really
fixed. Everything else is open, and section 4 lists what is explicitly invited.

## 1. The product in one paragraph

SavegameBunker is a small Windows desktop app for PC players. It copies each game's save folder
into a ZIP archive in a backup folder the player chooses (often an external drive), shows per game
whether the current saves are backed up, and puts an earlier backup back on request. No account,
no cloud, no installer, no background process: the player opens it, checks, backs up, closes it.
Version 2 rebuilds the engine for safety (verified archives, crash-safe restore, skip when nothing
changed) and may change the layout and presentation completely. Every function stays.

## 2. Who uses it and what they need

A PC player with a handful to a few dozen games (design for 5–50, still usable at 200). They open
the app to answer three questions, in this order:

1. **Is everything safe?** One overall answer, not a count of rows.
2. **What needs me?** Games with changes not backed up, games that cannot be checked, anything
   blocked.
3. **Do it:** back up what changed (the main action, often several games at once), or restore one
   game (rare, destructive, and the moment a player is most anxious).

The app is used for a minute at a time, a few times a week. It should feel calm and trustworthy,
like a safe, not like a file manager.

## 3. Hard limits (every variant must respect these)

These come from the technology or from safety promises, not from taste.

- **Buildable in WPF with WPF-UI 4.x** on Windows 10/11. Anything WPF can draw with styles and
  templates is fair, including custom row and card templates, a side panel, a Mica backdrop, or a
  layout without a toolbar. No web views, no new libraries.
- **Light and dark theme**, both following Windows at start, switchable for the session.
- **Works at 100 %, 125 % and 150 % display scale** and in a window of 1000 × 500
  (device-independent pixels); larger is fine.
- **Fully keyboard operable**: Ctrl+B backs up and Ctrl+R restores the selected game; every
  action reachable by Tab and Enter.
- **One main window, and the games are its centre.** A table, cards, a two-pane list with a detail
  panel, or a summary above a list all qualify; a dashboard that hides the games behind a click
  does not.
- **No game artwork, cover images or online data**: there is no network source and no launcher
  integration. Generated visuals (a monogram tile from the game's name, a colour per game, icons)
  are fine.
- **No tray icon, no notifications, no background presence**, no charts.
- **Every function in section 8 has a place.** It may move (into a menu, a detail panel, a
  settings flyout), but it may not disappear.
- **The status set in section 5 is closed** and every variant shows all of it honestly.
- **Restore is quieter than Backup**, and it **asks before anything is written**.
- **English UI**; every string must survive German (about 30 % longer).
- Out of scope for v2.0: screen-reader work, High Contrast, Alt access keys (deferred, not
  dropped: do not design them away).

## 4. Explicitly open (go further here)

- **Structure.** The toolbar can go. Developer tools ("Open the games list", "Refresh", theme
  switch) can move into an overflow or settings menu.
- **The restore picker can stop being a dialog**, for example a per-game backup history inline or
  in a side panel, with Restore next to the backup it restores.
- **Visual identity.** The current bright green, the shield logo in About and default Fluent are a
  starting point, not a rule. A distinct accent, typography hierarchy with Segoe UI Variable, empty
  state illustrations and a "safe" metaphor are welcome.
- **Per-game identity** without artwork: monogram tiles, a colour per game.
- **How status reads**: words, icons, a coloured edge, grouping by state ("Needs you" / "Backed
  up" / "No saves yet") instead of one flat list.
- **Progress**: in place on the game, in a bottom bar, as a panel — anything that keeps the rest of
  the window readable and offers Cancel.
- **Wording.** Section 7 says what a message must convey; the words and the form are open.

## 5. Status vocabulary

A closed set: each game shows exactly one of these. Wording below is a research proposal; the
variants may phrase it differently, but keep the seven meanings apart.

| State | Proposed wording | Meaning | Counts as backed up in the summary |
|-------|------------------|---------|------------------------------------|
| Current | "Backed up" + relative time of the last backup | Saves match the newest complete backup | Yes |
| Changed | "Changed since last backup" | Saves changed after the newest backup | No |
| Partial | "Last backup was incomplete" | The newest backup missed files that could not be read | No |
| Never | "Never backed up" | Save data exists, no backup | No |
| No saves | "No save data yet" | Save folder missing or empty | Left out of the count |
| Unknown | "Can't check right now" + reason | Backup drive not connected, files unreadable | No; shown separately |
| Attention | "Needs attention" + reason | Blocked until the player acts (backup folder inside a save folder, interrupted restore) | No; shown separately |

- **Open owner decision: "backed up" or "protected"** in the headline ("4 of 6 games backed
  up"). Research recommends "backed up": "protected" implies resilience against disk failure the
  app does not promise. Show the summary so the word can be swapped.
- The summary never hides Unknown and Attention inside one green number.
- "Backed up" is about content, not age: a game untouched for two years is current; the
  last-backup time is secondary.
- Never use "verified" in a status; only an explicit content check earns that word.
- Right after a restore a game must not read as "changed" (v1 does:
  `screenshots/dark-23-restore-done.png`).

## 6. What to deliver

**Three variants with different ideas:**

- **A — Refined.** The familiar list, done right: clear hierarchy, one primary action, a summary.
  The safe choice.
- **B — Restructured.** A different arrangement of the same content, for example master-detail
  with a per-game panel that holds backup history and restore, or games grouped by state.
- **C — Wildcard.** The designer's own idea, bound only by section 3. Surprise the owner.

For each variant, one or two sentences on its idea and what it trades away, and these states:

1. **Normal**: the six demo games below, one selected, in **light and dark**.
2. **Bulk run**: three changed games backing up: overall progress, which game is running, which
   are waiting, Cancel; then the closing summary with one count per outcome (backed up, already
   up to date, blocked, failed, cancelled).
3. **Attention**: one game blocked because the backup folder is inside its save folder, with its
   fix; and the backup drive disconnected (every game Unknown, said once, not on every game).

After the owner picks, the chosen variant adds: one game backing up on its own (it first shows
"Checking what changed…", then percent and MB/s), the empty first run, search with no match, the
per-game actions and how they open from mouse and keyboard, and the dialogs in section 7.

Demo data (fictional games; do not use real game titles or real user paths):

| Game | State |
|------|-------|
| Ember Hollow | Backed up 2 days ago |
| Tidewatch | Changed since last backup (backed up 5 days ago) |
| Iron Meridian: Siege Edition | Changed; 640 MB; used for busy and restore states |
| Lantern Road | Never backed up |
| Quiet Orchard | Backed up 2 minutes ago |
| Starfall Drift | No save data yet |

Backup folder `E:\SaveBackups`; save folders under `C:\Users\Player\Saved Games\…`.

## 7. Moments the design must cover (content, not form)

Each row says what the player must learn and decide. Whether it is a dialog, a panel, an inline
message or a banner is open, except where a row says otherwise.

| Moment | v1 picture | Must convey |
|--------|-----------|-------------|
| Choosing a backup to restore | `dark-03`, `dark-04` | Every backup of the game, newest first, with date, age and size; deleting one is possible but quiet, and its confirmation does not look like a safe action (`dark-05`) |
| Confirming a restore | `dark-21` | Asked **before** anything is written. Which game, which folder gets replaced, which backup (date and age), a warning when the current saves are newer ("restoring undoes 2 days of play"), and the promise "your current saves are backed up first; if that fails, nothing changes". Cancel is the default. In a bulk restore each game is asked in turn and can be skipped without stopping the rest |
| Adding a game | `dark-09` | Name with suggestions from a known-games table, save folder with Browse, a PCGamingWiki lookup, problems shown while typing (including a save folder that overlaps the backup folder) |
| Finding games on this PC | `dark-25` | What was found, ticked for adding; what was left out and why; an honest empty result |
| Changing a game's save folder | not captured | Same as the folder part of adding |
| About | `dark-11` | Version, build date, user guide link, open the log folder |
| **Recovery after a crash (new)** | — | At start, before anything else, once per interrupted restore: what happened in one sentence, what is safe, and the choices "Finish restore" / "Put old saves back" / "Open folder" / "Not now" |
| **Closing while something runs (new)** | `dark-19` (v1 only refuses) | "Cancel and close" or "Keep waiting"; during the final step of a restore only "Keep waiting" |
| **Changing the backup folder (new)** | — | Offer to copy existing backups over, with counts, size and free space; progress and Cancel while copying; if declined, where the old backups stay |
| **Nothing changed (new)** | — | A backup that found nothing new says so ("Already backed up — nothing changed since …") and offers "Back up anyway" |
| **Second copy started (new)** | — | "SavegameBunker is already running", naming the games list it has open (a plain Windows message box, no design freedom here) |
| Success and failure | `dark-15`, `dark-12` | Success is brief and does not block, with one follow-up ("Show in folder"); a failure names the fix; an unexpected error offers "Show details" (opens the log folder). A refusal must not look like a success |

## 8. Feature checklist (each needs a place in the chosen design)

Back up one game (also Ctrl+B) · restore one game (also Ctrl+R) · pick which backup · delete one
backup · open save folder · change save folder · remove game from list (deletes nothing) · back up
all changed · back up selected games · restore selected games from their newest backups ·
multi-select for bulk actions · search by name · add game (name suggestions, PCGamingWiki lookup,
folder browse) · drop a save folder on the window to start adding · scan for known games ·
refresh · open the games list file in an editor · choose or change the backup folder (the first
backup asks) · theme follows Windows, switch for the session · About with version and user guide
· startup reminder for unsaved changes · startup report of a damaged games list · per-game
save-folder notes · per-game status and last backup time · size and last-changed time (a tooltip
or detail is enough) · in-place progress · bulk progress · free space on the backup drive · the
games-list file and the backup folder named somewhere (full path on hover) · empty states ·
actions disabled while something runs · close guarded while running · brief success messages ·
blocking failures · confirmations naming one act · unexpected-error report · window title with
version · tooltips.

New in v2: Cancel for every long operation · Back up anyway · nothing-changed notice · overall
summary · recovery prompt · overlap block with fix · backup-folder copy offer · open log folder ·
reopen the last games list.

## 9. Lessons from v1 (read after sketching, not before)

The full review is `06-SCREENSHOT-INVENTORY.md`; v1 is in `screenshots/dark-02-main-list.png`
and `light-02-main-list.png`. What players tripped over:

- Nine toolbar buttons of equal weight: the main action looks like "Switch theme".
- Backup and Restore are unlabelled up/down arrows of equal weight.
- The status mixes a verdict and two different times; there is no overall summary.
- Files and Size take a third of the width for low-value facts.
- Busy rows go blank; bulk progress pushes the list down and has no Cancel.
- A refusal appears in the same green as a success; every dialog is titled "SavegameBunker".

What worked: the empty first run (`dark-24-empty-state.png`: one sentence, Scan as the main
action, "Add a game manually" as the second), the specific startup reminder
(`dark-01-startup-reminder.png`), complete light and dark themes.

A technical note for whichever variant wins: v1's `DataGrid` caused real bugs (sort arrow out of
step with the data, the row menu acting on the wrong row, right-click not selecting). A list or
card template avoids that class. A per-game menu must act on the game it opened from; keyboard
shortcuts act on the selected game.

Not wanted: new features, a settings page beyond what section 8 lists, marketing copy, an
onboarding tour.
