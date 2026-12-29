# UI spec: the SavegameBunker main window

The contract of the window as version 2.0 builds it: layout, look, states, dialogs and the literal texts.
Code, tests and the wiki cite its sections by number ("UI-SPEC section 5"), so the numbers do not change.

The owner approved the design on 2026-12-10 and accepted the built window and its texts on 2026-12-28.
This document was brought in line with the built app on 2026-12-29. Where it and the code disagree, the code
is right and this text needs a fix. The texts themselves live in
[`Strings.resx`](../src/SavegameBunker.App/Properties/Strings.resx); [SPEC.md](../SPEC.md) says what the app
does, this file how the window shows it. ‹…› marks a value filled in at run time.

Design chosen from three variants: master-detail. A single list with restore in a flyout, and an inbox of
cards, were not taken. The word for a safe game is "backed up" (section 3).

## 1. Layout: three horizontal zones

```
┌ Title bar ─────────────────────────────────────────────── ─ □ × ┐  40
│ [icon] Verdict sentence                          [Primary action] │  ~68  verdict band
│        caption: n of m games backed up · …                        │
├──────────────────────┬────────────────────────────────────────────┤
│ Search               │ Selected game                              │
│ ▾ Needs you  3       │   name, status, [Back up] [⋯]              │
│   game … status      │   Save folder / Save data / Last changed   │
│ ▾ Backed up  2       │   Backups (newest first) [Restore…] [🗑]    │
│ ▾ No save data yet 1 │                                            │
│ [+ Add game][Find]   │                                            │
├──────────────────────┴────────────────────────────────────────────┤
│ 🖴 Backups: E:\SaveBackups · 1.1 TB free   Games list: games.json  ⚙ Settings │ 36  status bar
└───────────────────────────────────────────────────────────────────┘
```

| Zone | Answers | Holds |
|------|---------|-------|
| Verdict band | "Is everything safe?" and the main action | Verdict icon, one-sentence verdict, caption with counts, the only Primary button. Progress and the result of a bulk run replace it while they last. |
| Middle | "What needs me?" and "Do it" | Left: search, grouped game list, Add game / Find games. Right: the selected game, its facts, its backups with Restore. |
| Status bar | The environment | Backup folder and free space, games list file, Settings. Always in the same place. |

- Window minimum 1000 × 500 DIP; designed at 1200 × 760. All sizes below are DIP, so 100/125/150 %
  scale needs nothing extra.
- **List column width:** a third of the window, between 340 and 440. A splitter lets the player drag it;
  the width is kept for the session only.
- Detail pane is the content layer: `surf` background, 1 px border top and left, top-left radius 8.
  It scrolls when the window is short.

## 2. Visual tokens

Font: Segoe UI Variable (Display for the two titles, Text for everything else).

| Role | Size / line | Weight |
|------|-------------|--------|
| Verdict title; dialog title (section 9) | 20 / 28 | Semibold |
| Detail title (game name) | 22 / 28 | Semibold |
| Section heading (Backups) | 14 / 20 | Semibold (WPF-UI BodyStrong) |
| Group header | 12 / 16 | Semibold |
| Body; dialog body (section 9) | 14 / 20 | Regular |
| Caption (including the verdict band caption) | 12 / 16 | Regular |

Exactly four sizes (12, 14, 20, 22) and two weights (Regular 400, Semibold 600), the WPF-UI type ramp.

Spacing scale, in DIP: **4 · 8 · 12 · 16 · 24 · 32**. Padding, gaps and margins are multiples from this
scale: 4 between an icon and its label, 8 between related controls and inside a button, 12 inside a list
row and between the label and the value of the facts grid, 16 inside cards and dialogs and between
sections, 24 around the content of the detail pane, 32 for the group header height and the gaps of empty
states. Fixed component sizes (row 40, backup row 56, status bar 36, title bar 40, monogram tiles
28 / 44 to 48) are sizes, not spacing. Kept off the scale on purpose: the 3 px selection bar, 1 px
borders, the radii, the 2 that sets a small icon on its line of text, the overlap of the stacked
monograms, and the library's own 3 in the menus.

**Why 12 is on the scale (owner, 2026-12-10).** 12 is a deliberate step from the Fluent / WPF-UI spacing
ramp: it is the padding of WPF-UI's own cards and list items, so a row built from it sits right next to
the library's controls. It is used only for list-row padding and for the gap between a label and its
value in the facts grid.

Radii: 4 for controls, 8 for cards, menus and dialogs, 10 for the 44 to 48 px icon tiles. Accent is
indigo, the same in both themes for brand recognition; status colours never double as accent. The keys
are in `src/SavegameBunker.App/Themes/Tokens.*.xaml`.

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
| snack | #DCDAF4 | #403C5E | Snackbar, with a border in accent (owner, 2026-12-28) |
| ok / okBg | #1F7A3D / #E6F4EA | #72D08F / #1E3326 | Backed up |
| warn / warnBg | #8F5600 / #FFF4E0 | #F2B85C / #3A2E17 | Changed, never, incomplete |
| bad / badBg / onBad | #B42318 / #FDECEA / #FFFFFF | #FF8F85 / #3E2222 / #2A0D0A | Attention, errors, Delete |
| mute / muteBg | #5F6670 / #EDEEF2 | #AEB6C2 / #30333A | No saves, can't check, notes |

Colour split (60 / 30 / 10): about **60 %** is `surf` (the detail pane, dialogs, menus), about **30 %** is
`win` with `card2` and `bd` (list column, verdict band, status bar, cards), and **10 % or less** is accent.
Accent is used for these only: the single window-level Primary button (a dialog's own accent button is
outside this budget, because the dialog dims the window and is the only thing in play, section 9), the
3 px selection bar, links, the running-state tint (`accBg` behind the verdict band while something runs,
with its icon and the progress bar fill), the **Checking…** clock icon in the list, the information icon
of a dialog, and the dashed border of the drop target. Status colours (ok, warn, bad, mute) never double
as accent, and accent never marks a state.

