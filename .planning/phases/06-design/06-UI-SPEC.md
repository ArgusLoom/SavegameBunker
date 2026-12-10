# UI spec: SavegameBunker v2 main window (DSGN-02/03)

**Status: approved by the owner, 2026-12-10.** Verified by the UI checker (7/7 dimensions) after two
revision rounds; later changes go through the owner. Amended the same day to follow the Phase 3
catalog-writer decisions (`03-CONTEXT.md` D-01 to D-07): damaged-list wording, the two save
refusals in §9, and known-games numbers taken from the table rather than written in (§10).

Source of truth for the look: the design canvas "SavegameBunker v2 main window", page **B final**
(artboards `B3*`), rendered 1:1 into `ui-spec/` (see §15). This spec writes down what the artboards show and the rules behind them, so the
WPF build does not have to guess. Where the two disagree, this file wins and the canvas gets fixed.

Chosen from three variants in `06-DESIGN-BRIEF.md` §6: **B, master–detail**, in its third draft.
Not taken: A (a single list with restore in a flyout) and C (an inbox of cards). Both stay on the
canvas page "Variants A–C" for reference.

## 1. Layout: three horizontal zones

```
┌ Title bar ─────────────────────────────────────────────── ─ □ × ┐  40
│ [icon] Verdict sentence                          [Primary action] │  ~68  verdict band
│        caption: n of m games backed up · …                        │
├──────────────────────┬────────────────────────────────────────────┤
│ Search               │ Selected game                              │
│ ▾ Needs you  3       │   name, status, [Back up] [⋯]              │
│   game … status      │   Save folder / Save data / Note           │
│ ▾ Backed up  2       │   Backups (newest first) [Restore…] [🗑]    │
│ ▾ No save data yet 1 │                                            │
│ [+ Add game][Find]   │                                            │
├──────────────────────┴────────────────────────────────────────────┤
│ 🖴 Backups: E:\SaveBackups · 1.1 TB free   Games list: games.json  ⚙ Settings │ 36  status bar
└───────────────────────────────────────────────────────────────────┘
```

| Zone | Answers | Holds |
|------|---------|-------|
| Verdict band | "Is everything safe?" and the main action | Verdict icon, one-sentence verdict, caption with counts, the only Primary button. Bulk progress and the run result replace it while they last. |
| Middle | "What needs me?" and "Do it" | Left: search, grouped game list, Add game / Find games. Right: the selected game, its facts, its backups with Restore. |
| Status bar | The environment | Backup folder and free space, games list file, Settings. Always in the same place. |

- Window minimum 1000 × 500 DIP; designed at 1200 × 760. All sizes below are DIP, so 100/125/150 %
  scale needs nothing extra.
- **List column width:** about a third of the window, 340 at the 1000 minimum, 400 at 1200, at most
  440. A `GridSplitter` lets the player drag it; the width is kept for the session only.
- Detail pane is the content layer: `surf` background, 1 px border top and left, top-left radius 8.
  It scrolls (`ScrollViewer`) when the window is short.

## 2. Visual tokens

Font: Segoe UI Variable (Display for the two titles, Text for everything else).

| Role | Size / line | Weight |
|------|-------------|--------|
| Verdict title; dialog title (§9) | 20 / 28 | Semibold |
| Detail title (game name) | 22 / 28 | Semibold |
| Section heading (Backups) | 14 / 20 | Semibold (WPF-UI BodyStrong) |
| Group header | 12 / 16 | Semibold |
| Body; dialog body (§9) | 14 / 20 | Regular |
| Caption (including the verdict band caption) | 12 / 16 | Regular |

Exactly four sizes (12, 14, 20, 22) and two weights (Regular 400, Semibold 600), the WPF-UI type
ramp. The canvas PNGs in `ui-spec/` still show the older 13 and 15 sizes for the group headers,
the section heading and the band caption; this spec wins (see the rule at the top), so build 12
and 14 and do not copy the sizes from the pictures.

Spacing scale, in DIP: **4 · 8 · 12 · 16 · 24 · 32**. Padding, gaps and margins are multiples
from this scale: 4 between an icon and its label, 8 between related controls and inside a
button, 12 inside a list row and between the facts grid's label and value, 16 inside cards and
dialogs and between sections, 24 around the detail pane's content and between dialog sections,
32 for the group header height and the empty-state gaps. Fixed component sizes (row 40, backup
row 56, status bar 36, title bar 40, monogram tiles 28 / 44–48) are sizes, not spacing. Exceptions
that are not on the scale: the 3 px selection bar, 1 px borders and dividers, and the radii
below.

**Why 12 is on the scale (decided, owner, 2026-12-10).** 12 is a deliberate step taken from the
Fluent / WPF-UI spacing ramp: it is the padding WPF-UI's own cards and list items use, so a row
built from it sits right next to the library's controls. It is used only for list-row padding and
for the gap between a label and its value in the facts grid. Nothing else may use 12; every other
padding, gap and margin takes 4, 8, 16, 24 or 32.

Radii: 4 for controls, 8 for cards, menus, dialogs, 10 for the 44–48 px icon tiles. Accent is
indigo, the same in both themes for brand recognition; status colours never double as accent.

| Token | Light | Dark | Use |
|-------|-------|------|-----|
| win | #F3F3F6 | #1E1E22 | Mica fallback, list column, status bar |
| surf | #FBFBFC | #28282D | Detail pane, dialogs, menus |
| card2 | #FFFFFF | #2F2F35 | Backup list card |
| bd | #E4E4E8 | #3A3A40 | Borders, dividers |
| text | #1A1A1E | #F2F2F5 | Text |
| t2 | #5C5C66 | #BBBBC4 | Secondary text (≥ 4.5:1 on win and surf) |
| ctl / ctlBd | #FFFFFF / #D4D4DA | #34343A / #4A4A52 | Standard buttons, inputs |
| sel | #E8E7F8 | #37344F | Selected row |
| accent / onAcc | #4F46C8 / #FFFFFF | #ADA4FF / #17133A | Primary button, selection bar, links |
| accBg | #EEEDFB | #322E52 | Running-state tint |
| ok / okBg | #1F7A3D / #E6F4EA | #72D08F / #1E3326 | Backed up |
| warn / warnBg | #8F5600 / #FFF4E0 | #F2B85C / #3A2E17 | Changed, never, incomplete |
| bad / badBg / onBad | #B42318 / #FDECEA / #FFFFFF | #FF8F85 / #3E2222 / #2A0D0A | Attention, errors, Delete |
| mute / muteBg | #5F6670 / #EDEEF2 | #AEB6C2 / #30333A | No saves, can't check, notes |

