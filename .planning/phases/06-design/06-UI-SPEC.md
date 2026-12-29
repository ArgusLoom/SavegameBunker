# UI spec: SavegameBunker v2 main window (DSGN-02/03)

**Status: approved by the owner, 2026-12-10.** Verified by the UI checker (7/7 dimensions) after two
revision rounds; later changes go through the owner. Amended the same day to follow the Phase 3
catalog-writer decisions (`03-CONTEXT.md` D-01 to D-07): damaged-list wording, the two save
refusals in §9, and known-games numbers taken from the table rather than written in (§10).
Amended 2026-12-16 in Phase 7 plan 07-01 with the owner-approved follow-ups of
`05-restore/05-DECISION-INPUTS.md` sections E, F and G (owner, 2026-12-12), and on 2026-12-17 with two
rules from the Phase 7 plan review: **R-01** (while an interrupted restore stays open for a game, only
Restore is disabled for that game; Back up stays enabled, because it does not change the saves) and
**O-01** (while a dialog is open, no shortcut and no menu command of the window starts anything). Texts
that no decision worded are drafts, listed in §16 for the owner to confirm at acceptance.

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
| snack | #DCDAF4 | #403C5E | Snackbar, with a border in accent (owner, 2026-12-28) |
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
`src/SavegameBunker.App` and the same artwork as in v1:

| File | Size | Use |
|------|------|-----|
| `app.ico` | multi-size | `ApplicationIcon`: the .exe, taskbar, Alt+Tab, Explorer |
| `titlebar-icon.png` | 32 × 32 px | `ui:TitleBar` icon, 16 DIP, as a pack resource (`ui:ImageIcon`); a .png because `ImageSource`'s type converter handles .ico unreliably |
| `empty-state-icon.png` | 256 × 256 px (owner, 2026-12-17; v1 has 128) | First run (§11) at 256 DIP, 1:1 at 100 % scaling, smaller only when the window is too low for it (owner, 2026-12-17); About (§9) at 88 DIP, as in v1's About window; drawn with `BitmapScalingMode=HighQuality` |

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
| Partial | ◐ Last backup incomplete (warn) | Last backup was incomplete · n files couldn't be read (a v1 archive has no number: "Last backup was incomplete", G16) | Needs you | No |
| Not fully checked | Not fully checked (warn) | Not fully checked · last backup 2 days ago | Needs you | No |
| Never | ⚠ Never backed up (warn) | Never backed up | Needs you | No |
| No saves | ◌ No saves yet (mute) | No save data yet · the save folder doesn't exist yet | No save data yet | Left out |
| Unknown | ? Last 2 days ago (mute) | Can't check right now · last backup 2 days ago | Can't check right now | No, shown separately |
| Attention | ⛔ Blocked (bad) | Needs attention + InfoBar with the reason and the fix | Needs you (first) | No, shown separately |

Transient states while something runs: **Checking…** (clock, accent), **n %** with a 40 px bar,
**Waiting**, **Restoring**, and after a bulk run **No changes** for a game whose content was
unchanged.