Per-game identity: a monogram tile (two letters: initials of the first two words, or the first two letters
of a one-word name) on one of eight muted hues picked by a hash of the name. White text on all eight hues.
No artwork.

**App icon (owner, 2026-12-10): version 2 keeps the version 1 icon**, the green gamepad with circling
arrows on a dark shield. It is the brand mark and the only artwork in the app. Three files in
`src/SavegameBunker.App`:

| File | Size | Use |
|------|------|-----|
| `app.ico` | multi-size | `ApplicationIcon`: the .exe, taskbar, Alt+Tab, Explorer |
| `titlebar-icon.png` | 32 × 32 px | `ui:TitleBar` icon, 16 DIP, as a pack resource (`ui:ImageIcon`); a .png because `ImageSource`'s type converter handles .ico unreliably |
| `empty-state-icon.png` | 256 × 256 px (owner, 2026-12-17) | First run (section 11) at 256 DIP, smaller only when the window is too low for it; About (section 9) at 88 DIP; drawn with `BitmapScalingMode=HighQuality` |

The icon is shown as drawn, never recoloured, tinted or put on a tile, and it is the same in light and
dark. Its green is artwork, not a token: it never counts as accent and never marks a state. It does not
appear in the verdict band, the list or the detail pane, which use Fluent symbols (section 12.7).

## 3. Status vocabulary (a closed set)

The list shows a short form; the detail pane shows the full form. The group already says which bucket a
game is in.

| State | List (icon · text) | Detail line | Group | Counts as backed up |
|-------|--------------------|-------------|-------|---------------------|
| Current | no icon · relative time (t2) | Backed up · 2 days ago | Backed up | Yes |
| Changed | Changed (warn) | Changed since last backup · last backup 14 days ago | Needs you | No |
| Partial | Last backup incomplete (warn) | Last backup was incomplete · n files couldn't be read (a version 1 archive has no number: "Last backup was incomplete", G16) | Needs you | No |
| Not fully checked | Not fully checked (warn) | Not fully checked · last backup 2 days ago | Needs you | No |
| Never | Never backed up (warn) | Never backed up | Needs you | No |
| No saves | No saves yet (mute) | No save data yet · the save folder doesn't exist yet | No save data yet | Left out |
| Unknown | Last 2 days ago, or Can't check (mute) | Can't check right now · last backup 2 days ago | Can't check right now | No, shown separately |
| Attention | Blocked (bad) | Needs attention, plus an InfoBar with the reason and the fix | Needs you (first) | No, shown separately |

Transient states while something runs: **Checking…** (clock, accent), **n %** with a 40 px bar,
**Waiting**, **Restoring**, and after a bulk run **No changes** for a game whose content was unchanged.

Rules:

- Groups stand in this order: Needs you, Can't check right now, Backed up, No save data yet. A group
  without games is not shown.
- Sorting: "Needs you" by urgency (attention, incomplete, then changed together with not fully checked,
  never), then A to Z. The other groups A to Z.
- After a restore the game reads **Backed up · restored the ‹date› backup ‹relative time›**, never
  "Changed" (D-04). The safety copy taken before the restore becomes the newest backup and says so.
- **Not fully checked (G6, BAK-09).** The status check could not read part of the save folder, or no
  version 2 archive has a readable manifest to compare with. The text does not blame the save folder.
- **Save folder path error (G7).** A save folder template that does not expand shows **Attention**, never
  "No saves yet". The detail pane carries the InfoBar of section 6.
- **Layout unknown (G8).** A game whose overlap check could not finish sits in **Can't check right now**,
  with Back up and Restore off; the InfoBar of section 6 explains. G7 wins when the template itself does
  not expand.
- Before a backup folder is chosen, a game with save data reads **Never backed up**.
- The word "verified" appears nowhere.
- **The status word is "backed up" (OD16, owner, 2026-12-10).** It is used in the verdict, the counts and
  every state above. "Protected" is not used anywhere: it would imply resilience against disk failure that
  the app does not promise. It is a fixed word, not a setting.

## 4. Verdict band

| Situation | Icon tile | Title | Caption | Buttons |
|-----------|-----------|-------|---------|---------|
| First check after start | clock (accent) | "Checking your games…" | indeterminate bar | none |
| Some need a backup | shield ! (warn) | "‹3› games need a backup" | "‹2› of ‹5› games backed up · ‹game› has no save data yet" | **Back up ‹3› games** (Primary) |
| A game is blocked | shield ! (bad) | "‹game› is blocked, and ‹2› games need a backup" | "… · 1 needs attention · …" | **Back up ‹2› games** |
| Only games that can't be checked | question mark (mute) | "‹game› can't be checked right now" | the counts | none |
| All backed up | shield with tick (ok) | "All ‹5› games are backed up" ("Your game is backed up" for one) | names what is left out | none |
| No game has save data | circle (mute) | "No game has save data yet" | none | none |
| Drive missing | plug pulled (mute) | "Can't check your games right now" | "Backup drive ‹E:› isn't connected. Connect it, or choose another backup folder." | Choose backup folder… · **Check again** |
| Backup folder missing on a connected drive | plug pulled (mute) | "Can't check your games right now" | "The backup folder ‹path› isn't there. A backup creates it, or choose another backup folder." | Choose backup folder… · **Check again** |
| One game running | upload (accent) | "Backing up ‹game›" | "Checking what changed…", then "‹412› of ‹640 MB› · ‹38 MB/s› · about ‹6› s left" | Cancel |
| Bulk running | upload (accent) | "Backing up ‹2› of ‹3› · ‹game›" | bytes, speed, time left; the bar shows overall bytes | Cancel |
| Bulk finished | shield with tick | the verdict of the games | "This run: 2 backed up · 1 already up to date · 0 blocked · 0 failed · 0 cancelled", plus "· 1 incomplete" and "· Failed: ‹names›" when there are any (G9) | Show in folder · × |
| Restoring | restore arrow (accent) | "Restoring ‹game›" ("Restoring ‹1› of ‹2› · ‹game›" for several) | "putting back the backup from ‹date›" with percent and bytes | Cancel |
| Recovery | (accent) | "Looking after an interrupted restore" | "Waiting for your answer" while a question is open | as the step allows |