Colour split (60 / 30 / 10): about **60 %** is `surf` (the detail pane, dialogs, menus, the largest
surface), about **30 %** is `win` with `card2` and `bd` (list column, verdict band, status bar,
cards), and **10 % or less** is accent. Accent is reserved for exactly these elements: the single
window-level Primary button (a dialog's own Primary button is outside this budget, because the
dialog dims the window and is the only thing in play while it is open, §9), the 3 px selection bar, links (inline **Open**, PCGamingWiki, link buttons), the
running-state tint (`accBg` behind the verdict band while something runs, with the accent upload
icon and the progress bar fill), the **Checking…** clock icon in the list, and the dashed border
of the drop target. Nothing else is accent: status colours (ok, warn, bad, mute) never double as
accent, and accent never marks a state.

Per-game identity: a monogram tile (two letters: initials of the first two words, or the first two
letters of a one-word name) on a colour picked from eight muted hues by a hash of the name. White
text on all eight hues. No artwork.

**App icon (owner, 2026-12-10): v2 keeps the v1 icon**, the green gamepad with circling arrows on a
dark shield. It is the brand mark and the only artwork in the app. Three files, all already in
`src/SavegameBunker.App` and the same as in v1:

| File | Size | Use |
|------|------|-----|
| `app.ico` | multi-size | `ApplicationIcon`: the .exe, taskbar, Alt+Tab, Explorer |
| `titlebar-icon.png` | 32 × 32 px | `ui:TitleBar` icon, 16 DIP, as a pack resource (`ui:ImageIcon`); a .png because `ImageSource`'s type converter handles .ico unreliably |
| `empty-state-icon.png` | 128 × 128 px | First run (§11) and About (§9), 88 DIP, as in v1's About window |

Rules: the icon is shown as drawn, never recoloured, tinted or put on a tile, and it is the same in
light and dark (its silver rim carries it on both backgrounds). Its green is artwork, not a token:
it never counts as accent and never marks a state, so it does not compete with `ok`. It does not
appear in the verdict band, the list or the detail pane, which stay on Fluent symbols (§12.7). The
canvas artboards draw a placeholder indigo glyph in the title bar and a vault tile on the first-run
screen; this spec wins and both become the v1 icon.

## 3. Status vocabulary (brief §5, closed set)

The list shows a short form; the detail pane shows the full form. The group already says which
bucket a game is in.

| State | List (icon · text) | Detail line | Group | Counts as backed up |
|-------|--------------------|-------------|-------|---------------------|
| Current | — · relative time (t2) | ✓ Backed up · 2 days ago | Backed up | Yes |
| Changed | ◉ Changed (warn) | Changed since last backup · last backup 14 days ago | Needs you | No |
| Partial | ◐ Last backup incomplete (warn) | Last backup was incomplete · n files couldn't be read | Needs you | No |
| Never | ⚠ Never backed up (warn) | Never backed up | Needs you | No |
| No saves | ◌ No saves yet (mute) | No save data yet · the save folder doesn't exist yet | No save data yet | Left out |
| Unknown | ? Last 2 days ago (mute) | Can't check right now · last backup 2 days ago | Can't check right now | No, shown separately |
| Attention | ⛔ Blocked (bad) | Needs attention + InfoBar with the reason and the fix | Needs you (first) | No, shown separately |

Transient states while something runs: **Checking…** (clock, accent), **n %** with a 40 px bar,
**Waiting**, **Restoring**, and after a bulk run **No changes** for a game whose content was
unchanged.

