# Phase 6: v1 screenshot inventory and heuristic review (DSGN-01)

Captured 2026-12-09 from `v1.0.2` (Release build), Windows 11, **150 % display scale**, with the
demo catalog from `capture/setup.ps1`: six fictional games, each in a different state. Save
folders show as `S:\saves\<id>` because the demo folder was mapped to a drive letter so that no
real user path appears in a picture. Captured with `capture/tour.ps1`; see `capture/README.md`.

The demo states are:

| Game | State it shows |
|------|----------------|
| Ember Hollow | Backed up, saves older than the newest backup ("Up to date / 2 days ago") |
| Tidewatch | Changed since the last backup |
| Iron Meridian: Siege Edition | Changed, large (640 MB), two backups; used for busy, bulk and restore states |
| Lantern Road | Never backed up |
| Quiet Orchard | Backed up a few minutes ago |
| Starfall Drift | Save folder does not exist ("No saves yet") |

## Captured states

`dark-*` and `light-*` share a number when they show the same state. The light run skips the
states that write backups (12–23).

| # | File(s) | State | Feature inventory |
|---|---------|-------|-------------------|
| 01 | `dark-01`, `light-01` `-startup-reminder.png` | Startup reminder over the list: "3 games have changes not backed up yet — back up now?" | FI-025 |
| 02 | `dark-02`, `light-02` `-main-list.png` | Main window, all statuses, idle | FI-027–FI-029, FI-032, FI-033, FI-035 |
| 03 | `dark-03`, `light-03` `-restore-picker.png` | Restore picker, nothing selected | FI-003 |
| 04 | `dark-04`, `light-04` `-restore-picker-selected.png` | Restore picker, one backup selected | FI-003 |
| 05 | `dark-05`, `light-05` `-delete-backup-confirmation.png` | Delete-one-backup confirmation inside the picker | FI-004, FI-039 |
| 06 | `dark-06`, `light-06` `-games-ticked.png` | Two games ticked: "Back up (2)" and "Restore (2)" appear | FI-009–FI-011 |
| 07 | `dark-07`, `light-07` `-search-match.png` | Search filters the list | FI-012 |
| 08 | `dark-08`, `light-08` `-search-no-match.png` | Search with no match (empty state) | FI-034 |
| 09 | `dark-09`, `light-09` `-add-game.png` | Add Game dialog, empty | FI-013, FI-015 |
| 11 | `dark-11`, `light-11` `-about.png` | About window | FI-023, FI-024 |
| 12 | `dark-12-backup-no-saves.png` | Failure dialog: Back up on a game whose save folder is missing | FI-038 |
| 13–14 | `dark-13`, `dark-14` `-row-busy*.png` | One row backing up (640 MB) | FI-030, FI-035 |
| 15 | `dark-15-backup-success-message.png` | Success message after a single backup | FI-037 |
| 16 | `dark-16-after-refresh.png` | After Refresh, Iron Meridian changed again | FI-018 |
| 18 | `dark-18-bulk-progress.png` | "Back up all changed" running: bulk progress panel | FI-008, FI-031 |
| 19 | `dark-19-close-while-running.png` | Closing the window during the bulk run is refused | FI-036 |
| 20 | `dark-20-bulk-done.png` | Bulk run finished ("Backed up all 3 games.") | FI-008 |
| 21 | `dark-21-restore-confirmation.png` | Restore confirmation | FI-002, FI-039 |
| 22 | `dark-22-restore-progress.png` | Restore running | FI-002, FI-030 |
| 23 | `dark-23-restore-done.png` | Restore finished | FI-002, FI-037 |
| 24 | `dark-24`, `light-24` `-empty-state.png` | No games yet (first run) | FI-034 |
| 25 | `dark-25`, `light-25` `-find-games.png` | Find games (Scan) window, nothing found on the capture machine | FI-017 |

## Not captured yet (take by hand)

The automation cannot capture popups that close when the window loses focus, and cannot change the
display scale. They need a manual screenshot (Win+Shift+S) before the design brief goes out, or a
note that the designer works from the description in the brief instead:

- Row "More actions" menu (FI-005, FI-006, FI-007), and from it the Change Save Folder dialog
  (FI-006) and the Remove-from-list confirmation (FI-007)
- Add Game with the name suggestion list open (FI-014) and with a validation error (BHV-UI-039/040)
- Drag-and-drop highlight over the window (FI-016)
- Find games with results, and its Details panel (FI-017)
- Bulk restore of ticked games with its per-game confirmations (FI-010)
- Backup folder picker on the first backup (FI-020; a Windows dialog, low value)
- 100 % and 125 % scale (FI-043); everything here is at 150 %
- Unexpected-failure report (FI-040) and the malformed-catalog startup report (FI-026)

## Heuristic review