- Unknown and Attention are always counted in words, never folded into the backed-up number.
- When more than one game would be named (blocked games in the title, games left out in the caption), the
  band counts instead ("2 games are blocked", "2 games have no save data yet") (owner, 2026-12-10).
- The title wraps to at most two lines, then an ellipsis with the full text as tooltip; the band grows to
  fit.
- The bar is indeterminate while the files are read. That line shows the bytes and, once two progress
  reports at least one second apart exist, the speed: "Checking what changed… · ‹412 MB› · ‹38 MB/s›".
- In the final step of a restore Cancel is off, and its tooltip reads "This step takes a few seconds and
  can't be stopped."
- A second line under the run result names the backups that are too large for the app to restore
  (section 9).

## 5. Game list

- Search box with search icon, placeholder "Search ‹n› games" ("Search 1 game" for one). It filters across
  all groups. No match: the centred message "No game matches “‹text›”" with **Clear search** and
  **Add game…**; the detail pane says "Select a game to see its backups and restore them."
- One list (`ui:ListView`), `SelectionMode=Extended`, grouped by bucket. Virtualisation on:
  `IsVirtualizing`, `VirtualizationMode=Recycling`, `IsVirtualizingWhenGrouping=True`.
- **Why a list, not a data grid:** there are no column headers and the sort is fixed (section 3), so no sort
  glyph can disagree with the data after the view model updates the collection, and there is no column
  resize to build. Right-click selects the game first and the menu passes that game as `CommandParameter`,
  because a `ContextMenu` is a separate visual tree where `AncestorType=Window` bindings fail silently
  (section 8). Row state lives on the row view model and is set only by the operation queue, so recycled
  containers cannot carry it to another row. A read-only list of a few hundred rows needs no more.
- Group header 32 px: chevron (folds the group, kept for the session), name, count in t2. The headers
  scroll with their rows.
- Row 40 px, one line: 3 px selection bar · 28 px monogram · name (ellipsis, full name as tooltip) ·
  status (icon and short text). **No buttons in rows.**
- Multi-select (Ctrl or Shift and click, Shift and arrows): selected rows show a tick in place of the
  monogram; the detail pane switches to the selection view (section 6).
- `TextSearch.TextPath=Name`: typing a letter jumps.
- Until a game's first status check finishes, its row shows **Checking…** and it sits in its last known
  group; Back up and Restore of that game are off; rows update in place as checks finish.
- Below the list, one row: **Add game** and **Find games** (labelled, standard buttons). Off while
  something runs, with a tooltip that says so.
- Dropping one existing folder on the window: the window tints with a dashed accent border and a card
  "Drop to add this save folder as a game" with the path; dropping opens Add a game with the folder filled
  in and no name. The folder is checked off the window thread before it is accepted.

## 6. Detail pane

Single game, top to bottom:

1. **Header:** 48 px monogram, name (22 / 28, wraps), status line (icon, coloured state, t2 detail).
   Right: **Back up** (standard button, tooltip "Back up this game (Ctrl+B)") and **⋯**, which opens the
   same menu as a right-click on the row (section 8). **Back up anyway** (G3, BAK-07) writes a new archive
   even when nothing changed; the snackbar action of section 9 stays.
2. **InfoBar** only for a game that needs a word, one sentence with the reason and the fix:
   - *Overlap (G2, APP-07).* The sentence names both paths: "‹game›'s save folder ‹path› contains your
     backup folder ‹path›, so a backup would copy your backups into themselves." (or "is inside your backup
     folder"). **Change save folder…** is the one guided fix (a button); **Choose another backup folder…**
     is a link.
   - *Save folder path error (G7).* "Can't find this game's save folder. Its path doesn't work on this PC."
     with **Change save folder…**
   - *Can't check right now (G8).* The `Error_LayoutUnknown` text with **Check again**.
   - *Leftover folder (RST-10, RST-12).* A warning InfoBar in the detail pane of the game concerned, never a
     startup dialog, so a player who chose "stop asking" is not asked again at every start. Texts in
     section 9. Button: **Open folder**.
   - *A failed backup of a bulk run, or a restore that stopped or failed:* an error InfoBar with the reason,
     until the next backup of that game.
3. **Facts** as a label grid: Save folder (path, ellipsis, tooltip, inline **Open** link) · Save data (size,
   file count) · Last changed · Note, computed and only when there is one (G13): "This folder is unusually
   large — make sure it's the right one", or the paths that could not be read, at most five, then "and ‹n›
   more" (G9). Unreadable paths win over the size note.
4. **Backups**, "newest first": a card with one 56 px row per backup. Line 1 age ("14 days ago"), line 2
   date, time, size, and a note when there is one: "your saves from before the restore" (for the session
   only, D-06), or "Dated in the future, so it is listed last. The clock was probably wrong."
   Right: **Restore…** (standard button with restore icon) and a delete icon button (t2). The newest 50 are
   shown; "Show older backups (‹n› more)" adds 50.
   No backups: a dashed box with one sentence saying why and what happens next, in body text (14, t2). By
   case:
   - Game with save data, not blocked: "No backups yet. The first one is made when you back up ‹game›."
   - Blocked by an overlap: "No backups yet. The first one can run once the folders no longer overlap."
   - No save data yet: "No backups yet. The first one can be made once ‹game› has save data."
   - Drive missing: "No backups to show while the backup drive is disconnected. Connect it to see them."