Rules:
- Sorting: "Needs you" by urgency (attention, can't check, incomplete, changed, never), then A–Z.
  Other groups A–Z.
- After a restore the game reads **Backed up · restored the 25 Nov backup just now**, never
  "Changed". The safety copy taken before the restore becomes the newest backup and says so.
- The word "verified" appears nowhere.
- **Decided (OD16, owner, 2026-12-10): the status word is "backed up".** It is used in the
  verdict ("All 5 games are backed up"), the counts ("2 of 5 games backed up") and every state
  above. "Protected" is not used anywhere: it would imply resilience against disk failure that the
  app does not promise (brief §5). It is a fixed word, not a setting.

## 4. Verdict band

| Situation | Icon tile | Title | Caption | Buttons |
|-----------|-----------|-------|---------|---------|
| Some need a backup | shield ! (warn) | "3 games have play that isn't backed up" | "2 of 5 games backed up · Starfall Drift has no save data yet" | **Back up 3 games** (Primary) |
| A game is blocked | shield ! (bad) | "Lantern Road is blocked, and 2 games need a backup" | "… · 1 needs attention · …" | **Back up 2 games** |
| All backed up | shield ✓ (ok) | "All 5 games are backed up" | names what is left out | — |
| Drive missing | drive crossed (mute) | "Can't check your games right now" | "Backup drive E: isn't connected. Connect it, or choose another backup folder." | Choose backup folder… · **Check again** |
| One game running | upload (accent) | "Backing up Iron Meridian: Siege Edition" | "Checking what changed…" then "64 % · 412 of 640 MB · 38 MB/s · about 6 s left" | Cancel |
| Bulk running | upload (accent) | "Backing up 2 of 3 · Iron Meridian: Siege Edition" | MB, MB/s, time left; bar shows overall bytes | Cancel |
| Bulk finished | shield ✓ | "All 5 games are backed up" | "This run: 2 backed up · 1 already up to date · 0 blocked · 0 failed · 0 cancelled" | Show in folder · × |
| Restoring | upload (accent) | "Restoring Iron Meridian: Siege Edition" | "62 % · putting back the backup from 25 Nov 2026 · 380 of 612 MB" | Cancel |

Unknown and Attention are always counted in words, never folded into the backed-up number.
The bar in "Checking what changed…" is indeterminate.

## 5. Game list

- `ui:TextBox` with search icon, placeholder "Search n games". Filters across all groups.
  No match: centred message "No game matches "…"" with **Clear search** and **Add game…**;
  the detail pane says "Select a game to see its backups and restore them."
- `ListView`, `SelectionMode=Extended`, over a `CollectionViewSource` grouped by bucket.
  Virtualisation on: `IsVirtualizing`, `VirtualizationMode=Recycling`,
  `IsVirtualizingWhenGrouping=True`, `ScrollUnit=Pixel`.
- **Why `ListView`, not `DataGrid` (pitfall P-21, decided here):** the list has no column headers
  and a fixed sort (§3), so there is no sort glyph that can disagree with the data after the view
  model replaces or updates the collection, and no column resize to build. Right-click selects the
  game first and the menu passes that game as `CommandParameter`, because a `ContextMenu` is a
  separate visual tree where `AncestorType=Window` bindings fail silently (§8). Row state (status,
  progress, Checking, Waiting) lives on the row view model and is set only by the operation queue,
  so recycled containers cannot carry it to another row. A plain `ListView` with a row template
  has no edit mode and no commit model, which is all a read-only list of a few hundred rows needs.
- Group header 32 px: chevron (collapse, state kept for the session), name, count in t2.
  The header of the group in view sticks to the top while scrolling (small custom behaviour;
  plain headers are the fallback).
- Row 40 px, one line: 3 px selection bar · 28 px monogram · name (ellipsis, full name as tooltip)
  · status (icon + short text). **No buttons in rows.**
- Multi-select (Ctrl/Shift+click, Shift+arrows): selected rows show a tick in place of the
  monogram; the detail pane switches to the selection view (§6).
- `TextSearch.TextPath=Name`: typing a letter jumps.
- Below the list, one row: **Add game** and **Find games** (both labelled, standard buttons).
  Disabled while something runs.
- Dropping a folder on the window: the whole window tints with a dashed accent border and a card
  "Drop to add this save folder as a game" with the path; dropping opens Add a game with the folder
  filled in.

## 6. Detail pane

Single game, top to bottom:
1. **Header:** 48 px monogram, name (22/28, wraps), status line (icon, coloured state, t2 detail).
   Right: **Back up** (standard button, tooltip "Back up this game (Ctrl+B)") and **⋯**
   (Open save folder, Change save folder…, Remove from list…). Disabled while something runs.
2. **InfoBar** only for a blocked game: reason in one sentence, then **Change save folder…** (bad)
   and **Choose another backup folder…**. For an overlap the sentence is the one in "Overlap
   explanation" (§9) with the game named.
3. **Facts** as a label grid: Save folder (path, ellipsis, tooltip, inline **Open** link) · Save data
   (size, file count, last changed) · Note (per-game save-folder note, only if there is one).
4. **Backups**, "newest first": a card with one 56 px row per backup. Line 1 age ("14 days ago"),
   line 2 date, time, size, and a note when there is one ("your saves from before the restore").
   Right: **Restore…** (standard button with restore icon) and a delete icon button (t2).
   No backups: dashed box with one sentence saying why and what happens next, in body text (14,
   t2). The words, by case (the blocked one is drawn in `06-blocked-game.png`):
   - Game with save data, not blocked: "No backups yet. The first one is made when you back up
     ‹game›."
   - Blocked by an overlap: "No backups yet. The first one can run once the folders no longer
     overlap."
   - No save data yet: "No backups yet. The first one can be made once ‹game› has save data."
   - Drive missing: "No backups to show while the backup drive is disconnected. Connect it to see
     them."

Multi-select: stacked monograms, "3 games selected", hint "Ctrl+click or Shift+click in the list to
change the selection", **Back up selected** and **Restore newest backups…** (both standard), a card
listing each game with state and size, and one caption: "About 645 MB to back up. Restore asks about
each game first; Lantern Road has no backup yet."

## 7. Status bar and Settings

Left: drive icon, "Backups: E:\SaveBackups · 1.1 TB free" (full path as tooltip; drive missing turns
icon and "Drive not connected" red; before the first backup "not chosen yet · the first backup asks
for a folder"). Then "Games list: games.json" (full path as tooltip).
Right: **Settings** (gear + label, transparent button) opening a menu:

- caption "Backups go to E:\SaveBackups" · **Change backup folder…**
- Refresh · Open games list in editor · Reopen last games list · Open log folder
- caption "Theme" · Follow Windows (default) · Light · Dark (session only)
- About SavegameBunker

## 8. Keyboard and per-game actions

- **Ctrl+B** backs up the selected game(s). **Ctrl+R** restores the newest backup of the selected
  game and always asks first (§9).
- Right-click on a game selects it first, then opens the context menu for that game:
  Back up (Ctrl+B) · Restore newest backup… (Ctrl+R) · Open save folder · Change save folder… ·
  Remove from list…. **Shift+F10** or the Menu key opens the same menu for the selected game.
  Every menu binds its commands with the game it opened from as `CommandParameter`.
- Tab order: search → list → detail (Back up, ⋯, Open, each backup's Restore and delete) →
  Add game, Find games → Settings. Enter activates the focused button.
- Deferred, not designed away (brief §3): screen-reader work, High Contrast, Alt access keys.

## 9. Dialogs and messages

All dialogs are `ui:ContentDialog` over the dimmed window. Rules:
- The title names the act and the game. The most important line comes first.
- The accent button is the default (Enter). A dialog's own Primary button is outside the
  window-level "single Primary" budget (§2, §13): the window may show its one Primary button and a
  dialog its own at the same time, one per dialog. For **Restore, Delete and Remove the default is
  Cancel**; Delete is red.
- Dialog title is 20 / 28 Semibold and dialog body is 14 / 20 Regular (§2); no other sizes.
- **Button labels are a specific verb and noun** that says what the button does ("Restore backup",
  "Use this folder", "Continue with 6 games"). Bare "OK", "Save" and "Yes" do not appear. Allowed
  short labels: **Cancel** (always bare); **Close** only on a dialog where the button merely
  dismisses and changes nothing (Find games: nothing, Failure with a fix, Unexpected error,
  About); and the row buttons **Restore…** and **Back up**, where the row or header already names
  the object and the tooltip carries the full phrase (§12.8). The Second-copy Windows `MessageBox`
  "OK" is exempt: its wording is fixed by the brief.
- Refusals and failures carry a warning or error icon and are never green.
- Success is a brief, non-blocking snackbar at the bottom centre with one follow-up; never a dialog.

| Moment | Title | Must say | Buttons (default **bold**) |
|--------|-------|----------|-----------------|
| Confirm restore | Restore ‹game›? | Warning first when current saves are newer ("Restoring undoes everything you played since 25 Nov 2026 (14 days)"); backup date, age, size; folder that gets replaced; "Your current saves are backed up first. If that fails, nothing changes." | Restore backup · **Cancel** |
| Bulk restore | Restore ‹game›? 1 of 2 | Same per game; next game named; games without a backup left out | Restore backup · Skip this game · **Cancel all** |
| Delete one backup | Delete the backup from ‹date›? | Size, game, folder; "It can't be undone"; other backups and current saves unaffected | Delete backup (red) · **Cancel** |
| Remove from list | Remove ‹game› from the list? | Nothing is deleted; where saves and backups stay | Remove from list · **Cancel** |
| Recovery at start | A restore was interrupted | What happened, when; what is safe ("Your saves from before the restore are safe: they were backed up just before it started"); the two choices as command cards (see below) | Open folder · **Not now** (primary) |
| Close while running | Stop the backup and close? | What is running; finished backups are kept | Cancel and close · **Keep waiting** |
| Close in final restore step | SavegameBunker can't close yet | Why, in one sentence | **Keep waiting** |
| First backup | Where should backups go? | What the folder is for; a second drive is the better place; resolved folder with drive type and free space | **Use this folder** · Cancel |
| Change backup folder | Copy your backups to the new folder? | New and current folder with counts, size, free space; where old backups stay if declined | **Copy backups** · Start empty · Cancel |
| Copying backups | Copying backups to ‹folder› | Progress, counts, MB/s, time left; cancelling removes nothing | Cancel |
| Add a game | Add a game | Name with suggestions (§10); Save folder with Browse… and a live check ("Folder found · 4 files, 3.3 MB" / overlap error naming the backup folder, worded as in "Overlap explanation" below); "Look up the save location on PCGamingWiki" | **Add game** (disabled while invalid) · Cancel |
| Change save folder | Change save folder for ‹game› | Current folder and its problem; new folder with Browse… and live check (the same overlap error); PCGamingWiki link | **Use this folder** (disabled while invalid) · Cancel |
| Find games: scanning | Looking for games on this PC | "‹n› of ‹m› known games checked · ‹k› found so far" (‹m› is the size of the bundled table, read at run time), current game | Cancel |
| Find games: results | Find games on this PC | §10 | **Add n games** · Cancel |
| Find games: nothing | No new games found | How many were checked; honest reason; no controls for a list that isn't there | Add a game manually… · **Close** |
| Startup reminder | n games have play that isn't backed up | Which games, size, free space | **Back up n games** · Not now |
| Damaged games list | Some games couldn't be loaded | Which entries (line and reason), how many loaded, that the file was left as it is and the app won't change it until the entries are fixed (literal copy below) | Open games list · **Continue with ‹n› games** |
| Games list changed outside | The games list was changed outside SavegameBunker | Literal copy below (Phase 3 D-01, D-02) | Open games list · **Close** |
| Games list has damaged entries | The games list can't be changed right now | Literal copy below (Phase 3 D-06) | **Open games list** · Close |
| Failure with a fix | ‹game› can't be backed up | What failed, the fix in plain words | **‹fix›** · Close |
| Unexpected error | Something went wrong | What stopped, that nothing was changed, that the log has details | Show details (opens log folder) · **Close** |
| About | About SavegameBunker | App icon left (`empty-state-icon.png`, 88 DIP, §2) as in v1; version, build date, one-sentence description, user guide link, log folder link | **Close** |
| Second copy | SavegameBunker (plain Windows `MessageBox`) | "already running with the games list ‹path›" | OK |

**Literal copy for closing and for the backup folder (roadmap criterion 4).** The wording is taken
from the artboards `26`, `27`, `34` and `35` and is the text to build; ‹…› marks a value filled in
at run time (sizes and counts by §12.3, paths resolved as in §10). Default button in **bold**.

*Close while running* (`26-dlg-close-running.png`). Shown when the player closes the window while
a backup, a restore before its final step, or a backup-folder copy runs. Title: "Stop the backup
and close?". The body names what runs and what is kept; the rows below replace the body, the
buttons stay the same.

| What runs | Body | Buttons |
|-----------|------|---------|
| One game backing up | "‹game› is being backed up. Closing now cancels this backup." | Cancel and close · **Keep waiting** |
| Bulk backup | "‹game› is being backed up (‹2› of ‹3›). Closing now cancels this backup; the one already finished is kept." (plural "the ones already finished are kept" when more than one is done) | Cancel and close · **Keep waiting** |
| Restore, before the final step | Title "Stop the restore and close?". "Restoring ‹game› from ‹25 Nov 2026› is under way. Closing now cancels it; your current saves stay as they are." | Cancel and close · **Keep waiting** |
| Backup-folder copy | Title "Stop copying and close?". "Your backups are being copied to ‹F:\GameBackups›. Closing now cancels the copy; nothing is removed from ‹E:\SaveBackups›." | Cancel and close · **Keep waiting** |

*Close during the final step of a restore* (`27-dlg-close-restore.png`). Info icon, title
"SavegameBunker can't close yet". Body: "It is putting the restored saves of ‹game› in place. This
takes a few seconds; closing now could leave the folder half-written." One button, the default:
**Keep waiting**. No Cancel and no other way out of the final step; **Keep waiting** dismisses
the dialog and the window stays open.

*Change backup folder: copy offer* (`34-dlg-backup-folder-copy-offer.png`). Title: "Copy your
backups to the new folder?" A two-row label grid, then one sentence in body text (14 / 20, t2),
because it carries the consequence:

| Label | Value |
|-------|-------|
| New folder | ‹F:\GameBackups› · ‹1.8 TB› free |
| Current folder | ‹E:\SaveBackups› · ‹14› backups of ‹5› games · ‹3.9 GB› |

Caption (the "if declined, where the old backups stay" sentence): "If you start empty, the old backups
stay in ‹E:\SaveBackups›. You can still restore from them by switching back." Buttons: **Copy
backups** (Primary, default) · Start empty · Cancel. **Cancel** changes nothing: backups keep going
to the current folder. **Start empty** switches to the new folder without copying.

*Copying backups* (`35-dlg-backup-folder-copying.png`). Title: "Copying backups to ‹F:\GameBackups›".
Progress line: "‹6› of ‹14› backups · ‹1.6› of ‹3.9 GB› · ‹120 MB/s› · about ‹20 s› left", a determinate
bar, then: "If you cancel, nothing is removed from ‹E:\SaveBackups› and the backup folder stays as it
was." Button: **Cancel**.

**Recovery at start (G3), controls as drawn in `25-dlg-recovery.png`.** The two choices are not
footer buttons. They are two **command cards** inside the dialog body, stacked, each a clickable,
keyboard-focusable row (Tab reaches each, Enter or Space activates) with a bold name and a one-line
description:
- **Finish restore** — "Puts the 25 Nov backup in place, as you asked." Completes the interrupted
  restore from the backup the player chose.
- **Put old saves back** — "Returns to the saves you had before the restore." Rolls back to the
  saves that were backed up just before the restore started.

Neither card is the default button and neither is pre-focused: the player has to choose, and Enter
alone does nothing destructive. Only the choices that are safe for the state found on disk are
drawn (D2). The footer holds two buttons: **Open folder** (standard) opens the game's folder in
Explorer so the player can look first, changes nothing and leaves the dialog open; **Not now**
(primary, the default, Enter) closes the dialog without touching anything. Because nothing was
decided, the dialog asks again at the next start, once per interrupted restore. Choosing a card
starts the action with its progress in the verdict band (§4), then the next interrupted restore, if
any, gets its dialog (§12.5).

**Damaged games list.** Body, after the list of damaged entries (line and reason): "The other ‹6›
games loaded normally. ‹games.json› was left as it is, and SavegameBunker won't change it until the
damaged entries are fixed." No copy of the file is made here: the app writes nothing while entries
are damaged (Phase 3 D-06). Artboard `37` still shows a `games.json.bak` sentence and an OK button;
both are superseded. The primary button's label is **Continue with ‹n› games**, where ‹n› is the
number of games that did load: it dismisses the report and carries on with exactly those games,
which is all the button does. **Open games list** opens the file in the editor and leaves the
dialog open.

**Save refusals (Phase 3 D-01, D-02, D-06).** A change made in the app (add a game, change a save
folder, remove a game, change the backup folder) is written to the games list only when it is safe.
When it is not, nothing is written, the change is not applied, and one of these dialogs says so.
Neither is a success, so neither is green (rules above).
- *Changed outside.* Title "The games list was changed outside SavegameBunker". Body: "‹games.json›
  was changed after SavegameBunker loaded it, so your change wasn't saved. The list has been
  reloaded with the new contents. Please ‹add Ember Hollow› again." (‹…› names the act that was
  refused.) Buttons: Open games list · **Close**.
- *Damaged entries.* Title "The games list can't be changed right now". Body: "‹games.json› has
  damaged entries (‹line 14›, ‹line 22›). Saving from SavegameBunker would drop them, so nothing was
  changed. Fix them in the editor, then choose Refresh." Buttons: **Open games list** · Close.

The safety copy `<games list>.bak` that the app writes before its first change in a session (Phase 3
D-03) is silent: it appears in no dialog.

**Overlap explanation (Add a game, Change save folder, blocked-game InfoBar).** A save folder and
the backup folder must not contain each other, because a backup would then copy the backups into
themselves. The live check under the Save folder field, drawn in `29-dlg-add-game-overlap.png`,
says in an error colour with the error icon, and names the backup folder:
- Save folder contains the backup folder: "This folder contains your backup folder
  E:\SaveBackups, so a backup would copy your backups into themselves. Choose the game's own save
  folder."
- Save folder inside the backup folder: "This folder is inside your backup folder E:\SaveBackups,
  so a backup would copy your backups into themselves. Choose the game's own save folder."

The fix is always in the same sentence: choose the game's own save folder. While the error shows,
the dialog's action button (**Add game** or **Use this folder**) stays disabled and nothing is
saved. The blocked game's InfoBar (§6) uses the same first sentence with the game named ("‹game›'s
save folder contains your backup folder E:\SaveBackups, so a backup would copy your backups into
themselves.") and offers the fix as its two buttons: **Change save folder…** (for the game's own
folder) and **Choose another backup folder…** (to move the backups out of the way).

Snackbars (non-blocking, one follow-up, dismiss ×):
- "Backed up ‹game› · 640 MB · just now" · **Show in folder**
- "Already backed up · nothing in ‹game› changed since ‹date›" · **Back up anyway**
- "Restored ‹game› from ‹date›. Your saves from before the restore are kept as the newest backup."
  · **Show in folder**

## 10. Known-games table (the bundled table)

- **Find games results:** every game found is ticked; most recently played first; "n games with save
  data found"; **Select all / Select none**; scrolling list (row: tick, monogram, name, "played …
  · size · …\path"); "Already in your list n" and "Left out n" as collapsed rows with the reason
  (shared save folder, needs administrator rights). The shipped table has no shared save folder.
  Scan still skips a shared template if a later edit brings one back. No count of the table is
  written into this spec or into UI copy: the file is the number.
- **Add a game suggestions:** start after the first characters; at most 6–8 shown with "n of m
  matches · keep typing to narrow it down"; ranking: found on this PC first, then prefix matches;
  leading articles and punctuation ignored; aliases match ("also known as …"); games already in the
  list greyed out with "In your list"; second line is the resolved path and whether it exists here.
- **Paths are always resolved** (C:\Users\…), never shown as `%LOCALAPPDATA%` templates. Long paths
  are cut at the front ("…\AppData\Local\…"), full path as tooltip.
- Names run to about 85 characters: ellipsis, full name as tooltip, everywhere.

## 11. Empty first run

Band hidden. Centre: the app icon (`empty-state-icon.png`, 88 DIP, no tile, §2), "Keep your game saves safe", one sentence, **Find games on this PC**
(Primary), **Add a game manually…**, hint "You can also drop a save folder onto this window."
Status bar: "Backups: not chosen yet · the first backup asks for a folder".

Literal copy, as drawn in `16-first-run-empty.png`: title "Keep your game saves safe" (20 / 28
Semibold, centred); the one sentence "SavegameBunker looks for the games it knows on this PC. You
choose which ones to back up." (14 / 20 Regular, t2, centred, wraps to two lines); buttons **Find
games on this PC** (Primary) and **Add a game manually…** (standard); hint "You can also drop a
save folder onto this window." (12 / 16 Regular, t2).

## 12. Behaviour

Defaults agreed for the build; each one is a rule, not a suggestion.

### 12.1 Selection
- **At start:** the game selected when the app last closed, if it is still in the list; otherwise
  the first game in "Needs you"; otherwise the first game in the list. With no games, nothing.
- **When a game changes group** (after a backup, a restore or a refresh) the selection stays on that
  game and the list scrolls it into view. Selection never jumps to another game by itself.
- **After removing a game** the next game in the same group is selected, else the previous one.
- **Search** keeps the selection if the selected game still matches; otherwise nothing is selected
  and the detail pane shows its placeholder (§5).
- Multi-select ends with a plain click or Esc; the detail pane returns to the clicked game.

### 12.2 When actions are available

| Action | Disabled when | What the player sees |
|--------|---------------|----------------------|
| Back up (one game, Ctrl+B) | no save data · blocked · drive missing · something runs | Button greyed (40 % opacity); tooltip says why |
| Back up n games (band) | nothing needs a backup · drive missing · something runs | Button hidden when nothing needs a backup; Cancel replaces it while running |
| Restore… (Ctrl+R) | the game has no backup · drive missing · something runs | Greyed; the backups list explains when it is empty |
| Delete a backup | drive missing · something runs | Greyed |
| Change save folder · Remove from list | something runs | Greyed |
| Add game · Find games | something runs | Greyed |
| Settings menu | never | Change backup folder and Refresh greyed while something runs |

"Something runs" means any backup, restore, scan or backup-folder copy. Selection, search and
scrolling stay available while something runs.

### 12.3 Times and numbers
- **Relative time:** under 1 minute "just now"; under 1 hour "n minutes ago"; today "n hours ago";
  the day before "yesterday"; under 7 days "n days ago"; under 5 weeks "n weeks ago"; under 12 months
  "n months ago"; after that "over a year ago". Singular forms where n is 1 ("1 minute ago").
- **Absolute date** appears only next to a relative one (backups list, restore dialog), always as
  "25 Nov 2026, 21:14" in the Windows short-date order of the user's culture.
- Relative times refresh once a minute while the window is open.
- **Sizes:** KB, MB, GB, TB with one decimal below 10 ("4.7 MB"), none above ("640 MB").
  **Counts** use the culture's thousands separator ("1,234" / "1.234").

### 12.4 Rows after a bulk run
- **Backed up / already up to date:** the game moves to "Backed up" with "just now" or its
  unchanged time.
- **Failed:** the game keeps its state (the status set in §3 stays closed) and stays in "Needs you";
  the detail pane shows an InfoBar (Severity=Error) with the reason and the fix, as in the failure
  dialog, until the next backup of that game. The band's run result names the failed games.
- **Blocked:** shows Attention as usual (§3).
- **Cancelled:** games not yet done keep their previous state; the one that was running keeps its
  previous state too (a cancelled backup leaves nothing behind).
- The run result stays in the verdict band until dismissed or until the next action starts.

### 12.5 Start-up order
One at a time, each waits for the previous one to close:
1. Recovery after a crash (one dialog per interrupted restore).
2. Damaged games list report.
3. Startup reminder for games with changes not backed up. Not shown when 1 or 2 appeared, and
   not more than once per day.

The main window is visible behind them from the start.

### 12.6 Snackbars
Shown for 6 seconds; the timer pauses while the pointer is over it or it has keyboard focus. A
new one replaces the old one. Dismiss with × or Esc.

### 12.7 Icons
Fluent System Icons as shipped with WPF-UI (`ui:SymbolIcon`, `SymbolRegular`); names to be
checked against the installed version.

| Use | Symbol |
|-----|--------|
| Back up | `ArrowUpload24` |
| Restore | `ArrowCounterclockwise24` |
| Delete backup | `Delete24` |
| More (⋯) | `MoreHorizontal24` |
| Search · Find games | `Search24` |
| Add game | `Add24` |
| Open / change save folder | `FolderOpen24` · `FolderArrowRight24` |
| Remove from list | `SubtractCircle24` |
| Settings | `Settings24` |
| Backup drive · missing | `HardDrive20` · `HardDrive20` with a strike overlay, or `PlugDisconnected24` |
| Verdict: needs a backup · all backed up · blocked | `ShieldError24` · `ShieldCheckmark24` · `ShieldError24` in bad colour |
| Status: changed · never · incomplete · no saves · can't check · blocked · waiting | `RecordStop24` · `Warning24` · `CircleHalfFill24` · `SubtractCircle24` · `QuestionCircle24` · `Prohibited24` · `Clock24` |
| Success · info · error | `CheckmarkCircle24` · `Info24` · `ErrorCircle24` |
| Group chevron | `ChevronDown24` / `ChevronRight24` |
| External link | `Open24` |

### 12.8 Tooltips
Every icon-only button has a tooltip and the same text as `AutomationProperties.Name`:
- ⋯ on a game: "More actions for ‹game›"
- delete icon on a backup: "Delete the backup from ‹date›"
- group chevron: "Collapse ‹group›" / "Expand ‹group›"
- Back up: "Back up this game (Ctrl+B)"; Restore…: "Restore this backup", newest one adds
  "(Ctrl+R restores the newest)"
- A disabled button's tooltip says why it is disabled ("Connect drive E: to back up").
- Truncated names and paths show the full text as tooltip.

### 12.9 Per-game note
The note belongs to the save folder ("Siege Edition writes to the base game's folder"). It is an
optional one-line field "Note" under the save folder in **Add a game** and **Change save folder**,
shown in the detail pane only when it is not empty. Not drawn on the canvas yet.

## 13. WPF-UI 4.x mapping

| Element | Control |
|---------|---------|
| Window | `ui:FluentWindow`, `WindowBackdropType=Mica`, `ExtendsContentIntoTitleBar`; `ui:TitleBar` with app name, version and the app icon (`titlebar-icon.png` via `ui:ImageIcon`, §2) |
| Verdict icon | `Border` (radius 10) + `ui:SymbolIcon` |
| Primary action | `ui:Button Appearance=Primary` (only one per window; a dialog's own Primary button does not count, §9) |
| Other buttons | `ui:Button Appearance=Secondary`; links and Settings `Appearance=Transparent` |
| Progress | `ProgressBar` (indeterminate while checking) |
| Search | `ui:TextBox` with `Icon=Search` |
| List | `ListView` + `CollectionViewSource.GroupDescriptions` + `GroupStyle`; `GridSplitter` beside it |
| Blocked notice | `ui:InfoBar Severity=Error` with action buttons |
| Backups | `ItemsControl` inside a `ui:Card` |
| Menus | `ContextMenu` (row, ⋯, Settings) |
| Dialogs | `ui:ContentDialog` |
| Messages | `ui:Snackbar` |
| Add-game suggestions | `ui:AutoSuggestBox` with a two-line item template |

## 14. Open items

- **To check against the engine:** the detail line for Partial ("n files couldn't be read") assumes
  the engine reports how many files it missed.
- **To check against the engine (recovery):** that "Open folder" in the recovery dialog should open
  the game's save folder (assumed in §9), and which of the two command cards the on-disk state
  allows (D2 state table, Phase 5).
- **Not drawn yet:** the Note field in Add a game and Change save folder (§12.9); focus visuals for keyboard navigation; German strings (layout checked for
  ~30 % longer text only by estimate: list status, band title and buttons fit); dark variants of
  every dialog (two are drawn, the rest use the same tokens).
- **To verify in the build:** sticky group headers in a virtualised grouped `ListView`; the
  `AutoSuggestBox` popup may overlap the dialog edge, as on the canvas.

## 15. Visual references

Every state as a 1:1 PNG (1200 × 760 DIP at 100 %; the minimum-size one is 1000 × 500) in
`ui-spec/`, rendered from the canvas page "B final" on 10 Dec 2026. They are references, not
assets: build from the tokens in §2, not by sampling the pictures. If the canvas changes, render
them again.

**The pictures are not normative.** Where a picture and this text disagree, the text wins and the
picture is wrong. Known differences, not redrawn: font sizes 13 and 15 (§2); the title-bar glyph and
the first-run vault tile, both replaced by the app icon (§2, §11); `37` (the `games.json.bak`
sentence and the OK button, §9); `43` and `31` (known-games counts, §10). The two save refusals
(§9) have no picture.

| Group | Images |
|-------|--------|
| Everyday | [Normal, light](ui-spec/01-normal-light.png) · [Normal, dark](ui-spec/02-normal-dark.png) · [Multi-select](ui-spec/03-multi-select.png) |
| Running and states | [Bulk run](ui-spec/04-bulk-run-dark.png) · [Bulk done](ui-spec/05-bulk-done.png) · [Blocked game](ui-spec/06-blocked-game.png) · [Drive disconnected](ui-spec/07-drive-disconnected-dark.png) |
| 250 games | [1200 × 760](ui-spec/08-250-games.png) · [1000 × 500, scrolled](ui-spec/09-250-games-1000x500-dark.png) |
| Single game and restore | [Checking](ui-spec/10-single-checking.png) · [Running](ui-spec/11-single-running.png) · [Done](ui-spec/12-single-done-snackbar.png) · [Nothing changed](ui-spec/13-nothing-changed.png) · [Restoring](ui-spec/14-restore-running-dark.png) · [Restored](ui-spec/15-restore-done.png) |
| First run, search, drop, menus | [Empty](ui-spec/16-first-run-empty.png) · [No match](ui-spec/17-search-no-match.png) · [Drop](ui-spec/18-drop-save-folder.png) · [Right-click menu](ui-spec/19-menu-game-rightclick.png) · [⋯ menu](ui-spec/20-menu-game-more.png) · [Settings menu](ui-spec/21-menu-settings.png) |
| Dialogs: restore and closing | [Restore](ui-spec/22-dlg-restore.png) · [Bulk restore](ui-spec/23-dlg-restore-bulk.png) · [Delete backup](ui-spec/24-dlg-delete-backup.png) · [Recovery](ui-spec/25-dlg-recovery.png) · [Close while running](ui-spec/26-dlg-close-running.png) · [Close during restore](ui-spec/27-dlg-close-restore.png) |
| Dialogs: games | [Add game, suggestions](ui-spec/28-dlg-add-game-suggestions.png) · [Add game, overlap](ui-spec/29-dlg-add-game-overlap.png) · [Change save folder](ui-spec/30-dlg-change-save-folder.png) · [Find games, scanning](ui-spec/43-dlg-find-games-scanning.png) · [Find games, results](ui-spec/31-dlg-find-games.png) · [Nothing found](ui-spec/32-dlg-find-games-none.png) · [Remove](ui-spec/33-dlg-remove-game.png) |
| Dialogs: app | [First backup](ui-spec/42-dlg-first-backup-folder.png) · [Copy offer](ui-spec/34-dlg-backup-folder-copy-offer.png) · [Copying](ui-spec/35-dlg-backup-folder-copying.png) · [Startup reminder](ui-spec/36-dlg-startup-reminder.png) · [Damaged list](ui-spec/37-dlg-damaged-games-list.png) · [Failure](ui-spec/38-dlg-failure-with-fix.png) · [Unexpected error](ui-spec/39-dlg-unexpected-error.png) · [About](ui-spec/40-dlg-about.png) · [Second copy](ui-spec/41-msg-second-copy.png) |
| Dark dialogs | [Restore](ui-spec/44-dlg-restore-dark.png) · [Delete backup](ui-spec/45-dlg-delete-backup-dark.png) |

## UI Considerations

State coverage per surface, from the UI-consideration probe run after verification (2026-12-10).
**Explicit** rows are truths the build must meet; **backstop** rows are checked by a visual or
UI-state test; **dismissed** rows do not apply, with the reason. Copy for empty and error states
stays in §6, §9 and §11; this section only references it. Rows marked *owner, 2026-12-10* were
decided in the probe and are rules like the rest of this spec.

| Surface | State | Status | Truth / reason |
|---------|-------|--------|----------------|
| Verdict band (§4) | empty | explicit | No games: band hidden, first-run centre shown (§11). |
| | loading | explicit | *Owner, 2026-12-10:* during the initial status check the band reads "Checking your games…" with an indeterminate bar and no Primary button; "Checking what changed…" covers a running backup (§4). |
| | error | explicit | Drive missing row (§4); failed games named in the run result (§12.4). |
| | populated · zero-one-many | explicit | Rows for some / blocked / all / running / bulk / restoring (§4). Counts always in words (§3). *Owner, 2026-12-10:* when more than one game would be named (blocked games in the title, games left out in the caption), the band counts instead ("2 games are blocked", "2 games have no save data yet"). |
| | partial | explicit | Run result lists backed up · up to date · blocked · failed · cancelled (§4, §12.4). |
| | overflow · long-text | explicit | *Owner, 2026-12-10:* the band title wraps to at most two lines, then ellipsis with the full text as tooltip; the band grows to fit. |
| Search (§5) | empty · populated | explicit | Placeholder "Search n games"; filters across groups (§5). |
| | error (no match) | explicit | "No game matches "…"" with Clear search / Add game… (§5). |
| | loading · partial · overflow · zero-one-many | dismissed | Filtering is synchronous over an in-memory list; no async or partial result exists. |
| | long-text | backstop | `{ statement: "A long query does not resize the search box or push the list", verification: backstop }` |
| Game list (§5) | empty | explicit | First run §11; search no-match §5. |
| | loading | explicit | *Owner, 2026-12-10:* until a game's initial status check finishes, its row shows **Checking…** (clock, accent, §3) and it sits in its last known group; Back up and Restore stay disabled for that game; rows update in place as checks finish. |
| | error | explicit | Unknown ("Can't check right now") and Attention states (§3). |
| | populated · zero-one-many | explicit | Grouped rows, counts in headers, groups with zero games hidden (§3, §5). |
| | partial | explicit | Partial state "Last backup incomplete" (§3). |
| | overflow | backstop | `{ statement: "250 games scroll smoothly with virtualisation on; sticky group header or plain-header fallback (§5, 08/09 artboards)", verification: backstop }` |
| | long-text | explicit | Name ellipsis, full name as tooltip (§5, §10). |
| Detail pane (§6) | empty | explicit | No selection: "Select a game to see its backups and restore them." (§5); no backups: four literal cases (§6). |
| | loading | backstop | `{ statement: "While save-data size and file count are being read, the Facts row shows Checking… instead of a stale or zero value", verification: backstop }` |
| | error | explicit | Blocked InfoBar (§6); failure InfoBar after a bulk run (§12.4). |
| | populated · zero-one-many | explicit | One game / multi-select view (§6); backups card one row per backup. |
| | partial | explicit | Partial detail line (§3). |
| | overflow | explicit | Pane scrolls (`ScrollViewer`, §1) for many backups or many selected games. |
| | long-text | explicit | Name wraps (22/28, §6); paths cut at the front with tooltip (§10). |
| Status bar (§7) | empty | explicit | "Backups: not chosen yet · the first backup asks for a folder" (§7, §11). |
| | error | explicit | Drive missing: icon and "Drive not connected" in red (§7). |
| | populated | explicit | Folder, free space, games list (§7). |
| | long-text · overflow | explicit | Full path as tooltip (§7); paths cut at the front (§10). |
| | loading · partial · zero-one-many | dismissed | Free space is read synchronously with the drive check; one folder, one file. |
| Restore / bulk restore (§9) | all | explicit | Confirm copy, per-game bulk flow, progress in the band, snackbar after (§4, §9). |
| Delete backup · Remove from list (§9) | all | explicit | Literal titles, default Cancel, Delete red (§9). |
| Recovery at start (§9) | populated · zero-one-many | explicit | One dialog per interrupted restore, in order (§12.5); only safe cards drawn (D2). |
| | error · partial | ⚠ unresolved — planner must treat as assumption | Which cards the on-disk state allows and what Open folder opens are open engine checks (§14). |
| | empty · loading · overflow | dismissed | Shown only when an interrupted restore exists; no async content. |
| Close while running (§9) | all | explicit | Four literal cases plus the final-step variant (§9). |
| Add a game (§9, §10) | empty | explicit | Action button disabled while invalid (§9). *Owner, 2026-12-10:* when no known game matches the typed name, the suggestion popup shows one non-selectable row: "No known game matches. You can still add it by choosing its save folder." |
| | loading · populated · zero-one-many | explicit | Suggestions start after the first characters, 6–8 shown with "n of m matches" (§10); live folder check (§9). |
| | error | explicit | Overlap sentences (§9). |
| | partial · overflow | explicit | "keep typing to narrow it down" (§10). |
| | long-text | explicit | Names and paths ellipsis + tooltip (§10). |
| Change save folder (§9) | all | explicit | Same live check and overlap copy as Add a game (§9). |
| Find games (§9, §10) | loading | explicit | Scanning dialog with counts and Cancel (§9). |
| | empty | explicit | "No new games found" (§9). |
| | error · partial | explicit | "Left out n" with reason; "Already in your list n" (§10). |
| | populated · zero-one-many · overflow | explicit | Ticked scrolling list, Select all / none, "Add n games" (§10). |
| Backup folder change (§9) | all | explicit | First backup, copy offer, copying — literal copy (§9). |
| App messages (§9) | overflow · zero-one-many | explicit | *Owner, 2026-12-10:* a dialog that lists games or entries (startup reminder, damaged games list) shows every entry in a scrolling box of about six visible rows; its title counts. |
| | long-text | explicit | *Owner, 2026-12-10:* dialog titles wrap to at most two lines, then ellipsis with the full text as tooltip. |
| | error · populated · empty · loading · partial | explicit | Literal rows in §9; snackbars §9, §12.6. |
| First run (§11) | all | explicit | Literal copy (§11). |