Findings against Nielsen's heuristics and the player questions the research names ("is my save
safe?", "what do I do now?"). Each one names the screenshot that shows it. Findings already listed
in `MILESTONE-CONTEXT.md` E5 are confirmed here; new ones are marked **new**.

### Hierarchy and actions

1. **The toolbar has no hierarchy** (02). "Back up all changed", the main action, has the same
   size and weight as "Switch theme" and "Open the games list". Nine equal buttons, two of them
   developer tools (Open the games list, Refresh). *Confirmed E5.*
2. **Backup and Restore are icon-only arrows of equal weight** (02). Up and down arrows do not say
   which is which without the tooltip, and the destructive Restore looks exactly like the safe
   Backup. *Confirmed E5.*
3. **Restore is disabled in rows with backups while another restore picker is open**, but nothing
   says why (03 with 02 in the background). **New.**
4. **Always-visible tick boxes** take the first column although bulk selection is a rare
   operation, and the ticked state adds two toolbar buttons that shift nothing else (06). *Confirmed E5.*
5. **Busy rows lose their Backup and Restore buttons and keep only a disabled "…"** (13, 18), so
   the row collapses to a menu button. During a bulk run the *pending* rows look the same as the
   *running* row. **New.**

### Status, the core information

6. **The status column is the core information and the least clear** (02). "Up to date / 2 days
   ago" mixes a verdict and a time with no label; "4 days of play not backed up yet / backed up 5
   days ago" carries two different times in two lines. *Confirmed E5.*
7. **Status after a restore contradicts itself** (23): right after a successful restore the row
   says "1 minute of play not backed up yet / backed up just now", because the restored files
   carry the old modification times and the safety backup is newer. A player reads this as "the
   restore lost something". **New** (the v2 status vocabulary must cover the post-restore state).
8. **No overall summary** (02, 20). Nothing says "4 of 6 games backed up"; the player counts rows.
   *Confirmed E5.*
9. **"No saves yet" appears twice in one row** (12, Starfall Drift): under the name and in the
   status column, with different wording ("No saves yet" / "No save data yet"). **New.**
10. **Busy rows show nothing in the status column** (13, 18, 22). The only sign of progress is the
    status bar text and, in bulk, the panel above the list; the row itself goes blank. **New**
    (FI-030 says the row shows progress; at the captured moments it did not).
11. **Low-value columns** (02): Files and Size take a third of the width; Last changed competes
    with the time in the status. *Confirmed E5.*

### Feedback and messages

12. **A refusal looks like a success** (19). "Can't close SavegameBunker while a backup or restore
    is running" appears in the same green snackbar as "Backed up Iron Meridian" (15). **New.**
13. **The restore confirmation promises something already done** (21): "Your current saves were
    backed up first, just in case" — in v1 the safety backup is written before the question.
    v2 asks first (OD13), so this sentence must change. The warning about newer saves (seen in an
    earlier run) is the most important line and sits last. *Confirmed by research.*
14. **Generic dialog titles** (01, 05, 12, 21): every dialog is titled "SavegameBunker"; the title
    never names the act ("Restore Iron Meridian?"). **New.**
15. **The failure dialog for a missing save folder offers only OK** (12) — no "Change save folder"
    or "Open parent folder", although the fix is one click away. Matches research gap G8.
16. **The delete-backup confirmation colours "Delete" as the green primary button** (05). A
    permanent deletion gets the accent colour of a safe action. **New.**
17. **Technical status-bar wording** (02, 06): "changed games need 644.8 MB / 1106.3 GB free in
    backup folder", "selected games need … / changed games need …", "Games list: demo.json".
    *Confirmed E5.*
18. **Bulk progress sits above the list and pushes it down** (18); the panel has no Cancel (v1 has
    none; v2 adds one) and no overall time or throughput. *Confirmed by research.*

### Dialogs

19. **Restore picker** (03, 04): newest first, but the older backup shows an absolute date where
    the newer shows a relative one ("14 days ago" / "2026-11-09"); per-backup delete buttons sit next to every row with equal weight to the
    list itself. **New.**
20. **Add Game** (09): the PCGamingWiki button is an unlabelled globe icon; "Save Folder" uses
    title case unlike every other label; half the dialog is empty space at 150 %. **New.**
21. **Find games with no result** (25) still shows All / None / Add (0) and "2 titles skipped:
    shared folder / Details" — controls for a list that is not there. **New.**
22. **About** (11) is consistent and the one place with brand identity (shield logo); the main
    window carries only a small title-bar icon. Observation, not a defect.

### What works and should survive

- The empty first-run state (24): one sentence, Scan as the primary action, "Add a game manually"
  as the secondary. This is the pattern the research recommends.
- The startup reminder (01) asks one specific question with a specific primary action.
- Light and dark themes are both complete; WPF-UI Fluent styling is consistent across windows.