Multi-select: stacked monograms (the first three), "‹3› games selected", the hint "Ctrl+click or
Shift+click in the list to change the selection", **Back up selected** and **Restore newest backups…** (both
standard), a card listing each game with state and size, and one caption: "About ‹645 MB› to back up.
Restore asks about each game first; ‹game› has no backup yet."

## 7. Status bar and Settings

Left: drive icon, "Backups: ‹folder› · ‹1.1 TB› free" (full path as tooltip; a missing drive turns icon and
"Drive not connected" red; before the first backup "Backups: not chosen yet · the first backup asks for a
folder"). Then "Games list: ‹file›" (full path as tooltip). Then, only when something just failed, a short
status text.
Right: **Settings** (gear and label, transparent button) opening a menu:

- caption "Backups go to ‹folder›" · **Change backup folder…**
- Refresh · Open games list in editor · Reopen last games list (names the file) · Open log folder
- caption "Theme" · Follow Windows (default) · Light · Dark, one check mark (the choice is not saved)
- About SavegameBunker

## 8. Keyboard and per-game actions

- **Ctrl+B** backs up the selected game(s). **Ctrl+R** restores the newest backup of the selected game and
  always asks first (section 9). Neither acts on a game the search hides; a selected game in a folded group
  is still the target, because the detail pane shows it.
- Right-click on a game selects it first, then opens the menu for that game: Back up (Ctrl+B) ·
  Back up anyway (G3) · Restore newest backup… (Ctrl+R) · Open save folder · Change save folder… · Remove
  from list…. **Shift+F10** or the Menu key opens the same menu for the focused game. Every entry binds its
  command with the game the menu opened from as `CommandParameter`.
- Tab order: search, list, detail (Back up, ⋯, Open, each backup's Restore and delete), Add game, Find games,
  Settings. Enter activates the focused button.
- **While a dialog is open (O-01, owner rule, 2026-12-17)** no shortcut and no menu command of the window
  starts anything. The dialog is the only thing in play.
- Not designed: High Contrast and Alt access keys. Screen readers get names and can select a game; no more
  was done for them.

## 9. Dialogs and messages

All dialogs are `ui:ContentDialog` over the dimmed window, with buttons drawn from the request. Rules:

- The title names the act and the game. The most important line comes first. A title wraps to at most two
  lines, then an ellipsis with the full text as tooltip.
- The accent button is the default (Enter). A dialog's own accent button is outside the window-level "single
  Primary" budget (sections 2 and 13). For **Restore, Delete and Remove the default is Cancel**; Delete is
  red.
- Dialog title is 20 / 28 Semibold and dialog body is 14 / 20 Regular; no other sizes.
- A dialog has the same gap of 24 on all four sides (owner, 2026-12-28), a border of 1 and round corners.
  Everything between title and buttons scrolls when the window has no room, so both stay in view. A list of
  games or entries shows about six rows and scrolls.
- **Button labels are a specific verb and noun** that says what the button does ("Restore backup", "Use this
  folder"). Bare "OK", "Save" and "Yes" do not appear. Allowed short labels: **Cancel**; **Close** only on a
  dialog where the button merely dismisses; and the row buttons **Restore…** and **Back up**, where the row
  or header already names the object. The second-copy Windows `MessageBox` "OK" is exempt.
- Refusals and failures carry a warning or error icon and are never green.
- Success is a brief, non-blocking snackbar at the bottom centre with at most one follow-up; never a dialog.

| Moment | Title | Must say | Buttons (default **bold**) |
|--------|-------|----------|-----------------|
| Confirm restore | Restore ‹game›? | See "The restore question" below | Restore backup · **Cancel** |
| Bulk restore | Restore ‹game›? ‹1› of ‹2› | Same per game; the next game named; games that can't be restored left out and named | Restore backup · Skip this game · **Cancel all** |
| Delete one backup | Delete the backup from ‹date›? | Size, game, folder; "It can't be undone"; what is not affected, or that this is the only backup | Delete backup (red) · **Cancel** |
| Delete refused | A restore of ‹game› is unfinished / Backups of ‹game› can't be deleted right now / The backup of ‹game› wasn't deleted | Why, and the next step | **Close** |
| Remove from list | Remove ‹game› from the list? | "Nothing is deleted. The saves stay in ‹path› and the backups stay in ‹path›." | Remove from list · **Cancel** |
| Recovery at start | A restore was interrupted | What happened and when; what is safe; the choices as command cards (see below) | Open folder · **Not now** |
| Close while running | see below | What is running; what is kept | Cancel and close · **Keep waiting** |
| Close in final restore step | SavegameBunker can't close yet | Why, in one sentence | **Keep waiting** |
| First backup | Where should backups go? | What the folder is for; a second drive is the better place; the folder with drive type and free space; Browse… | **Use this folder** · Cancel |
| Change backup folder | Copy your backups to the new folder? | New and current folder with counts, size, free space; where old backups stay if declined | **Copy backups** · Start empty · Cancel |
| Copying backups | Copying backups to ‹folder› | Progress, counts, speed, time left; cancelling removes nothing | Cancel |
| Add a game | Add a game | Name with suggestions (section 10); Save folder with Browse… and a live check; "Look up the save location on PCGamingWiki" | **Add game** (off while invalid) · Cancel |
| Change save folder | Change save folder for ‹game› | Current folder; new folder with Browse… and the same live check; PCGamingWiki link | **Use this folder** (off while invalid) · Cancel |
| Find games: scanning | Looking for games on this PC | "‹n› of ‹m› known games checked · ‹k› found so far", current game | Cancel |
| Find games: results | Find games on this PC | section 10 | **Add ‹n› games** · Cancel |
| Find games: nothing | No new games found | How many were checked; the honest reason | Add a game manually… · **Close** |
| Find games: picks refused | Added ‹n› games / Nothing was added | Which picks were already in the list, which were not added and why | **Close** |
| Startup reminder | ‹n› games need a backup | Which games, size, free space | **Back up ‹n› games** · Not now |
| Damaged games list | Some games couldn't be loaded | Which entries (line and reason), how many loaded, that the file was left as it is | Open games list · **Continue with ‹n› games** |
| Games list changed outside | The games list was changed outside SavegameBunker | See "Save refusals" | Open games list · **Close** |
| Games list has damaged entries | The games list can't be changed right now | See "Save refusals" | **Open games list** · Close |
| Other save refusals | The games list wasn't changed / Backup folder not changed | What stopped it; nothing was changed | **Close** |
| Failure with a fix | ‹game› can't be backed up | What failed, the fix in plain words | **‹fix›** · Close |
| Unexpected error | Something went wrong | What kind of step failed, that the app keeps running, that the player should check the last thing they did, that the log has details | Open log folder (stays open) · **Close** |
| About | none (icon and name in the content; owner, 2026-12-28) | Icon left at 88 DIP; "Version · Built · © ArgusLoom"; one sentence; under a thin line the links User guide (accent), Open log folder and Copy version (t2) | **Close** |
| Second copy | SavegameBunker (plain Windows `MessageBox`) | "SavegameBunker is already running with the games list ‹path›." | OK |

**Literal copy for closing.** Title "Stop the backup and close?"; the rows below replace title or body, the
buttons stay the same.

| What runs | Body |
|-----------|------|
| One game backing up | "‹game› is being backed up. Closing now cancels this backup." |
| Bulk backup | "‹game› is being backed up (‹2› of ‹3›). Closing now cancels this backup; the one already finished is kept." (plural "the ones already finished are kept") |
| Restore, before the final step | Title "Stop the restore and close?". "Restoring ‹game› from ‹date› is under way. Closing now cancels it; your current saves stay as they are." For several games it adds "and the games already restored stay restored." |
| Backup-folder copy | Title "Stop copying and close?". "Your backups are being copied to ‹new›. Closing now cancels the copy; nothing is removed from ‹old›." |

*Close during the final step of a restore.* Information icon, title "SavegameBunker can't close yet". Body:
"It is putting the restored saves of ‹game› in place. This takes a few seconds; closing now could leave the
folder half-written." One button, the default: **Keep waiting**. There is no other way out of the final
step. While a recovery checks or finishes an interrupted restore the body reads "It is finishing an
interrupted restore. This takes a few seconds; closing now could leave the folder half-written."

*Closing while a question is open (PA-23).* It cancels a restore question or a recovery question, writes
nothing and closes; for a recovery question that is the same as **Not now**. **Cancel and close** waits
without a limit in the final step of a restore and at most 10 seconds otherwise. A background check or a
scan never holds the window.

*Change backup folder: copy offer.* A two-row label grid, then one sentence in body text (14 / 20, t2),
because it carries the consequence:

| Label | Value |
|-------|-------|
| New folder | ‹path› · ‹1.8 TB› free |
| Current folder | ‹path› · ‹14› backups of ‹5› games · ‹3.9 GB› |

"If you start empty, the old backups stay in ‹old›. You can still restore from them by switching back."
**Cancel** changes nothing: backups keep going to the current folder. **Start empty** switches to the new
folder without copying.

*When the copy is offered (G17; APP-08, BAK-15).* The app offers the copy whenever the new folder lacks at
least one archive of the old one, compared by game and file name, so a cancelled or incomplete copy can be
resumed by choosing the folder again. A same-named archive with other contents counts as present: it is
never overwritten and does not bring the offer back every time. Nothing is offered when the old folder is
gone or offline.

*Copying backups.* Progress line: "‹6› of ‹14› backups · ‹1.6› of ‹3.9 GB› · ‹120 MB/s› · about ‹20› s
left", a determinate bar, then: "If you cancel, nothing is removed from ‹old› and the backup folder stays as
it was." Button: **Cancel**.

*Some backups weren't copied (G12; APP-08).* The counts, each archive with its reason, and "The originals
are still in ‹old›." Buttons: Use new folder · **Keep current folder**.

**Recovery at start (G3).** The body reads "SavegameBunker closed while it was restoring ‹game› from the
‹date› backup. The restore started ‹date and time›." The two choices are not footer buttons. They are two
**command cards** inside the body, stacked, each a clickable, keyboard-focusable row (Tab reaches each, Enter
or Space activates) with a bold name and a one-line description:

- **Finish restore**: "Puts the ‹date› backup in place, as you asked." With the old folder kept: "Puts the
  ‹date› backup in place. Your old saves stay in a separate folder."
- **Put old saves back**: "Returns to the saves you had before the restore." It uses the old folder while it
  is complete, otherwise the verified safety archive (E1, D-01).

Neither card is the default and neither is pre-focused: the player has to choose, and Enter alone does
nothing destructive. Only the choices that are safe for the state found on disk are drawn, as the
[recovery state table](wiki/concepts/recovery-state-table.md) decides. The footer holds **Open folder**,
which opens the game's save folder (its parent when it does not exist, the journals folder when the journal
names no game folder, D-07), changes nothing and leaves the dialog open; and **Not now** (accent, default),
which closes without touching anything, so the dialog asks again at the next start. **Keep the folders and
stop asking** ("Leaves every folder where it is.") is a link below the cards, the least prominent choice.
The sentence "Your saves from before the restore are safe: they were backed up just before it started."
appears only when the safety archive was fully verified (RST-08). Recovery runs as a `Recovery` item of the
operation queue: every question is asked inside it, the other actions are off meanwhile, and its progress is
in the verdict band. After one dialog the next interrupted restore, if any, gets its own (section 12.5). A
folder that changed while the question was open is read again, and the dialog says so.

**The restore question.** In this order, each line only when it applies: "Restoring undoes everything you
played since ‹date› (‹elapsed›)." first when the current saves are newer; "Backup from ‹date› · ‹age› ·
‹size›."; "This replaces everything in ‹folder›." (or that the folder is a link and names the folder it
points to); that the backup is incomplete; that its list of files does not match its files; "Your current
saves are backed up first. If that fails, nothing changes." or, when there is nothing to protect, "There are
no current saves to back up first." (G4); in a bulk restore "Next: ‹game›."

**Restore and leftover texts.**

| Case | Text |
|------|------|
| Restored with a leftover (RST-12) | InfoBar: "‹game› was restored. A folder from this restore is still at ‹path›. It may hold saves that are in no backup, so check it before you delete it." · **Open folder** |
| Leftover found at startup (RST-10) | InfoBar: "A folder from an earlier restore of ‹game› is still at ‹path›. SavegameBunker left it as it is. It may hold saves that are in no backup, so check it before you delete it." · **Open folder** |
| Restore failure | Title: "‹game› couldn't be restored" |
| Restore that did not finish | "The restore of ‹game› didn't finish. SavegameBunker will ask what to do at the next start." |
| Restore stopped before any change | Title: "‹game› wasn't restored". Body: "Your current saves couldn't be backed up first, so nothing was changed. ‹reason›" |
| Restore cancelled with its journal left | Title: "The restore of ‹game› was cancelled" |
| `SavesChangedDuringRestore`, `JournalFolderUnavailable`, `ArchiveGameMismatch` and the other error codes | The `Error_*` text of `Strings.resx` |

The restore prompt does not say that a save folder with links loses them; no engine part reports links
(PA-11).

**Games list not loaded (G10; CAT-01, CAT-02).** Title "The games list couldn't be loaded". Body from
`Error_CatalogMalformed`, `Error_CatalogUnreadable` or `Error_CatalogFolderUnavailable`. Buttons: **Open
games list** (malformed only) · **Close**. The window then shows this message with Refresh in the centre, not
the first-run screen, and Add game and Find games stay off.

**Damaged games list.** After the damaged entries (line and reason): "The other ‹6› games loaded normally.
‹file› was left as it is, and SavegameBunker won't change it until the damaged entries are fixed." The app
writes nothing while entries are damaged. **Continue with ‹n› games** carries on with the games that did
load; **Open games list** opens the file in the editor and leaves the dialog open.

**Save refusals.** A change made in the app (add a game, change a save folder, remove a game, change the
backup folder) is written to the games list only when it is safe. When it is not, nothing is written, the
change is not applied, and a dialog says so.

- *Changed outside.* "‹file› was changed after SavegameBunker loaded it, so your change wasn't saved. The list
  has been reloaded with the new contents. Please ‹add Ember Hollow› again." (‹…› names the refused act.)
- *Damaged entries.* "‹file› has damaged entries (‹lines›). Saving from SavegameBunker would drop them, so
  nothing was changed. Fix them in the editor, then choose Refresh."

The safety copy `<games list>.bak` that the app writes before its first change in a session is silent: it
appears in no dialog.

**Overlap explanation (Add a game, Change save folder, blocked game).** A save folder and the backup folder
must not contain each other, because a backup would then copy the backups into themselves. The live check
under the Save folder field says in an error colour, with the error icon:

- "This folder contains your backup folder ‹folder›, so a backup would copy your backups into themselves.
  Choose the game's own save folder."
- "This folder is inside your backup folder ‹folder›, so a backup would copy your backups into themselves.
  Choose the game's own save folder."

While it shows, **Add game** or **Use this folder** stays off and nothing is saved. A found folder reads
"Folder found · ‹4› files, ‹3.3 MB›". A folder that another game uses, the top of a drive or share, and a
whole Windows folder are warned about in the warning colour and stay usable. A file, a missing or unreadable
folder and a `%name%` that is not a known variable are refused.

**Snackbars** (non-blocking, at most one follow-up, dismiss ×):

- "Backed up ‹game› · ‹640 MB› · just now" · **Show in folder**
- "Backed up ‹game›, but ‹3› files couldn't be read." (G9)
- "Already backed up · nothing in ‹game› changed since ‹date›" · **Back up anyway**
- A backup over a limit of the restore gets a second line, "This backup is too large for the app to restore
  (limit: ‹files› files, ‹folders› empty folders, ‹size›). You can unzip it by hand.", with **Show in folder**
  as the follow-up, also for an unchanged game.
- "Restored ‹game› from ‹date›. Your saves from before the restore are kept as the newest backup." ·
  **Show in folder**. When there was nothing to protect: "Restored ‹game› from ‹date›." (G4).
- A restore whose safety copy is over a limit of the restore gets the same second line as a backup, and
  **Show in folder** leads to that copy. A restore of several games ends its line with the line of a run,
  "Too large for the app to restore (limit: ...). You can unzip these backups by hand: ‹games›".
- "Copied ‹14 backups› to ‹new›. The originals are still in ‹old›." (G12)
- "The settings file couldn't be read, so default settings are used. The file was left as it is." ·
  **Open folder** (G11, APP-09)
- One sentence after adding, changing, removing or deleting, after a folder change, and when something could
  not be opened.

## 10. Known-games table (the bundled table)

- **Find games results:** every game found is ticked; most recently played first; "‹n› games with save data
  found"; **Select all / Select none**; a scrolling list (row: tick, monogram, name, "played … · size ·
  …\path"); "Already in your list ‹n›" (opens to "Not added again.", without names) and "Left out ‹n›" (with
  names and the reason: a shared save folder) as collapsed rows. No count of the table is written into this
  spec or into UI copy: the file is the number.