Rules:
- Sorting: "Needs you" by urgency (attention, can't check, incomplete, changed, never), then A–Z.
  Other groups A–Z. "Not fully checked" sorts with "changed" (a draft of Phase 7, §16).
- After a restore the game reads **Backed up · restored the 25 Nov backup just now**, never
  "Changed" (D-04). The safety copy taken before the restore becomes the newest backup and says so.
- **Not fully checked (G6, BAK-09).** The status check could not read part of the save folder, or no
  v2 archive has a readable manifest to compare with. The text does not blame the save folder.
- **Save folder path error (G7).** A save folder template that does not expand shows **Attention**
  (⛔ Blocked), never "No saves yet". The detail pane carries the InfoBar of §6. The App reads
  `Save.State` before the verdict, because the verdict is "no save data" in that case too.
- **Layout unknown (G8).** A game whose overlap check could not finish sits in the group **Can't check
  right now**, with Back up and Restore disabled; the InfoBar of §6 explains. G7 wins when the template
  itself does not expand.
- The word "verified" appears nowhere.
- **Decided (OD16, owner, 2026-12-10): the status word is "backed up".** It is used in the
  verdict ("All 5 games are backed up"), the counts ("2 of 5 games backed up") and every state
  above. "Protected" is not used anywhere: it would imply resilience against disk failure that the
  app does not promise (brief §5). It is a fixed word, not a setting.

## 4. Verdict band

| Situation | Icon tile | Title | Caption | Buttons |
|-----------|-----------|-------|---------|---------|
| Some need a backup | shield ! (warn) | "3 games need a backup" | "2 of 5 games backed up · Starfall Drift has no save data yet" | **Back up 3 games** (Primary) |
| A game is blocked | shield ! (bad) | "Lantern Road is blocked, and 2 games need a backup" | "… · 1 needs attention · …" | **Back up 2 games** |
| All backed up | shield ✓ (ok) | "All 5 games are backed up" | names what is left out | — |
| Drive missing | drive crossed (mute) | "Can't check your games right now" | "Backup drive E: isn't connected. Connect it, or choose another backup folder." | Choose backup folder… · **Check again** |
| One game running | upload (accent) | "Backing up Iron Meridian: Siege Edition" | "Checking what changed…" then "64 % · 412 of 640 MB · 38 MB/s · about 6 s left" | Cancel |
| Bulk running | upload (accent) | "Backing up 2 of 3 · Iron Meridian: Siege Edition" | MB, MB/s, time left; bar shows overall bytes | Cancel |
| Bulk finished | shield ✓ | "All 5 games are backed up" | "This run: 2 backed up · 1 already up to date · 0 blocked · 0 failed · 0 cancelled", and "· 1 incomplete" at the end when a game ended with a partial archive (G9) | Show in folder · × |
| Restoring | upload (accent) | "Restoring Iron Meridian: Siege Edition" | "62 % · putting back the backup from 25 Nov 2026 · 380 of 612 MB" | Cancel |

Unknown and Attention are always counted in words, never folded into the backed-up number.
The bar in "Checking what changed…" is indeterminate. While the files are read, the line shows the
bytes and the speed: "Checking what changed… · ‹412 MB› · ‹38 MB/s›" (Phase 7 draft, §16). The speed
appears once two progress reports at least one second apart exist.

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
   (Back up anyway, Open save folder, Change save folder…, Remove from list…). Disabled while something
   runs. **Back up anyway** (G3, BAK-07) writes a new archive even when nothing changed; the snackbar
   action of §9 stays.
2. **InfoBar** only for a game that needs a word, one sentence with the reason and the fix:
   - *Overlap (G2, APP-07).* The sentence names both paths: "‹game›'s save folder ‹path› contains your
     backup folder ‹path›, so a backup would copy your backups into themselves." (or "is inside your
     backup folder"). **Change save folder…** is the one guided fix (a button);
     **Choose another backup folder…** is a link.
   - *Save folder path error (G7).* "Can't find this game's save folder. Its path doesn't work on this
     PC." · **Change save folder…**
   - *Can't check right now (G8).* The `Error_LayoutUnknown` text · **Check again**.
   - *Leftover folder (RST-10, RST-12; owner, 2026-12-12).* An InfoBar with Severity=Warning in the
     detail pane of the game concerned, never a startup dialog, so a player who chose "stop asking" is
     not asked again at every start. Texts in §9. Button: **Open folder**.
3. **Facts** as a label grid: Save folder (path, ellipsis, tooltip, inline **Open** link) · Save data
   (size, file count, last changed) · Notes, computed and only when there is one (G13): "unusually
   large", and the paths that could not be read, at most five, then "and ‹n› more" (G9). There is no
   note the player types: it is cut from v2.0 and sits in the wishlist (G13).
4. **Backups**, "newest first": a card with one 56 px row per backup. Line 1 age ("14 days ago"),
   line 2 date, time, size, and a note when there is one ("your saves from before the restore").
   The note "your saves from before the restore" lasts for the session only (D-06).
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
  Back up (Ctrl+B) · Back up anyway (G3) · Restore newest backup… (Ctrl+R) · Open save folder ·
  Change save folder… · Remove from list…. **Shift+F10** or the Menu key opens the same menu for the selected game.
  Every menu binds its commands with the game it opened from as `CommandParameter`.
- Tab order: search → list → detail (Back up, ⋯, Open, each backup's Restore and delete) →
  Add game, Find games → Settings. Enter activates the focused button.
- **While a dialog is open (O-01, owner rule, 2026-12-17)** no shortcut and no menu command of the
  window starts anything: Ctrl+B, Ctrl+R and every item of the row menu, the ⋯ menu and the Settings
  menu do nothing, as the dimmed window already says. The dialog is the only thing in play.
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
| Startup reminder | n games need a backup | Which games, size, free space | **Back up n games** · Not now |
| Damaged games list | Some games couldn't be loaded | Which entries (line and reason), how many loaded, that the file was left as it is and the app won't change it until the entries are fixed (literal copy below) | Open games list · **Continue with ‹n› games** |
| Games list changed outside | The games list was changed outside SavegameBunker | Literal copy below (Phase 3 D-01, D-02) | Open games list · **Close** |
| Games list has damaged entries | The games list can't be changed right now | Literal copy below (Phase 3 D-06) | **Open games list** · Close |
| Failure with a fix | ‹game› can't be backed up | What failed, the fix in plain words | **‹fix›** · Close |
| Unexpected error | Something went wrong | What stopped, that nothing was changed, that the log has details | Open log folder (opens log folder) · **Close** |
| About | SavegameBunker (icon and name in the content, no title row; owner, 2026-12-28) | App icon left (`empty-state-icon.png`, 88 DIP, §2) as in v1; line "Version · Built · © 2026"; one-sentence description; under a thin line the links User guide (accent), Open log folder and Copy version (`t2`) | **Close** |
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

*Closing while a question is open (PA-23).* Closing the window while a restore question or a recovery
question is open cancels that question, writes nothing and closes; for a recovery question that is the
same as **Not now**. While a `Recovery` item checks or finishes an interrupted restore (Running or
Finishing) the window can't be closed: the dialog above is shown. **Cancel and close** waits without a
limit in the final step of a restore and at most 10 seconds otherwise.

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

*When the copy is offered (G17; APP-08, BAK-15).* The app offers the copy whenever the new folder
lacks at least one archive of the old one, compared by game and file name, so a cancelled or incomplete
copy can be resumed by choosing the folder again. A same-named archive with other contents counts as
present: it is never overwritten and does not bring the offer back every time. Nothing is offered when
the old folder is gone. This replaces "or the new root already holds archives" of the roadmap.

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
  saves that were backed up just before the restore started, or restores the old folder while it is
  still complete (E1, D-01).

Neither card is the default button and neither is pre-focused: the player has to choose, and Enter
alone does nothing destructive. Only the choices that are safe for the state found on disk are
drawn (D2), as the recovery state table of `05-restore/05-01-PLAN.md` (rows R1 to R12, RJ, RT) decides.
The footer holds two buttons: **Open folder** (standard) opens the game's folder in
Explorer so the player can look first, changes nothing and leaves the dialog open; **Not now**
(primary, the default, Enter) closes the dialog without touching anything. Because nothing was
decided, the dialog asks again at the next start, once per interrupted restore. Choosing a card
starts the action with its progress in the verdict band (§4), then the next interrupted restore, if
any, gets its dialog (§12.5).

**Recovery rules (E1, F; owner, 2026-12-12).**
- **Put old saves back** uses the old folder while it is complete, otherwise the verified safety
  archive (E1, D-01).
- **Finish restore** reads, when the old folder is kept: "Puts the ‹date› backup in place. Your old
  saves stay in a separate folder." The kept-old-folder description replaces the one above in that
  state.
- The sentence "Your saves from before the restore are safe …" appears only when the safety archive
  was fully verified (RST-08, `PreviousSavesAreSafe`).
- **Keep the folders and stop asking** is a link below the command cards, the least prominent choice:
  "Leaves every folder where it is."
- **Open folder** opens the game's save folder; when that does not exist, its parent; when the journal
  names no game folder, the journals folder (D-07).
- Recovery runs as a `Recovery` item of the operation queue: every question is asked inside it, the
  other actions are disabled meanwhile, and its progress is in the verdict band (§4). While the item
  checks or finishes an interrupted restore, the game's Restore stays disabled (§12.2, R-01).

**Restore and leftover texts (F; owner, 2026-12-12).** ‹…› marks a value filled in at run time.

| Case | Text |
|------|------|
| Restored with a leftover (RST-12) | InfoBar: "‹game› was restored. A folder from this restore is still at ‹path›. It may hold saves that are in no backup, so check it before you delete it." · **Open folder** |
| Leftover found at startup (RST-10) | InfoBar: "A folder from an earlier restore of ‹game› is still at ‹path›. SavegameBunker left it as it is. It may hold saves that are in no backup, so check it before you delete it." · **Open folder** |
| Restore failure | Title: "‹game› couldn't be restored" |
| Restore failure with `RecoveryPending` | "The restore of ‹game› didn't finish. SavegameBunker will ask what to do at the next start." |
| `RestoreStopped` | Title: "‹game› wasn't restored". Body: "Your current saves couldn't be backed up first, so nothing was changed. ‹reason›" |
| `SavesChangedDuringRestore` | "The saves of ‹game› changed during the restore, so your old saves were put back. Close the game, then try again." |
| `JournalFolderUnavailable` | "SavegameBunker couldn't check ‹path› for interrupted restores, so it didn't start this one. Nothing was changed." |
| `ArchiveGameMismatch` | "This backup belongs to another game, so it wasn't restored. Nothing was changed." |

The text "This folder contains links. Restoring removes them, but not the files they point to." is left
out of the restore prompt: it needs a note from the Core walker that no phase adds (PA-11).

**Restore without a safety copy (G4).** When there was nothing to protect, the confirm dialog says
"There are no current saves to back up first." instead of "Your current saves are backed up first.",
and the snackbar reads "Restored ‹game› from ‹date›."

**Games list not loaded (G10; CAT-01, CAT-02).** Title "The games list couldn't be loaded". Body from
`Error_CatalogMalformed`, `Error_CatalogUnreadable` or `Error_CatalogFolderUnavailable`. Buttons:
**Open games list** (malformed only) · **Close**. The window then shows this message with Refresh in
the centre, not the first-run screen, and Add game and Find games stay disabled.

**Some backups weren't copied (G12; APP-08).** After a copy of the backup folder with problems, a
dialog titled "Some backups weren't copied" shows the counts, each archive with its reason, and "The
originals are still in ‹old›." Buttons: Use new folder · **Keep current folder**.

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
saved. The blocked game's InfoBar (§6) names both paths ("‹game›'s save folder ‹path› contains your
backup folder ‹path›, so a backup would copy your backups into themselves.", or "is inside") and
offers one guided fix, **Change save folder…** (for the game's own folder); **Choose another backup
folder…** (to move the backups out of the way) is a link (G2).

Snackbars (non-blocking, one follow-up, dismiss ×):
- "Backed up ‹game› · 640 MB · just now" · **Show in folder**
- "Backed up ‹game›, but ‹3› files couldn't be read." (G9)
- "Already backed up · nothing in ‹game› changed since ‹date›" · **Back up anyway**
- "Restored ‹game› from ‹date›. Your saves from before the restore are kept as the newest backup."
  · **Show in folder**. When there was nothing to protect: "Restored ‹game› from ‹date›." (G4).
- "Copied ‹14› backups to ‹new›. The originals are still in ‹old›." (G12)
- "The settings file couldn't be read, so default settings are used. The file was left as it is." ·
  **Open folder** (G11, APP-09)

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
- **Phase 8, not applied in Phase 7 (G14, PA-06):** the Find games results show when each game was
  last played, and the scanning dialog reports progress; both need `ScanHit` and `ScanAsync` to deliver
  the time and the report, and go with the Find games dialog. The reason "needs administrator rights"
  is dropped there: the scanner has no such rule.

## 11. Empty first run

Band hidden. Centre: the app icon (`empty-state-icon.png`, 256 DIP, no tile, §2), "Keep your game saves safe", one sentence, **Find games on this PC**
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
- **At start:** the game selected when the app last closed (kept as window state, G1), if it is still in the list; otherwise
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
| Back up anyway (row menu, ⋯ menu) | as Back up | As Back up |
| Restore… (Ctrl+R) | the game has no backup · drive missing · something runs · an interrupted restore of this game is still open (R-01) | Greyed; the backups list explains when it is empty; for an open interrupted restore the tooltip gives the reason (§16). **Back up stays enabled** for that game, because it does not change the saves |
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
2. Damaged games list report, or the message "The games list couldn't be loaded" when nothing could be
   loaded (G10).
3. Startup reminder for games with changes not backed up. Not shown when 1 or 2 appeared, and at most
   once per launch, as v1 did (BHV-UI-024, G1).

Leftover folders of a restore (RST-10, RST-12) are never a startup dialog: they show as an InfoBar in the
detail pane of the game concerned (§6), so this list keeps its three entries.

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

### 12.9 Per-game notes
**Decided (owner, 2026-12-12, G13): the note the player typed is cut from v2.0.** It would be a new
catalog field with no requirement, and sits in the wishlist; **Add a game** and **Change save folder**
have no Note field. The notes the detail pane shows are computed from the save folder (§6): "unusually
large" and the paths that could not be read (FI-027, BHV-UI-016, BHV-UI-058).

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

- **Settled, no longer open:** the detail line for Partial takes its number from the newest partial
  archive's manifest, and a v1 partial archive has none (G16, §3). "Open folder" in the recovery dialog
  is the save folder, else its parent, else the journals folder (D-07, §9), and the cards the on-disk
  state allows are decided by the recovery state table of `05-restore/05-01-PLAN.md` (§9).
- **Not drawn yet:** focus visuals for keyboard navigation; German strings (layout checked for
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
| | error · partial | explicit | The cards come from the recovery state table of `05-restore/05-01-PLAN.md`; Open folder is the save folder, else its parent, else the journals folder (D-07, §9). |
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

## 16. Phase 7 drafts, owner to confirm at acceptance

**Confirmed by the owner on 2026-12-28, all groups, without a change (07-UAT.md 7.3).** This covers the older tables only, not the tables of Phase 9 at the end of this section.

Texts and small rules that no decision worded, written in Phase 7 so the surfaces can be built (PA-22).
They are drafts: the owner confirms or rewords them at acceptance. ‹…› marks a value filled in at run
time. A later plan that needs a text neither this spec nor this section words writes a draft and lists
it in its SUMMARY, and plan 07-13 adds it here.

| Where | Draft |
|-------|-------|
| Disabled entry of a Phase 8 surface (PA-01) | Retired 2026-12-23 (plan 08-16): every Phase 8 surface is built, and the text "Not available yet" is gone from the app |
| Unreadable restore journal | "The record of an interrupted restore can't be read, so SavegameBunker can't tell which game it belongs to. Nothing was changed." |
| Journals folder can't be listed | "SavegameBunker couldn't check ‹path› for interrupted restores. Nothing was changed." |
| Backup folder missing on a connected drive (PA-14), caption | "The backup folder ‹path› isn't there. A backup creates it, or choose another backup folder." |
| After a folder change without a copy | "Backups now go to ‹new›." |
| After a folder change, copy declined | "Backups now go to ‹new›. Your earlier backups are still in ‹old›; switch back to restore from them." |
| After a folder change, old drive offline | "Backups now go to ‹new›. Earlier backups stay in ‹old›, which isn't connected right now." |
| Closing while an interrupted restore is being finished (PA-23) | Title as in the final restore step ("SavegameBunker can't close yet"); body: "It is finishing an interrupted restore. This takes a few seconds; closing now could leave the folder half-written." |
| Tooltip of a Restore that is disabled because an interrupted restore of the game is open (R-01) | "A restore of this game didn't finish. SavegameBunker will ask what to do at the next start; until then it can't be restored." |
| Caption of the bulk restore for such a game (R-01) | "‹game› has an unfinished restore." |
| Running line while the files are read (PA-09) | "Checking what changed… · ‹bytes› · ‹MB/s›" over an indeterminate bar |
| Sort of "Not fully checked" (§3) | Sorts with "changed" inside "Needs you" |

### Drafts of plans 07-05 to 07-12 (added by plan 07-13)

Every row is a text of `Strings.resx` that neither this spec nor a decision worded. They are drafts (PA-22): the owner confirms or rewords them at acceptance. ‹0›, ‹1› mark a value filled in at run time. A row that is also in the table above is the same draft, kept with its plan.

**Plan 07-05**

| Key | Draft |
|-----|-------|
| `State_Unknown_List` | "Last ‹0›" |
| `State_Unknown_ListNoTime` | "Can't check" |
| `State_Current_Restored` | "Backed up · restored the ‹0› backup" |
| `State_NoSaves_Detail` | "No save data yet · the save folder doesn't exist yet" |
| `Note_UnusuallyLarge` | "This folder is unusually large — make sure it's the right one" |
| `Note_UnreadablePath` | "1 path could not be read and is not counted here or backed up: ‹0›" |
| `Note_UnreadablePaths` | "‹0› paths could not be read and are not counted here or backed up: ‹1›" |
| `Note_NamesAndMore` | "‹0›, and ‹1› more" |

**Plan 07-06**

| Key | Draft |
|-----|-------|
| `Band_Checking_Title` | "Checking your games…" |
| `Band_Running_CheckingBytes` | "Checking what changed… · ‹0›" |
| `Band_Running_CheckingRate` | "Checking what changed… · ‹0› · ‹1›" |
| `Progress_TimeLeftSeconds` | "about ‹0› s left" |
| `Progress_TimeLeftMinutes` | "about ‹0› min left" |
| `Progress_TimeLeftHours` | "about ‹0› h left" |
| `Band_Unknown_One` | "‹0› can't be checked right now" |
| `Band_Unknown_Many` | "‹0› games can't be checked right now" |
| `Band_NoSaves_Title` | "No game has save data yet" |
| `Band_AllBackedUp_One` | "Your game is backed up" |
| `Band_Cap_Counts` | "‹0› of ‹1› games backed up" |
| `Band_Cap_Counts_One` | "‹0› of 1 game backed up" |
| `Band_Cap_Attention_One` | "1 needs attention" |
| `Band_Cap_Attention_Many` | "‹0› need attention" |
| `Band_Cap_Unknown_One` | "1 can't be checked" |
| `Band_Cap_Unknown_Many` | "‹0› can't be checked" |
| `Band_Cap_NoSaves_One` | "‹0› has no save data yet" |
| `Band_Cap_NoSaves_Many` | "‹0› games have no save data yet" |
| `Band_Blocked_One` | "‹0› is blocked" |
| `Band_Blocked_Many` | "‹0› games are blocked" |
| `Band_AndNeed_One` | ", and 1 game needs a backup" |
| `Band_AndNeed_Many` | ", and ‹0› games need a backup" |
| `Band_Drive_Missing` | "The backup folder ‹0› isn't there. A backup creates it, or choose another backup folder." |
| `Detail_Empty` | "Select a game to see its backups and restore them." |
| `Detail_NoBackups_Save` | "No backups yet. The first one is made when you back up ‹0›." |
| `Detail_NoBackups_Blocked` | "No backups yet. The first one can run once the folders no longer overlap." |
| `Detail_NoBackups_NoSaves` | "No backups yet. The first one can be made once ‹0› has save data." |
| `Detail_NoBackups_Drive` | "No backups to show while the backup drive is disconnected. Connect it to see them." |
| `Detail_Multi_Title` | "‹0› games selected" |
| `Detail_Multi_Caption` | "About ‹0› to back up. Restore asks about each game first." |
| `Detail_Multi_CaptionOne` | "About ‹0› to back up. Restore asks about each game first; ‹1› has no backup yet." |
| `Detail_Multi_CaptionMany` | "About ‹0› to back up. Restore asks about each game first; ‹1› games have no backup yet." |
| `Reason_Checking` | "Still checking this game." |
| `Reason_NoSaves` | "There's no save data to back up yet." |
| `Reason_Blocked` | "This game is blocked. Fix what's blocking it first." |
| `Reason_CantCheck` | "This game can't be checked right now." |
| `Reason_DriveOffline` | "Connect the backup drive first." |
| `Reason_NoBackup` | "This game has no backup to restore." |
| `Row_Waiting` | "Waiting" |
| `Row_Restoring` | "Restoring" |
| `Row_NoChanges` | "No changes" |
| `Group_NeedsYou` | "Needs you" |
| `Group_CantCheck` | "Can't check right now" |
| `Group_NoSaveData` | "No save data yet" |
| `Group_BackedUp` | "Backed up" |
| `List_SearchPlaceholder` | "Search ‹0› games" |
| `StatusBar_Folder` | "Backups: ‹0›" |
| `StatusBar_FolderFree` | "Backups: ‹0› · ‹1› free" |
| `StatusBar_NotChosen` | "Backups: not chosen yet · the first backup asks for a folder" |
| `StatusBar_FolderOffline` | "Drive not connected" |
| `StatusBar_GamesList` | "Games list: ‹0›" |

**Plan 07-08**

| Key | Draft |
|-----|-------|
| `FolderChoice_Invalid` | "This isn't a folder path SavegameBunker can use." |
| `FolderChoice_CannotCheck` | "SavegameBunker couldn't check this folder." |
| `FolderChoice_OverlapInside` | "‹0› is the save folder of ‹1› or lies inside it, so a backup would copy your backups into themselves. Choose another folder." |
| `FolderChoice_OverlapContains` | "‹0› contains the save folder of ‹1›, so a backup would copy your backups into themselves. Choose another folder." |
| `Dialog_CatalogNotSaved_Title` | "The games list wasn't changed" |
| `Dialog_BackupFolderOverlap` | "The folder ‹0› overlaps the save folder of a game, so a backup would copy your backups into themselves. The backup folder wasn't changed. Choose another folder." |
| `CatalogDamagedLine_Unknown` | "line unknown" |
| `Result_Nothing_Missing` | "‹0› has no save folder yet, so there was nothing to back up." |
| `Result_Nothing_Empty` | "The save folder of ‹0› is empty, so there was nothing to back up." |
| `Bulk_Summary_Incomplete` | " · ‹0› incomplete" |
| `Bulk_Summary_Failed` | " · Failed: ‹0›" |
| `Band_Dismiss_Tooltip` | "Dismiss" |

**Plan 07-09**

| Key | Draft |
|-----|-------|
| `Restore_Prompt_Incomplete` | "This backup is incomplete: some files could not be read when it was made, so they will be missing after the restore." |
| `Restore_Stopped_ReasonPartial` | "Some of the current saves could not be read." |
| `Restore_Stopped_ReasonCancelled` | "The backup of the current saves was cancelled." |
| `Restore_Cancelled_Title` | "The restore of ‹0› was cancelled" |
| `Restore_Pending` | "The restore of ‹0› didn't finish. SavegameBunker will ask what to do at the next start." |
| `Reason_RestoreOpen` | "A restore of this game didn't finish. SavegameBunker will ask what to do at the next start; until then it can't be restored." |
| `Band_Cancel_FinalStep` | "This step takes a few seconds and can't be stopped." |
| `Restore_Bulk_Single` | "Restored ‹0›." |
| `Restore_Bulk_All` | "Restored all ‹0› games." |
| `Restore_Bulk_Partial` | "Restored ‹0› of ‹1› games." |
| `Restore_Bulk_Failed` | "Failed: ‹0›." |
| `Restore_Bulk_Skipped` | "Skipped: ‹0›." |
| `Restore_Bulk_NoBackup_One` | "‹0› has no backup to restore." |
| `Restore_Bulk_NoBackup_Many` | "‹0› games have no backup to restore." |
| `Restore_Bulk_Unavailable_One` | "‹0› can't be restored right now." |
| `Restore_Bulk_Unavailable_Many` | "‹0› games can't be restored right now." |
| `Restore_Bulk_Locked_One` | "‹0› has an unfinished restore." |
| `Restore_Bulk_Locked_Many` | "‹0› games have an unfinished restore." |
| `Band_BulkRestoring_Title` | "Restoring ‹0› of ‹1› · ‹2›" |
| `Band_Restoring_From` | "Putting back the backup from ‹0›" |
| `Close_BulkRestore_Body` | "Restoring ‹0› (‹1› of ‹2›) from ‹3› is under way. Closing now cancels it; your current saves stay as they are, and the games already restored stay restored." |
| `Close_Relocation_BodyNoFolders` | "Your backups are being copied to the new folder. Closing now cancels the copy; nothing is removed from the old one." |
| `Close_Final_BodyNoGame` | "It is putting the restored saves in place. This takes a few seconds; closing now could leave the folder half-written." |
| `Close_Recovery_Body` | "It is finishing an interrupted restore. This takes a few seconds; closing now could leave the folder half-written." |

**Plan 07-10**

| Key | Draft |
|-----|-------|
| `NotLoaded_Hint` | "Fix the problem, then choose Refresh. SavegameBunker has not changed the file." |
| `Damaged_Loaded_None` | "No other game could be loaded." |
| `Damaged_Reason_DuplicateId` | "its id is used by an earlier entry" |
| `Damaged_Reason_UnsafeId` | "its id isn't a valid folder name" |
| `Damaged_Reason_MissingId` | "the id is missing" |
| `Damaged_Reason_MissingDisplayName` | "the name is missing" |
| `Damaged_Continue_None` | "Continue with no games" |
| `Recovery_Changed` | "The folders changed while this was open. This is what SavegameBunker found now." |
| `Recovery_Unreadable_Body` | "The record of an interrupted restore can't be read, so SavegameBunker can't tell which game it belongs to. Nothing was changed." |
| `Recovery_ListFailed_Title` | "Interrupted restores couldn't be checked" |
| `Recovery_ListFailed_Body` | "SavegameBunker couldn't check ‹0› for interrupted restores. Nothing was changed." |
| `Recovery_Failed_Title` | "The interrupted restore of ‹0› couldn't be dealt with" |
| `Recovery_Failed_TitleNoGame` | "An interrupted restore couldn't be dealt with" |
| `Recovery_Failed_Next` | "SavegameBunker will ask again at the next start." |
| `Recovery_Unsettled_Title` | "Nothing was changed" |
| `Recovery_Unsettled_Body` | "The folders of ‹0› kept changing while SavegameBunker looked at them, so it left them alone. It will ask again at the next start." |
| `Band_Recovery_Title` | "Looking after an interrupted restore" |
| `Band_Recovery_Waiting` | "Waiting for your answer" |
| `Reminder_Body_One` | "This game changed since its last backup, or was never backed up." |
| `Reminder_Body_Many` | "These games changed since their last backup, or were never backed up." |
| `Reminder_Entry` | "‹0› · ‹1›" |
| `Reminder_Note` | "About ‹0›" |
| `Reminder_NoteFree` | "About ‹0› · ‹1› free on ‹2›" |
| `Reminder_NotNow` | "Not now" |

**Plan 07-11**

| Key | Draft |
|-----|-------|
| `Notice_Overlap_Contains` | "‹0›'s save folder ‹1› contains your backup folder ‹2›, so a backup would copy your backups into themselves." |
| `Notice_Overlap_Inside` | "‹0›'s save folder ‹1› is inside your backup folder ‹2›, so a backup would copy your backups into themselves." |
| `Notice_PathError` | "Can't find this game's save folder. Its path doesn't work on this PC." |
| `Notice_ChooseOtherBackupFolder` | "Choose another backup folder…" |
| `ChangeSave_Title` | "Change save folder for ‹0›" |
| `ChangeSave_Current` | "Current save folder" |
| `ChangeSave_New` | "New save folder" |
| `ChangeSave_PickTitle` | "Choose the save folder of ‹0›" |
| `SaveFolder_FoundOne` | "Folder found · 1 file, ‹0›" |
| `SaveFolder_FoundMany` | "Folder found · ‹0› files, ‹1›" |
| `SaveFolder_FoundEmpty` | "Folder found · no files in it yet" |
| `SaveFolder_Missing` | "This folder isn't there." |
| `SaveFolder_Unreadable` | "SavegameBunker can't read this folder." |
| `ChangeSave_Saved` | "Save folder of ‹0› changed." |
| `RootChange_Switched` | "Backups now go to ‹0›." |
| `RootChange_StartedEmpty` | "Backups now go to ‹0›. Your earlier backups are still in ‹1›; switch back to restore from them." |
| `RootChange_Offline` | "Backups now go to ‹0›. Earlier backups stay in ‹1›, which isn't connected right now." |
| `RootChange_Same` | "‹0› is already your backup folder." |
| `RootChange_Busy` | "SavegameBunker is busy. Choose the backup folder again when it has finished." |
| `RootChange_Refused_Title` | "Backup folder not changed" |
| `RootChange_Offer_Title` | "Copy your backups to the new folder?" |
| `RootChange_Offer_New` | "New folder" |
| `RootChange_Offer_Current` | "Current folder" |
| `RootChange_Offer_Copy` | "Copy backups" |
| `RootChange_Offer_Empty` | "Start empty" |
| `RootChange_Offer_Facts` | "‹0› of ‹1› · ‹2›" |
| `RootChange_Backups_One` | "1 backup" |
| `RootChange_Backups_Many` | "‹0› backups" |
| `RootChange_Games_One` | "1 game" |
| `RootChange_Games_Many` | "‹0› games" |
| `RootChange_Offer_Note` | "If you start empty, the old backups stay in ‹0›. You can still restore from them by switching back." |
| `RootChange_Offer_Unreadable` | "The backups of ‹0› couldn't be read, so they can't be copied." |
| `RootChange_Copying_Title` | "Copying backups to ‹0›" |
| `RootChange_Copying_Start` | "Getting ready to copy…" |
| `RootChange_Copying_Items` | "‹0› of ‹1› backups" |
| `RootChange_Copying_Note` | "If you cancel, nothing is removed from ‹0› and the backup folder stays as it was." |
| `RootChange_Copied` | "Copied ‹0› to ‹1›. The originals are still in ‹2›." |
| `RootChange_CopyCancelled` | "Copy cancelled. Backups still go to ‹0›; what was already copied stays in ‹1›." |
| `RootChange_Problems_Title` | "Some backups weren't copied" |
| `RootChange_Problems_Counts` | "‹0› copied, ‹1› not copied." |
| `RootChange_Problems_Note` | "The originals are still in ‹0›." |
| `RootChange_Problems_Use` | "Use new folder" |
| `RootChange_Problems_Keep` | "Keep current folder" |
| `RootChange_Problems_Kept` | "Backups still go to ‹0›." |
| `Menu_ChangeSaveFolder` | "Change save folder…" |
| `Menu_ChangeBackupFolder` | "Change backup folder…" |

**Plan 07-12**

| Key | Draft |
|-----|-------|
| `Reopen_NoOffer` | "No earlier games list is known." |
| `Reopen_SameList` | "That is the games list that is open now." |
| `Reopen_Gone` | "The file ‹0› is not there any more." |
| `About_Sentence` | "Copies your game saves to a folder you choose and puts them back when you ask. No account, nothing to install." |
| `Crash_Hint` | "The log has the details. If it happens again, include it when you report the problem." |
| `Settings_Unparsable` | "The settings file couldn't be read, so default settings are used. The file was left as it is." |
| `Settings_OpenFolder` | "Open folder" |
| `Menu_BackupsGoTo` | "Backups go to ‹0›" |

Not applied here: the "This folder contains links" text of the restore prompt (PA-11), and the scan hit
time and scan progress of Find games with the dropped administrator-rights reason (G14, §10), which go
with the Find games dialog in Phase 8.

### Plan 09-01 (Phase 9)

**Confirmed on 2026-12-29 (09-UAT.md B6.1), by the agent on the owner's delegation.** A line of the restore question, after the other lines,
for one game and for several (D-04). It shows only for a backup the engine marks as carrying a list of files that does not
match its files.

| Key | Text |
|-----|------|
| `Restore_Prompt_StaleManifest` | "The list of files in this backup does not match its files. This happens, for example, when version 1 of the app backs up saves that it restored from a version 2 backup. The list is ignored: the app can check each file for damage, but not whether files are missing or were replaced." |

### Plan 09-13 (Phase 9)

**Draft.** The owner asked for the warning on 2026-12-29 (09-UAT.md B6.4), not for these words.

| Key | Draft |
|-----|-------|
| `Result_TooLarge` | "This backup is too large for the app to restore (limit: ‹0› files, ‹1› empty folders, ‹2›). You can unzip it by hand." |
| `Bulk_TooLarge` | "Too large for the app to restore (limit: ‹1› files, ‹2› empty folders, ‹3›). You can unzip these backups by hand: ‹0›" |