- **Add a game suggestions:** start after the first characters; at most 8 shown, with "‹n› of ‹m› matches ·
  keep typing to narrow it down"; ranking: found on this PC first, then prefix matches; leading articles and
  punctuation ignored; aliases match ("also known as …"); games already in the list greyed with "In your
  list"; the second line is the resolved path and whether the folder exists here. No match: one row that
  cannot be selected, "No known game matches. You can still add it by choosing its save folder."
- **Paths are always resolved** (`C:\Users\…`), never shown as `%LOCALAPPDATA%` templates. Long paths are cut
  at the front ("…\AppData\Local\…"), full path as tooltip.
- Names run to about 85 characters: ellipsis, full name as tooltip, everywhere.

## 11. Empty first run

Band hidden. Centre: the app icon (`empty-state-icon.png`, 256 DIP, no tile, section 2), title "Keep your
game saves safe" (20 / 28 Semibold, centred), the sentence "SavegameBunker looks for the games it knows on
this PC. You choose which ones to back up." (14 / 20, t2, wraps to two lines), **Find games on this PC**
(Primary), **Add a game manually…** (standard), and the hint "You can also drop a save folder onto this
window." (12 / 16, t2). Status bar: "Backups: not chosen yet · the first backup asks for a folder", or the
folder when the games list already names one.

## 12. Behaviour

Each one is a rule, not a suggestion.

### 12.1 Selection

- **At start:** the game selected when the app last closed (kept as window state, G1), if it is still in the
  list; otherwise the first game in "Needs you"; otherwise the first game in the list. With no games,
  nothing.
- **When a game changes group** the selection stays on that game and the list scrolls it into view. Selection
  never jumps to another game by itself.
- **After removing a game** the next game in the same group is selected, else the previous one.
- **Search** keeps the selection if the selected game still matches; otherwise nothing is selected and the
  detail pane shows its placeholder (section 5).
- Multi-select ends with a plain click or Esc; the detail pane returns to the clicked game.

### 12.2 When actions are available

| Action | Off when | What the player sees |
|--------|----------|----------------------|
| Back up (one game, Ctrl+B) | no save data · blocked · can't check · drive missing · something runs | Button greyed; tooltip says why |
| Back up ‹n› games (band) | nothing needs a backup · drive missing · something runs | Button hidden when nothing needs a backup; Cancel replaces it while running |
| Back up anyway (menu) | as Back up | As Back up |
| Restore… (Ctrl+R) | the game has no backup · drive missing · something runs · an interrupted restore of this game is still open (R-01) | Greyed; the backups card explains when it is empty; for an open interrupted restore the tooltip reads "A restore of this game didn't finish. SavegameBunker will ask what to do at the next start; until then it can't be restored." **Back up stays on** for that game, because it does not change the saves |
| Delete a backup | drive missing · something runs | Greyed; tooltip says why. A restore of the game that is, or may be, unfinished refuses in a dialog |
| Change save folder · Remove from list | something runs | Greyed |
| Add game · Find games | something runs | Greyed; tooltip says why |
| Settings menu | never | The entries that start work are greyed while something runs |

"Something runs" means any backup, restore, scan, delete or backup-folder copy. Selection, search and
scrolling stay available while something runs.

### 12.3 Times and numbers

- **Relative time:** under 1 minute "just now"; under 1 hour "‹n› minutes ago"; today "‹n› hours ago"; the day
  before "yesterday"; under 7 days "‹n› days ago"; under 5 weeks "‹n› weeks ago"; under 12 months
  "‹n› months ago"; after that "over a year ago". Singular forms where n is 1. A time ahead of the clock is
  shown as a date.
- **Absolute date** appears only next to a relative one (backups list, restore question): the month as a short
  name and the time, in the order of the user's short date ("25 Nov 2026, 21:14").
- Relative times refresh once a minute while the window is open.
- **Sizes:** KB, MB, GB, TB (steps of 1024) with one decimal below 10 ("4.7 MB"), none above ("640 MB"); a
  folder that is not empty shows at least "0.1 KB". **Counts** use the culture's thousands separator.

### 12.4 Rows after a bulk run

- **Backed up or already up to date:** the game moves to "Backed up" with "just now" or its unchanged time.
- **Failed:** the game keeps its state and stays in "Needs you"; the detail pane shows an error InfoBar with
  the reason and the fix until the next backup of that game. The band's run result names the failed games.
- **Blocked:** shows Attention as usual (section 3).
- **Cancelled:** games not yet done keep their previous state; the one that was running keeps it too (a
  cancelled backup leaves nothing behind).
- The run result stays in the verdict band until dismissed or until the next action starts.

### 12.5 Start-up order

The window is shown first. Then, one at a time, each waiting for the previous one to close:

1. Recovery after a crash (one dialog per interrupted restore).
2. Damaged games list report, or "The games list couldn't be loaded" when nothing could be loaded (G10).
3. Startup reminder for games with changes not backed up. Not shown when 1 or 2 appeared, and at most once per
   launch (BHV-UI-024, G1).

Leftover folders of a restore are never a startup dialog: they show as an InfoBar in the detail pane of the
game concerned (section 6).

### 12.6 Snackbars

Shown for 6 seconds; the timer pauses while the pointer is over it or it has keyboard focus. A new one
replaces the old one. Dismiss with × or Esc.

### 12.7 Icons

Fluent System Icons as shipped with WPF-UI (`ui:SymbolIcon`).

| Use | Symbol |
|-----|--------|
| Back up · running | `ArrowUpload24` |
| Restore | `ArrowCounterclockwise24` |
| Delete backup | `Delete24` |
| More (⋯) | `MoreHorizontal24` |
| Search · Find games | `Search24` |
| Add game | `Add24` |
| Open / change save folder | `FolderOpen24` · `FolderArrowRight24` |
| Remove from list | `SubtractCircle24` |
| Settings · Refresh · Open games list · Reopen · About | `Settings24` · `ArrowClockwise24` · `Document24` · `History24` · `Info24` |
| Backup drive · missing | `HardDrive20` · `PlugDisconnected24` |
| Verdict: needs a backup or blocked · all backed up | `ShieldError24` · `ShieldCheckmark24` |
| Status: changed · never · incomplete · no saves · can't check · blocked · checking or waiting | `RecordStop24` · `Warning24` · `CircleHalfFill24` · `SubtractCircle24` · `QuestionCircle24` · `Prohibited24` · `Clock24` |
| Success · info · warning · error | `CheckmarkCircle24` · `Info24` · `Warning24` · `ErrorCircle24` |

### 12.8 Tooltips

Every icon-only button has a tooltip and a matching name for screen readers:

- ⋯ on a game: "More actions for ‹game›"
- delete icon on a backup: "Delete the backup from ‹date›"
- group chevron: "Collapse ‹group›" / "Expand ‹group›"
- Back up: "Back up this game (Ctrl+B)"; Restore…: "Restore this backup", the newest adds
  "(Ctrl+R restores the newest)"
- A disabled button's tooltip says why it is disabled ("Connect the backup drive first.").
- Truncated names and paths show the full text as tooltip.

### 12.9 Per-game notes

**The note the player typed is cut from version 2.0 (owner, 2026-12-12, G13).** It would be a new catalog
field with no requirement; **Add a game** and **Change save folder** have no Note field. The notes of the
detail pane are computed from the save folder (section 6).

## 13. WPF-UI 4.x mapping

| Element | Control |
|---------|---------|
| Window | `ui:FluentWindow`, `WindowBackdropType=Mica`, `ExtendsContentIntoTitleBar`; `ui:TitleBar` with app name, version and the app icon |
| Verdict icon | `Border` (radius 10) with `ui:SymbolIcon` |
| Primary action | `ui:Button Appearance=Primary` (only one per window) |
| Other buttons | `ui:Button Appearance=Secondary`; links and Settings `Appearance=Transparent` |
| Progress | `ProgressBar` (indeterminate while checking) |
| Search | `ui:TextBox` with a search icon |
| List | `ui:ListView` with grouping and `GroupStyle`; `GridSplitter` beside it |
| Blocked and failure notices | `ui:InfoBar` |
| Backups | `ItemsControl` inside a `ui:Card` |
| Menus | `ContextMenu` (row and ⋯ share one; Settings) |
| Dialogs | `ui:ContentDialog` |
| Messages | the app's own `SnackbarView`, timed on the injected clock |
| Add-game suggestions | the app's own `KnownGameNameBox` (text box, popup, two-line rows) |

A style for a library control needs `BasedOn` the library style, or the control has no template.

## 14. Open items

None. What was open at design time is settled; what was not built is named in section 8.

## 15. Design pictures

Ten pictures of the **design**, drawn before the window was built (2026-12-10). **They are not screenshots of
the app**, and the games, paths and sizes in them are invented. They show the arrangement, which the text
alone does not. Where a picture and the text disagree, the text wins. Known differences: the group headers,
section heading and band caption are drawn 13 and 15 px (section 2); the band says "games have play that
isn't backed up" (now "need a backup"); the title-bar glyph and first-run tile are placeholders for the app
icon; a typed note is drawn under the facts (cut, section 12.9); the bulk run shows a "This run" group and a
percent in the detail pane (neither exists); the blocked InfoBar, the restore and recovery questions and the
Find games reasons have other words or layout than sections 6, 9 and 10.

| Shows | Picture |
|-------|---------|
| The window, one game selected | [ui-spec/normal.png](ui-spec/normal.png) |
| Several games selected | [ui-spec/multi-select.png](ui-spec/multi-select.png) |
| A bulk run, dark theme | [ui-spec/bulk-run-dark.png](ui-spec/bulk-run-dark.png) |
| A blocked game | [ui-spec/blocked-game.png](ui-spec/blocked-game.png) |
| First run | [ui-spec/first-run.png](ui-spec/first-run.png) |
| Dropping a folder | [ui-spec/drop-folder.png](ui-spec/drop-folder.png) |
| The restore question | [ui-spec/restore-question.png](ui-spec/restore-question.png) |
| The recovery question | [ui-spec/recovery-question.png](ui-spec/recovery-question.png) |
| Add a game with suggestions | [ui-spec/add-game-suggestions.png](ui-spec/add-game-suggestions.png) |
| Find games results | [ui-spec/find-games.png](ui-spec/find-games.png) |

## 16. Texts still marked as draft

Every text in the window is the accepted one, except these, which no decision has confirmed. All are in
`Strings.resx`. Its comments still say "draft" on many other keys; those were accepted on 2026-12-28.

| Key | Where |
|-----|-------|
| `Result_TooLarge`, `Bulk_TooLarge` | The "too large to restore" warning of a backup or a restore, for one game and for several (sections 4 and 9) |
| `Restore_Result_Incomplete` | Second line of the result after a restore of an incomplete backup (section 9) |
| `SaveFolder_Shared`, `SaveFolder_DriveRoot` | Two warnings under a save folder (section 9) |
| `Restore_Prompt_ReplacesLink` | The restore question, when the save folder is a link |
| `FolderChoice_Body` | "Where should backups go?" |
