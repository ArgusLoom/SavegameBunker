# Wiki log

Newest entry first. Format: `## [YYYY-MM-DD] <op> | <subject>`, where `<op>` is `ingest`, `query`, `lint`, `update`, `create`, `merge` or `review`.

## [2026-12-29] update | wording that spoke of the rebuild as unfinished

`about.md` and `behaviors/ui-acceptance-script.md` no longer describe the exit gate and the draft texts as ahead. The owner confirmed the last seven draft texts; two tests lost "draft" from their names (`behaviors/ui-shell.md`). No behaviour changed.

## [2026-12-29] update | About names the copyright without a year

Owner decision: the build date beside it already names the year. BHV-UI-226 (`behaviors/ui-shell.md`) and the acceptance script follow; the license names 2027.

## [2026-12-29] review | second code review and hardening before 2.0.0

New: BHV-BACKUP-365 (`behaviors/backup-engine.md`), BHV-RESTORE-164 and 165 (`behaviors/restore-limits.md`), BHV-RESTORE-166 (`behaviors/restore-safety-backup.md`), BHV-UI-334 to 336 (`behaviors/ui-shell.md`). BHV-RESTORE-071 names the rule for an archive without a manifest. The guide no longer asks GitHub for its version when it is opened.

## [2026-12-29] update | no tracked file depends on the planning folder

The `sources:` entries and links that pointed into the planning folder now point to `docs/UI-SPEC.md`, `docs/DECISIONS.md` or a wiki page, or are dropped where they were only history. Citations of v1.0.2 planning files name the file and the tag. The lint no longer accepts a planning path as a source. Older entries of this log name planning files as history. `last_verified` is unchanged on pages where only references moved.

## [2026-12-29] create | knowledge of the v2.0 planning files moved into tracked documents

New: `concepts/recovery-state-table.md` (the specification of restore recovery), `concepts/requirement-ids.md`, `concepts/accepted-gaps.md`, `pitfalls/banned-api-list-gaps.md`, `pitfalls/ui-wpfui-style-keys.md`. `sources/dotnet-zip-and-file-apis.md` holds the measured figures. `docs/DECISIONS.md` lists the owner decisions OD1 to OD25 and what was rejected.

## [2026-12-29] update | a backup too large to be restored says so

Owner decision: the backup is written and kept, and the app says that it cannot restore it. New: BHV-BACKUP-361 and 362 (`behaviors/backup-engine.md`), BHV-UI-331 and 332 (`behaviors/ui-shell.md`).

## [2026-12-29] update | v1 left the tree; the wiki speaks of it as history

`legacy/` and the V1 acceptance suite are deleted; v1's code is at the tag `v1.0.2`. The fixture generator and the V1 adapter are not part of that tag. Pages touched: `about.md`, `index.md`, `concepts/fixture-corpus.md`, `concepts/v1-driver-mapping.md` (past tense, both pages stay), and sentences that spoke of the v1 driver as present in `concepts/reparse-points.md`, `concepts/known-folders.md`, `invariants/links-are-never-followed.md`, `cases/2026-11-18-save-subfolders-silently-left-out.md` and the behaviour pages `backup-archive.md`, `backup-overlap.md`, `catalog-load.md`, `catalog-save.md`, `path-resolution.md`, `restore-limits.md`, `restore-safety-backup.md`, `restore-swap.md`, `robustness.md` (text only, no behaviour changed).

## [2026-12-28] update | README describes version 2; BHV-UI-298 says where the help folder is

`README.md` is rewritten for the version 2 window. BHV-UI-298 still said that the build ships no `help` folder; the release download carries it. Pages touched: `behaviors/ui-shell.md` (text only).

## [2026-12-28] update | the decisions page states version 2 with no open marker

D-05: every row the planner had marked for confirmation is a decision now, text unchanged. New rows record the cutover: v1 removed, no games list in the download, notices, the limits of the reproducibility claim, LF and the OneDrive limit. Rows about the version 1 window start with `v1:`. No wiki page changed besides this log.

## [2026-12-28] update | known limits, performance and release build in SPEC.md describe version 2

The known limits are grouped and name what version 2 has; SPEC.md gained the sections `Performance` and, under the tech stack, `Release build`. No wiki page changed besides this log.

## [2026-12-28] update | restore, the window and error handling in SPEC.md describe version 2

The two UI sections are one section `UI`, and the blocks that started with v2.0 are folded in. The seven citations of the v1 window section now name its line range at the tag `v1.0.2`. Pages touched: `behaviors/ui-dialogs.md`, `behaviors/ui-main-window.md`.

## [2026-12-28] update | status, backup and backup destination in SPEC.md describe version 2

The blocks that started with v2.0 in these sections are folded in, and sentences version 2 replaced are gone. No wiki page changed besides this log.

## [2026-12-28] update | the first half of SPEC.md describes version 2

Purpose to the catalog features are one text; the blocks that started with v2.0 are folded in. The heading `Scope (v1)` is now `Scope`. Pages touched: `invariants/no-registry.md` (two links).

## [2026-12-28] update | no commit of the v2 branch is named outside the planning files

D-08. Sources and prose name the plan summary, the spike or the date instead, so the pages resolve whatever happens to the history of the branch. Pages touched: the `sources:` of eight pages, `behaviors/restore-swap.md`, `pitfalls/folder-swap-on-windows.md`, `log.md`.

## [2026-12-28] update | a corrupt payload behind a matching manifest, on restore

D-11. Added BHV-RESTORE-161, the acceptance row of MILESTONE-CONTEXT section 5 case 1. Pages touched: `behaviors/restore-safety-backup.md`.

## [2026-12-28] update | recovery, reuse and relocation of a v1 backup with a stale list

D-04. Added BHV-RESTORE-160, BHV-BACKUP-359 and 360; SPEC.md says what the status does with such an archive. Pages touched: `behaviors/restore-recovery.md`, `behaviors/backup-engine.md`, `behaviors/archive-relocation.md`.

## [2026-12-28] update | the status trusts no list that does not fit its archive

D-04. Added BHV-STATUS-152. Pages touched: `behaviors/status-diff.md`, `concepts/wall-clock-comparison.md`.

## [2026-12-28] update | the exception for a stale manifest is in the public documents

D-04. SPEC.md and docs/DECISIONS.md describe it, and the invariant page no longer says that every mismatching manifest is refused. Pages touched: `invariants/untrusted-archive-limits.md`.

## [2026-12-28] update | unchanged v1 backups restore, and the neighbours of the exception are pinned

D-04. Added BHV-RESTORE-157, 158, 159 and 162; BHV-RESTORE-083 names the exception. Pages touched: `behaviors/restore-limits.md`.

## [2026-12-28] update | v2 restores a v1 backup that carries a stale list of files and changed saves

D-04. Added BHV-RESTORE-156. Pages touched: `behaviors/restore-limits.md`.

## [2026-12-28] update | the restore question can say that a backup's list of files does not match

D-04, before the engine accepts such a backup. Added BHV-UI-330 and corrected the list of lines in BHV-UI-170. Pages touched: `behaviors/ui-shell.md`.

## [2026-12-28] update | four archives written by v1.0.2 over restored v2 archives

Added `archives/v1-over-v2` to the fixture corpus while v1 still exists (D-04): v1.0.2 restored a v2 archive and backed the folder up again, so each holds a stale manifest as an ordinary file. Pages touched: `concepts/fixture-corpus.md`.

## [2026-12-28] update | fourteen defects from a review of the whole v2 code

Added BHV-CATALOG-069, BHV-RESTORE-155 and BHV-UI-324 to 329. Extended BHV-CATALOG-051, BHV-RESTORE-118, BHV-SETTINGS-003, BHV-UI-209, BHV-UI-220 and BHV-UI-224. Pages touched: `behaviors/catalog-save.md`, `behaviors/restore-recovery.md`, `behaviors/settings-and-log.md`, `behaviors/ui-shell.md`.

## [2026-12-28] update | defects from the code review of the later Phase 7 plans

A change of the games list is never written into another list that was opened meanwhile (BHV-UI-156). A game whose old backup folder cannot be read is named before the switch in every case (BHV-UI-206). The switch after a copy does not wait for the check of the games (BHV-UI-209). Reopen is off while a Refresh reads, and ends the result of a bulk backup (BHV-UI-224). Pages touched: `behaviors/ui-shell.md`.

## [2026-12-28] update | the unexpected-error dialog says "Open log folder"

Owner decision (07-UAT.md OP-07). The button was "Show details" and opened the log folder. Changed BHV-UI-227. Pages touched: `behaviors/ui-shell.md`, `behaviors/ui-dialogs.md`, `behaviors/ui-acceptance-script.md`.

## [2026-12-28] update | a disconnected backup drive no longer reads as "No backups yet"

Found in the acceptance of Phase 7. BHV-UI-116 puts the offline drive before the layout that could not be checked. Pages touched: `behaviors/ui-shell.md`.

## [2026-12-28] update | the acceptance script says what the window does, and no Tab press is lost

Found in the acceptance of Phase 7. Corrected UIA-008, 014, 015, 017, 025, 026, 044 and 061, whose steps no longer fitted the window. BHV-UI-145 now says that a plain list is no Tab stop. Pages touched: `behaviors/ui-acceptance-script.md`, `behaviors/ui-shell.md`.

## [2026-12-28] update | a locked backup is named when the copy to a new folder fails

Found in the acceptance of Phase 7. Added BHV-BACKUP-358. Pages touched: `behaviors/archive-relocation.md`.

## [2026-12-28] update | Esc works after the folder picker

Found in the acceptance of Phase 7. Added BHV-UI-323. Pages touched: `behaviors/ui-shell.md`.

## [2026-12-28] update | Cancel works while the progress moves

Found by the owner in the acceptance of Phase 7. Added BHV-UI-322. Pages touched: `behaviors/ui-shell.md`.

## [2026-12-28] update | the snackbar stands out

Owner decision in the acceptance of Phase 7: a tint of its own and an accent border (BHV-UI-250). Pages touched: `behaviors/ui-shell.md`.

## [2026-12-28] update | About reworked, and one gap for every dialog

Owner decisions in the acceptance of Phase 7. About shows icon and name as its title, the version in the line under it, and the links under a thin line. Added BHV-UI-320 (Copy version) and BHV-UI-321 (24 on all four sides); updated BHV-UI-226 and BHV-UI-264. Pages touched: `behaviors/ui-shell.md`, `behaviors/ui-dialogs.md`, `behaviors/ui-acceptance-script.md`.

## [2026-12-28] update | shorter title of the band and the reminder, one left edge in About

Owner decisions in the acceptance of Phase 7: "{n} games need a backup" replaces "{n} games have play that isn't backed up" (BHV-UI-194), and the shield, the sentence and the links of About start on one edge (BHV-UI-226). Pages touched: `behaviors/ui-shell.md`, `behaviors/ui-dialogs.md`, `behaviors/ui-acceptance-script.md`.

## [2026-12-28] update | wording decided in the acceptance of Phase 8

Owner decisions: a path, the guide or PCGamingWiki that does not open is said with "Couldn't open", and the recovery question says "The restore started {date and time}." in a sentence of its own. Pages touched: `behaviors/ui-shell.md`, `behaviors/ui-acceptance-script.md`.

## [2026-12-27] update | the PCGamingWiki link always opens the search

Owner decision in the acceptance of Phase 8. BHV-UI-265 rewritten: the link of Add a game never fills the form. Pages touched: `behaviors/ui-shell.md`, `behaviors/ui-dialogs.md`, `behaviors/ui-acceptance-script.md`.

## [2026-12-27] update | Browse with forward slashes, and one report for a repeated failure

Two more finds of the owner acceptance of Phase 8. Added BHV-UI-319; updated BHV-UI-228 (the same report is shown once while it is open or waits). Pages touched: `behaviors/ui-shell.md`.

## [2026-12-27] update | Esc on the dialog frame, and a refused folder under a suggestion

Two finds of the owner acceptance of Phase 8. Updated BHV-UI-148 (Esc also works after a click on a free spot of a dialog) and BHV-UI-260 (a picked suggestion replaces a folder the check refused). Pages touched: `behaviors/ui-shell.md`, `behaviors/ui-acceptance-script.md`.

## [2026-12-24] update | content proofs outlive the session, and small finds of a fourth look

Added BHV-BACKUP-357 (owner decision, changes OD24), BHV-CATALOG-068, BHV-UI-317 and BHV-UI-318; updated BHV-BACKUP-303, 311, 312 and 334, BHV-STATUS-122, BHV-UI-112 and 137. Pages touched: `behaviors/backup-engine.md`, `behaviors/backup-listing.md`, `behaviors/status-diff.md`, `behaviors/catalog-save.md`, `behaviors/ui-shell.md`, `concepts/wall-clock-comparison.md`.

## [2026-12-24] update | edge cases found by a third look at Phase 8, and the order of backups

BHV-BACKUP-334 rewritten: where file time and name disagree, the manifest's creation time decides (owner decision, replaces the one of 2026-12-11). Added BHV-BACKUP-356 (a backup dated in the future comes last), BHV-PATHS-030, BHV-PATHS-031 and BHV-UI-314 to 316; updated BHV-UI-260, 286, 288 and 313. Pages touched: `behaviors/backup-listing.md`, `behaviors/game-ids.md`, `behaviors/path-resolution.md`, `behaviors/ui-shell.md`.

## [2026-12-24] update | defects found by a second review of Phase 8

BHV-UI-313 added: a shared save folder and the top of a drive are warned about, not refused. BHV-UI-256, 260, 286, 289 and BHV-SCAN-106 updated, and UIA-036 and UIA-037 with them. Pages touched: `behaviors/ui-shell.md`, `behaviors/known-games-scan.md`, `behaviors/ui-acceptance-script.md`.

## [2026-12-23] update | one place for a button's menu

BHV-UI-312 added: the Settings and the more-actions button open their menu at the same place for a left and a right click. Pages touched: `behaviors/ui-shell.md`.

## [2026-12-23] update | the acceptance script covers Phase 8 (08-17)

UIA-010, 035 to 043, 049, 050, 051 and 053 are rewritten from the built surfaces; no item is marked Phase 8 any more. UIA-004, 014, 032,
048 and 066 lose their sentences about surfaces that were missing. The v2 coverage lines of BHV-UI-037, 038, 043, 044, 046 and 008 name the
script items. The five UI pitfall pages name the tests of the Phase 8 dialogs, with two dated deferrals: no forced exception in the Phase 8
flows (busy gating), and no test of a Find games tick across an open row (read-only grid bindings).

## [2026-12-23] update | the last placeholder (08-16)

BHV-UI-303 added: every band button action has its own style and the fallback carries no text. The "Not available yet" string is gone. Pages touched: `behaviors/ui-shell.md`.

## [2026-12-23] update | menus and the suggestion popup at 125 and 150 percent (08-15)

New entry BHV-UI-301 in `behaviors/ui-shell.md`; the v2 coverage of BHV-UI-031 in `behaviors/ui-main-window.md` now names every dialog and popup.

## [2026-12-23] update | every dialog at 125 and 150 percent (08-15)

BHV-UI-258 now names every dialog of the app and says that no text lies under the scroll bar. Page touched: `behaviors/ui-shell.md`.

## [2026-12-23] update | the shortcuts after a search (08-15)

A game hidden by the search, also by a list read again, is never the target of Ctrl+B or Ctrl+R. New entries BHV-UI-299 and BHV-UI-300; updated BHV-UI-144 and 145 in `behaviors/ui-shell.md`.

## [2026-12-23] update | the user guide link of About (08-14)

About has "Open the user guide" again: the offline copy beside the app, else the guide on the web, with the outcome said inside the
dialog. Added BHV-UI-297 and BHV-UI-298; updated BHV-UI-051, 052, 226 and 258. Pages touched: `behaviors/ui-shell.md`,
`behaviors/ui-dialogs.md`.

## [2026-12-23] update | the chosen theme is applied to the window (08-13)

Light, Dark and Follow Windows repaint the window; the choice is never written. New entries BHV-UI-295 and BHV-UI-296 and updated BHV-UI-113 in `behaviors/ui-shell.md`, updated BHV-UI-030 in `behaviors/ui-main-window.md`.

## [2026-12-23] update | the theme entries of the Settings menu are on (08-13)

The three theme entries under "Theme" are menu items with a checked state; every run starts at Follow Windows. New entry BHV-UI-294 in `behaviors/ui-shell.md`; BHV-UI-225 and its test name updated.

## [2026-12-23] update | deleting one backup: the question, the delete and the refusal (08-12)

Deleting one backup asks first, runs as a `Delete` operation and is refused while a restore of the game is, or may be, unfinished (D-02). Pages touched: `behaviors/ui-shell.md` (BHV-UI-288 to 291), `behaviors/ui-dialogs.md` (BHV-UI-048 and 049 v2 coverage), `pitfalls/ui-dialog-thread-marshalling.md` (checklist line 3 dismissed: v2 has no modal child window).

## [2026-12-23] update | deleting one backup as a queue operation

`behaviors/ui-shell.md` gains BHV-UI-287: a delete is its own queue operation, closing the window waits for it, and the engine call deletes only an archive the listing of the game holds. Pages touched: `behaviors/ui-shell.md`.

## [2026-12-23] update | Find games at 125 and 150 percent (08-10)

`behaviors/ui-shell.md`: BHV-UI-258 covers the three dialogs of Find games, BHV-UI-285 says that an open row takes the place of the list, BHV-UI-264 names the width the content asks for.

## [2026-12-23] update | Find games: left out, nothing found, taken meanwhile (08-10)

New entries BHV-UI-285 and BHV-UI-286 in `behaviors/ui-shell.md`; BHV-UI-281 and 282 changed. A scan with no new hit is a dialog with "Add a game manually…" instead of a message, a cancelled scan says so, and the writer says "Please add the games again" also after a refused layout. `behaviors/ui-dialogs.md`: BHV-UI-044 to 046 name their v2 coverage.

## [2026-12-23] update | Find games results order (08-10)

New entry BHV-UI-284 in `behaviors/ui-shell.md`: the results list the last played game first, count the games, and offer Select all and Select none.

## [2026-12-23] update | Find games: gating, cancel and the second scan

Added BHV-UI-283 (Find games starts only when it may; a second scan offers no added game again). Extended BHV-UI-279 to 281 with the tests for Esc, an add answer without a tick and a games list changed outside. BHV-UI-044, 046 and 012 say what v2 builds and what plan 08-10 adds.

## [2026-12-23] update | Find games in the v2 window

Added BHV-UI-279 to 282 to `behaviors/ui-shell.md`: the scanning dialog and its figures, the results with one write, cancel, failure, busy and closing, and what is left out of the write. Rewrote BHV-UI-142 and 143, which described Find games as not available.

## [2026-12-23] update | Remove from list

Added BHV-UI-273 (the question), 274 (selection after the removal), 275 (a removal the detail pane does not follow), 276 (last game), 277 (saves and backups untouched) and 278 (when it is off, refusal) to `behaviors/ui-shell.md`; BHV-UI-258 names the long-path test; the v2 coverage of BHV-UI-008 in `behaviors/ui-main-window.md` names the entries.

## [2026-12-23] update | drop a save folder onto the window

Added BHV-UI-270 (the overlay), 271 (the window answers a drag everywhere and a drop opens Add a game) and 272 (folder filled in, name empty, nothing over an open dialog) to `behaviors/ui-shell.md`; BHV-UI-142 now says the window takes a dropped folder; the v2 coverage of BHV-UI-029 in `behaviors/ui-main-window.md` names the entries.

## [2026-12-23] update | drop a save folder, the rule

Added BHV-UI-268 (only one existing folder) and 269 (checked off the window thread, only while Add game could start, late answers ignored) to `behaviors/ui-shell.md`.

## [2026-12-23] update | PCGamingWiki lookup

Added BHV-UI-265 (the link of Add a game), 266 (only PCGamingWiki addresses, failure said in the dialog) and 267 (the link of Change save folder) to `behaviors/ui-shell.md`; BHV-UI-043 in `behaviors/ui-dialogs.md` names them.

## [2026-12-23] update | corners and width of the dialogs

Added BHV-UI-263 (a dialog is round at all corners) and 264 (a dialog with content of its own keeps its width) to `behaviors/ui-shell.md`, both found on renders after plan 08-04.

## [2026-12-23] update | known-games suggestions in Add a game

Added BHV-UI-259 (the ranked list), 260 (taking a suggestion), 261 (a suggested folder that does not exist yet) and 262 (keys and closing) to `behaviors/ui-shell.md`; BHV-UI-036, 038, 039 and 040 in `behaviors/ui-dialogs.md` name them.

## [2026-12-23] update | scan progress and last played

Added BHV-SCAN-109 (progress of the scan, order of the reports, cancel) and 110 (last played of a hit) to `behaviors/known-games-scan.md`.

## [2026-12-23] update | known-games suggestions

Added the section "Known-games suggestions" to `behaviors/known-games-scan.md`: BHV-SCAN-106 (what is compared), 107 (rank order and tie-break), 108 (limit, total, blank text).

## [2026-12-23] update | dialogs at 125 and 150 percent

Added BHV-UI-258 to `behaviors/ui-shell.md`: the dialogs keep title and buttons in view at 1.0, 1.25 and 1.5, checked with a layout transform on the window content (a higher DPI alone changes no layout and was rejected). The v2 coverage of BHV-UI-031 in `behaviors/ui-main-window.md` names it.

## [2026-12-23] update | Add a game, its rules and its other entry points

`behaviors/ui-shell.md`: added BHV-UI-255 (name and id rules), 256 (folder check, overlap, a missing folder is refused, newest answer only) and 257 (footer, first run and no-match entry points and when they are off); BHV-UI-254 gained the cases that write nothing; BHV-UI-142 and 143 keep only what stays off. `behaviors/ui-dialogs.md`: the v2 coverage of BHV-UI-037, 039, 040 and 041 names the new entries and what waits for 08-04 to 08-06.

## [2026-12-22] update | Add a game, the tracer of Phase 8

Added BHV-UI-254 to `behaviors/ui-shell.md`: a game added from the list footer reaches games.json, the list and the selection, and its save folder is checked against the backup folder by the real engine before Add game is enabled.

## [2026-12-21] update | phase 7 interim review, folder switch, close and settings

`behaviors/ui-shell.md` updates three entries after the interim review (fix of plan 07-13). BHV-UI-182: closing the window does not wait for a background check that starts again after the cancelled work. BHV-UI-207: the switch of the backup folder waits until the comparison has left the queue, and a busy queue is said. BHV-UI-223: after a settings read that ran out of time, the save at close reads the file again and changes only what the run noted. `SPEC.md` carries the settings rule.

## [2026-12-18] update | phase 7 plan 13, acceptance script, spec and decisions

`behaviors/ui-acceptance-script.md` is rewritten to the v2 window as built (UIA-001 to 066): the items of the main window carry the texts of `Strings.resx`, the items of surfaces that Phase 8 builds (UIA-010, 035 to 043, 049, 051, 053) are marked with their reason, and UIA-054 to 066 are new (start order, copy offer, recovery, leftover notice, Back up anyway, cancel, games list changed outside, Reopen, window place and settings, the close question, Ctrl+B behind a dialog, keyboard). `ui-main-window.md` and `ui-dialogs.md` give every entry built in this phase its test or script item, "superseded" or "deferred (Phase 8)". `SPEC.md` and `docs/DECISIONS.md` carry the v2 settings file and log, the recovery prompt and the Restore lock, the backup-folder change with the copy rule, the start and close rules, and the error dialogs; `06-UI-SPEC.md` section 16 collects the draft texts of plans 07-05 to 07-12.

## [2026-12-18] update | phase 7 plan 13, multi-select, locked commands and strings from threads

`behaviors/ui-shell.md` gains BHV-UI-232 to 234: the ticks survive a search, a clear, a check result and a reload, and the window shows the ticks of the view model; no command stays disabled after an exception in a backup, a bulk backup, a restore or a refresh; every string read from eight threads at once gives the text one read gives, and every counted sentence has a singular and a plural that differ. The five `pitfalls/ui-*` pages gain a "v2 coverage" section that names the tests; the modal child window with its own dialog host is deferred to Phase 8 (2026-12-16), and the read-only DataGrid write-back does not apply because the list is a ListView.

## [2026-12-18] update | phase 7 plan 13, usable window and the usable line

`behaviors/ui-shell.md` gains BHV-UI-230 and 231: the scan for left-behind folders runs beside the check of the games and no longer before it, so a save folder that does not answer holds nothing back; the window logs one `window usable` line per start. BHV-UI-185 and 193 point at them.

## [2026-12-18] update | phase 7 plan 13, the upgrade drill

`behaviors/archive-relocation.md` gains BHV-BACKUP-355: a v1 backup folder with two games and a renamed archive is listed and restored by the real engine, copied to a new folder, listed and restored again from there. It also records what the drill found: a restored v1 archive reads as Changed afterwards.

## [2026-12-18] update | phase 7 plan 12, the log and the unexpected error

`behaviors/ui-shell.md` gains BHV-UI-227 and 228: the player's report of an unexpected error with Show details, and every failure (a faulted operation, a step of the start, an action of the window) going through it in order. `behaviors/settings-and-log.md` gains BHV-LOG-008 and 009: what a run writes (ids, paths, counts, codes only) and what each level keeps. BHV-UI-057 and 061 point at the new report.

## [2026-12-18] update | phase 7 plan 12, Reopen, the log folder and About

`behaviors/ui-shell.md` gains BHV-UI-224 to 226: Reopen last games list as a menu entry that is never a load by itself, Open log folder and the full Settings menu, and the About dialog. `behaviors/settings-and-log.md` gains BHV-LOG-010 (the log folder made before the first entry). BHV-UI-051 points at the new About.

## [2026-12-18] update | phase 7 plan 12, settings from start to close

`behaviors/ui-shell.md` gains BHV-UI-220 to 223: the window place decided before the window is shown, the last selected game, a settings file that does not parse reported once and never written, and a save or a log that fails never keeping the window open.

## [2026-12-18] update | phase 7 plan 11, the copy of the backups

`behaviors/ui-shell.md` gains BHV-UI-209 to 212: the copy as one queued Relocation operation with its progress dialog and Cancel, the problems dialog with Keep current folder as the default, the close question during a copy with both folders named and the copy dialog stepping aside, and the real-folder guarantees (nothing deleted or rewritten, a same-named archive left alone, a cancelled copy that can be run again).

## [2026-12-18] update | phase 7 plan 11, the blocked-game notice and Change save folder

`behaviors/ui-shell.md` gains BHV-UI-200 to 208: the overlap, path-error and can't-check notices with one notice per game, the Change save folder dialog with its live check, the one write that stores the new folder, and the change of the backup folder with its comparison, copy offer and Start empty. BHV-UI-007, BHV-UI-027 and BHV-UI-047 point at them.

## [2026-12-17] update | phase 7 plan 10, the reminder and the health check

`behaviors/ui-shell.md` gains BHV-UI-194 and 195: the startup reminder (once, last, only open games, nothing stored) and the band buttons Check again and Choose backup folder. BHV-UI-024 and BHV-UI-056 point at them.

## [2026-12-17] update | phase 7 plan 10, recovery

`behaviors/ui-shell.md` gains BHV-UI-188 to 193, 196 and 197: the choices of the recovery table as cards, the sentence that the old saves are safe, only a pressed choice with the shown assessment, Not now and cancel, the unreadable journal, leftover warnings, one operation over all questions, and the lock of Restore.

## [2026-12-17] update | phase 7 plan 10, the ordered start

`behaviors/ui-shell.md` gains BHV-UI-185 to 187: the window first and the steps in one order, the damaged-entries report, and a games list that cannot be loaded. BHV-UI-025 points at them.

## [2026-12-17] update | phase 7, first-run icon

`behaviors/ui-shell.md` gains BHV-UI-251: the first-run icon is shown at 256 and shrinks in a small window.

## [2026-12-17] update | phase 7, fixes after plan 09

`behaviors/ui-shell.md` gains BHV-UI-247 and 248 and extends BHV-UI-182: a restore reads the list of backups off the UI thread, a game that cannot be restored now is never said to have no backup, and Cancel and close given at the final step waits for its end. BHV-UI-249 and 250 are new from the comparison with the artboards: the accent marks the default button of a dialog, and a long snackbar wraps. BHV-UI-175 names the date of the backup in the band.

## [2026-12-17] update | phase 7 plan 09, closing the window

`behaviors/ui-shell.md` gains BHV-UI-180 to 184: one answer for every kind and phase of the queue, the notice that the final step of a restore and the recovery cannot be closed, Cancel and close that cancels once and waits, the cases that close in their own way, and the ten-second bound that never applies in the final step. `ui-main-window.md` BHV-UI-023 is marked superseded by APP-06.

## [2026-12-17] update | phase 7 plan 09, restore of several games

`behaviors/ui-shell.md` gains BHV-UI-176 to 179: one question per game in list order with the place and the next game named, skip and Cancel all, games left out and named, and a closing line that follows the core rules with no leak between two runs. `ui-main-window.md` BHV-UI-011 gains a v2 coverage line.

## [2026-12-17] update | phase 7 plan 09, restore of one game

`behaviors/ui-shell.md` gains BHV-UI-170 to 175 and 236: the restore question and its default button, a declined question that writes nothing, the words after a restore, the warning of a leftover folder, the dialogs of a restore that stopped, the cancel that ends at the final step, and the lock after an open interrupted restore that disables Restore and never Back up. `ui-main-window.md` BHV-UI-004 and 005 and `ui-dialogs.md` BHV-UI-050 gain a v2 coverage line.

## [2026-12-17] update | phase 7 plan 08, bulk backup

`behaviors/ui-shell.md` gains BHV-UI-158 to 163: a bulk run ends in five counts that add up to its games (every error code lands in one), every start command is disabled mid-run and was told so, a failed and a blocked game do not stop the run, a cancel keeps the games that finished, a run takes its games in list order, and the run result stays until it is dismissed or the next action starts. BHV-UI-009, 010, 012 and 020 point to them.

## [2026-12-17] update | phase 7 plan 08, the first backup folder and refused changes

`behaviors/ui-shell.md` gains BHV-UI-154 to 157: the first backup asks where backups should go and stores the answer through the catalog writer, a backup folder that overlaps a save folder cannot be used, a games list changed outside is never overwritten, and damaged entries or a failed write refuse a change and leave the file untouched. BHV-UI-003 points to them.

## [2026-12-17] update | phase 7 plan 08, one game

`behaviors/ui-shell.md` gains BHV-UI-150 to 153: the text of every result of a backup, Back up anyway, a cancel inside each engine phase that leaves no new file and the row as it was, and the row status that comes from the backup itself.

## [2026-12-17] update | phase 7, fixes after plan 08

`behaviors/ui-shell.md` gains BHV-UI-245 and 246: the reason of a failed game is visible in its detail pane, and the library's controls wear the token accent unchanged in both themes.

## [2026-12-17] update | phase 7, findings of the interim review

`behaviors/ui-shell.md` gains BHV-UI-139 (a backup folder that appears or goes has every game checked again) and extends BHV-UI-118, 123, 124, 126, 144 and 147 with the cases of the interim review.

## [2026-12-17] update | phase 7, fixes after plan 07

`behaviors/ui-shell.md` gains BHV-UI-138 and 240 to 244: a refresh during a sweep checks the new list, every row stands under the header of its group after a change of state, the selected row wears the token tint, the row of a running backup shows its percent as a bar, the multi view stacks tiles, and the title bar names the version. BHV-UI-120 changes: "Backed up" comes before "No save data yet", as UI-SPEC section 1 orders them.

## [2026-12-17] update | phase 7 plan 07, the dialog host and the snackbar

`behaviors/ui-shell.md` gains BHV-UI-148, 149 and 235: every dialog goes through one host and one template (UI thread, request order, a real click, Enter and Esc, a cancelled token, a button that does not close), the snackbar keeps six seconds on the injected clock and stops while pointed at or focused, and an open dialog refuses every start through one flag of the command gate.

## [2026-12-17] update | phase 7 plan 07, the menus and shortcuts

`behaviors/ui-shell.md` gains BHV-UI-144 to 147: a menu acts on the game it was opened for and a shortcut on the selection, Ctrl+B and the menu key work from every part of the window, items that start something are disabled while an operation runs also in an open menu, and opening a folder or the games list and refreshing report what happened.

## [2026-12-17] update | phase 7 plan 07, the zones of the main window

`behaviors/ui-shell.md` gains BHV-UI-140 to 143: the window of UI-SPEC sections 1 to 8 binds without an error in six states and both themes, the list is grouped, virtualised and folds by group, the Phase 8 entry points are disabled with a hint, and the first run shows the centre message.

## [2026-12-17] update | phase 7 plan 06, the band, the progress and the status bar

`behaviors/ui-shell.md` gains BHV-UI-131 to 137: the verdict band picks its row from the queue and the rows and counts unknown and blocked games in words, never in the backed-up number; the progress meter derives percent, speed and time left from the reports and the injected clock; a late or foreign report changes nothing; the status bar reads the root probe the sweep made; one timer a minute rewords the relative times; a disconnected drive and a missing folder are different bands. Pages touched: `behaviors/ui-shell.md`, `index.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 06, the sweep and the detail pane

`behaviors/ui-shell.md` gains BHV-UI-126, 128, 129 and 130: the status of every game is one queued sweep that fills the rows one by one and continues with the unchecked games after a backup pre-empted it, each game being checked once by the sweep and once by the backup that owes its row a new state; the detail pane of one game shows its facts, its backups newest first and one of four sentences when there are none; several selected games show the multi view; archives are listed off the UI thread and a late list is dropped. Pages touched: `behaviors/ui-shell.md`, `index.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 06, the list

`behaviors/ui-shell.md` gains BHV-UI-120 to 125 and 127: the list is grouped in the order of UI-SPEC section 3 with counts and no empty group, ordered by urgency, culture name and id whatever order the results arrive in, filtered by search across groups, selected by game id (survives a search, a reload and a change of group; a removed game hands it to the next game of its group, else the previous one), ticked per game id with hidden ticked games kept, and changed in place with no reset; Back up and Restore of a row follow its state and are off until its first check. Pages touched: `behaviors/ui-shell.md`, `index.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 05, one state per game

`behaviors/ui-shell.md` gains BHV-UI-115 to 119: `GameState.From` turns a status report, a layout verdict and the backup root presence into one of nine states with its group, urgency and counted flag, in the order path error, overlap, layout unknown, root offline or missing, root not chosen, verdict; a partial backup names its missed files only when the archive says it; a game with save data and no backup folder reads Never backed up; the detail pane note puts unreadable paths before "unusually large". Pages touched: `behaviors/ui-shell.md`, `index.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 05, indigo tokens

`behaviors/ui-shell.md` gains BHV-UI-113 and 114: the window follows the Windows light or dark setting through `ThemeTokens` and the indigo token dictionaries of UI-SPEC section 2, both dictionaries hold the same keys, and every text and background pair of the table reads at 4.5 to 1. Pages touched: `behaviors/ui-shell.md`, `index.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 05, times and sizes

`behaviors/ui-shell.md` gains BHV-UI-110 to 112: relative times follow UI-SPEC section 12.3 (yesterday, weeks, months, over a year ago, counted on local dates), an absolute date reads in the order of the culture, and sizes run from KB to TB with one decimal below 10 and the culture's separators (G5). `behaviors/ui-main-window.md` marks the v1 time and size rules of BHV-UI-018 as superseded. Pages touched: `behaviors/ui-shell.md`, `behaviors/ui-main-window.md`, `index.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 04, the file log

`behaviors/settings-and-log.md` gains BHV-LOG-001 to 007: `FileLog` writes one line per entry with a UTC timestamp and level, drops entries below its level, keeps whole lines and per-thread order from many threads, rotates at 1 MB keeping five files, names two rotations of one millisecond apart by a counter, never throws for a disk problem and recovers on the next entry, and deletes only files of its own name pattern. Pages touched: `behaviors/settings-and-log.md`, `index.md`, `log.md`.

## [2026-12-17] create | phase 7 plan 04, settings.json

New page `behaviors/settings-and-log.md` with BHV-SETTINGS-001 to 009: `SettingsStore` reads every entry as optional, lets an invalid entry fall back alone and names it, reports an unparsable file (comments and trailing commas included) and never writes it, keeps unknown entries with their values and order on a save, and writes through a hidden sibling so a crash leaves the old or the new file. Pages touched: `behaviors/settings-and-log.md` (new), `index.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 03, what the new folder lacks

`behaviors/archive-relocation.md` gains BHV-BACKUP-351 to 354: `ArchiveRelocator.CompareRootsAsync` says per game and file name which archives the new folder lacks, counts a same-named archive as present, answers for a missing or offline old folder without listing anything, and refuses one folder under two spellings on resolved paths, with the same rule as the copy. Pages touched: `behaviors/archive-relocation.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 03, relocation progress and a question without a game

`behaviors/archive-relocation.md` gains BHV-BACKUP-349 and 350 and restates 332: relocation progress carries `ItemsDone` and `ItemsTotal`, its bytes move inside one archive through the producer's throttle and never fall, and `OperationKind.Relocation` names the operation. `behaviors/restore-recovery.md` gains BHV-RESTORE-153: `OperationContext.AwaitConfirmationAsync` accepts a null game, with no current game while the question is open. Pages touched: `behaviors/archive-relocation.md`, `behaviors/restore-recovery.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 03, a copy is flushed before it counts

`behaviors/archive-relocation.md` gains BHV-BACKUP-348: `IFileOperations.CopyNewAsync` reports bytes through an `IProgress<long>?` and flushes the target to disk before its handle closes, so the verify and publish of a relocated archive cannot follow a copy that a power cut would lose. Pages touched: `behaviors/archive-relocation.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 02, four answers about a backup root

`behaviors/backup-listing.md` gains BHV-BACKUP-346 and 347: `ArchiveStore.ProbeRoot` tells a root that is not configured, available, a missing folder on a connected volume and an offline volume apart, creates nothing and throws for no path text; `IsRootReachable` is now `ProbeRoot == Available`. Pages touched: `behaviors/backup-listing.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 02, the number of files a partial backup missed

`behaviors/status-diff.md` gains BHV-STATUS-150 and 151: `StatusVerdict.SkippedCount` is the length of the newest v2 partial archive's skipped list, on the baseline path and the legacy-rule path, and is null for a v1 archive, an unreadable manifest and every other verdict. Pages touched: `behaviors/status-diff.md`, `log.md`.

## [2026-12-17] update | phase 7 plan 02, a sweep result as an outcome

`behaviors/status-diff.md` gains BHV-STATUS-148 and 149: a status sweep delivers one `StatusChecked` per game through the queue's observer in catalog order, and a sweep that a user operation pre-empts keeps its delivered results and runs again with no idle state in between. Pages touched: `behaviors/status-diff.md`, `log.md`.

## [2026-12-17] create | v2 window behaviours of phase 7 plan 01

Created `behaviors/ui-shell.md` with BHV-UI-100 to 106: a backup from the window through the queue and the real engine, the view-model boundary, the start and cancel rules of the command gate, the raise to every command, one writer of row state and a faulted body. Pages touched: `behaviors/ui-shell.md` (new), `index.md`, `log.md`.

## [2026-12-16] update | phase 5 exit, the v2 restore order and the swap HResults

`invariants/restore-ordering.md` states the v2 order as built: the old folder is deleted only after a content proof and a trash rename. `pitfalls/folder-swap-on-windows.md` gains the `windows-latest` HResults and the folder-move retry set. The index lines of the restore pages name the new behaviour ranges. Pages touched: `invariants/restore-ordering.md`, `pitfalls/folder-swap-on-windows.md`, `index.md`, `log.md`.

## [2026-12-15] update | phase 5 plan 06, cancel boundaries

`behaviors/restore-swap.md` gains BHV-RESTORE-095 to 097: a cancel at each stage boundary before the swap returns `Cancelled` and cleans up, a cancel after `onSwapBegin` is ignored, and under `OperationQueue` that point is `QueuePhase.Finishing` with the cancel recorded and the token left live. Pages touched: `behaviors/restore-swap.md`, `index.md`, `log.md`.

## [2026-12-15] update | phase 5 plan 06, swap failures and leftovers

`behaviors/restore-swap.md` gains BHV-RESTORE-091 to 094, 098 and 135 to 137: a failed move-aside, a failed move-in and its put-back, a restore that keeps a leftover, leftovers reported and never swept, a move-in with no live folder before, a failed extraction, a failed final journal delete, and a throwing confirm or `onSwapBegin`. Pages touched: `behaviors/restore-swap.md`, `log.md`.

## [2026-12-15] update | phase 5 plan 06, a recreated folder is row R7

`behaviors/restore-swap.md` gains BHV-RESTORE-090 and 099: a move-in that fails because the game recreated the folder is decided by `RestoreRecoveryTable.Decide` and left untouched (row R7), and folder presence is read with `File.GetAttributes` so access denied and a file at the path are Unknown, never absent. Pages touched: `behaviors/restore-swap.md`, `log.md`.

## [2026-12-15] update | phase 5 plan 05, the archive inspection

`behaviors/restore-limits.md` gains BHV-RESTORE-080 to 088: the inspection that runs before the question (declared limits first, names, duplicates, membership, empty, game identity), the verdict that separates a definitive refusal from a read failure, the legacy archive restored through the same order, and its verification by the CRC-32 of each extracted file against the central directory (the entry stream cannot be used, because .NET 10 does not check an entry's CRC on read). Pages touched: `behaviors/restore-limits.md`, `index.md`, `log.md`.

## [2026-12-15] update | phase 5 plan 04, the restore engine

`behaviors/restore-safety-backup.md` gains BHV-RESTORE-071 to 076 and 130 (the question and its data, the decline, the readability probe, the safety gate, an open journal, the three progress steps, the archive that is not the game's own), and `behaviors/restore-swap.md` gains BHV-RESTORE-070, 077 to 079, 131 to 134 and 147: the engine's call order from the real file seam's call log, the put-back of a save written after the safety copy, the content proof before the old folder is deleted, the extraction check with its 2 s time tolerance and the registry of running restores. Pages touched: `behaviors/restore-safety-backup.md`, `behaviors/restore-swap.md`, `index.md`, `log.md`.

## [2026-12-15] update | phase 5 plan 02, the restore journal

`behaviors/restore-recovery.md` gains BHV-RESTORE-050 to 053: `RestorePlan` is published once as `<restoreId>.json` in `<LocalDataRoot>/journals` (flushed tmp, then a move without overwrite), read back through a strict reader that refuses an oversized, torn, foreign, relative or mis-named file, and listed with a lone `.json.tmp` that parses counted as a valid journal (the publish rename is not flushed). `CheckTargetAsync` is the one question a restore asks before it starts. Pages touched: `behaviors/restore-recovery.md`, `index.md`, `log.md`.

## [2026-12-15] create | phase 5 plan 01, recovery state table and swap HResult probe

New page `behaviors/restore-recovery.md` with BHV-RESTORE-042 to 047 and 049: `RestoreRecoveryTable.Decide` implements the recovery state table of `05-01-PLAN.md` as a pure function, and a totality test walks all 13608 inputs. `behaviors/restore-swap.md` gains BHV-RESTORE-048: the exception type and HResult of six swap failures, pinned from the windows-latest run (a parent ACL denial ends as `IOException` `0x80070005`, the same pair as a held file). Pages touched: `behaviors/restore-recovery.md`, `behaviors/restore-swap.md`, `index.md`, `log.md`.

## [2026-12-11] update | phase 4 review fixes, deep review findings

IN-02 (owner request: Phase 5 restore builds on the extractor): `behaviors/backup-engine.md` BHV-BACKUP-269 now covers entry spelling. `ArchiveVerifier` requires a payload entry to match its manifest path ordinally (after backslash normalisation), not only under the case-insensitive comparer, so an archive that verifies can be extracted. Pages touched: `behaviors/backup-engine.md`, `log.md`.

WR-02: `behaviors/backup-engine.md` BHV-BACKUP-202 now covers manifest times before 1601. `ManifestJson` refuses a `createdUtc` or `lastWriteUtc` earlier than 1601-01-01 UTC at parse, because `File.SetLastWriteTimeUtc` throws below it and an archive that verified could otherwise make extraction throw an unmapped exception. Pages touched: `behaviors/backup-engine.md`, `log.md`.

WR-01: `behaviors/backup-listing.md` gains BHV-BACKUP-345. `ArchiveInstant.FromLocalStamp` reads a stamp whose zone offset would leave the DateTime range (year 1 or 9999) as UTC instead of throwing, so one such archive name no longer turns the game's whole listing into "cannot look". Pages touched: `behaviors/backup-listing.md`, `index.md`, `log.md`.

## [2026-12-11] update | phase 4 review fixes, re-review findings

WR-02: `behaviors/backup-listing.md` gains BHV-BACKUP-344. `PhysicalFileOperations.DeleteFileAsync` puts a cleared read-only attribute back when the delete then fails, so a kept file keeps the user's protection. Pages touched: `behaviors/backup-listing.md`, `index.md`, `log.md`.

WR-01: `behaviors/backup-listing.md` gains BHV-BACKUP-343. `ArchiveStore.SweepStagingAsync` deletes only the engine's exact staging name (`.` + 32 hex digits + `.zip.tmp`), never another `*.zip.tmp` in the game's folder, read-only or not. The stale-file fixtures of BHV-BACKUP-018, 289 and the fault and relocation rows now use that name. Pages touched: `behaviors/backup-listing.md`, `behaviors/backup-engine.md`, `behaviors/archive-relocation.md`, `index.md`, `log.md`; `SPEC.md` states the exact match.

## [2026-12-11] update | phase 4 review fixes, info findings

IN-01: `behaviors/backup-listing.md` gains BHV-BACKUP-337. The manifest reader and the verifier share one filter for a damaged ZIP (`ArchiveOpener.IsDamagedZip`). Pages touched: `behaviors/backup-listing.md`, `index.md`, `log.md`.

IN-02: `behaviors/backup-listing.md` gains BHV-BACKUP-338. `ArchiveStore.DeleteAsync` returns `ArchiveNotFound` for a path whose name does not end in `.zip` (ordinal, ignoring case). Pages touched: `behaviors/backup-listing.md`, `index.md`, `log.md`.

IN-03: `behaviors/backup-listing.md` gains BHV-BACKUP-339. The staging suffix has one spelling (`ArchiveStore.StagingSuffix`, `NewStagingPath`) used by the writer, the relocator and the sweep, and the engine and the relocator share one `StagingAttempt` type. Pages touched: `behaviors/backup-listing.md`, `index.md`, `log.md`.

IN-04: `behaviors/backup-engine.md` retires BHV-BACKUP-232. `Hasher.FillAsync` lost its `only` parameter, which no production caller used; the subset test went with it. Pages touched: `behaviors/backup-engine.md`, `index.md`, `log.md`.

IN-05: `behaviors/backup-engine.md` gains BHV-BACKUP-340 and `behaviors/archive-relocation.md` BHV-BACKUP-327 asserts the cause. A failed verification of a new backup names the game's archive folder, not the hidden staging file, and `OperationError.Cause` (new, structured) holds the verifier's `ErrorCode`. No UI text changed. Pages touched: `behaviors/backup-engine.md`, `behaviors/archive-relocation.md`, `index.md`, `log.md`.

IN-06: `behaviors/status-diff.md` gains BHV-STATUS-142. `BulkRunRules.RestoreOutcome` returns `PartialSkipped` when fewer targets were restored than the run covered and nothing failed, and a run with no target is `Cancelled` for a backup and a restore, so a mid-run cancel is never "all succeeded". Pages touched: `behaviors/status-diff.md`, `index.md`, `log.md`.

IN-07: `behaviors/backup-listing.md` gains BHV-BACKUP-341 and `behaviors/archive-relocation.md` BHV-BACKUP-342. `PhysicalFileOperations.DeleteFileAsync` clears a read-only attribute before it deletes, so the staging copy of a read-only archive can be removed and swept. A user-confirmed delete of a read-only archive now succeeds. Pages touched: `behaviors/backup-listing.md`, `behaviors/archive-relocation.md`, `index.md`, `log.md`.

IN-08: no behaviour page changed. The acceptance driver vocabulary gained `ComparisonKind.NotFullyChecked` (the V2 driver maps the engine verdict to it, V1 never returns it) and `BackupFailureCode.CatalogUnavailable` (a catalog that does not load, which the V2 driver used to report as `BackupRootUnavailable`). `InfrastructureTests/V2DriverVocabularyTests` holds that every engine status verdict maps to its own driver kind and back. No contract row relied on the old collapse. Pages touched: `log.md`.

Flaky row: `behaviors/backup-archive.md` BHV-BACKUP-022 now fills the archive names of the next 60 seconds instead of the current and the next second, because a full parallel run once took longer than two seconds and the backup took the plain name. Both drivers use the real clock, so the window is widened rather than the clock driven. Pages touched: `behaviors/backup-archive.md`, `log.md`.

## [2026-12-11] update | phase 4 review fixes, owner decisions

WR-01: `behaviors/backup-listing.md` gains BHV-BACKUP-334 and `behaviors/status-diff.md` gains BHV-STATUS-139. The listing orders newest first by the archive file's last-write time (UTC) and uses the name stamp only as the tie-break, so a zone change or the repeated hour of daylight saving time no longer makes an older archive the "newest" for reuse, status and the legacy rule. Pages touched: `behaviors/backup-listing.md`, `behaviors/status-diff.md`, `index.md`, `log.md`.

WR-05: `behaviors/status-diff.md` gains BHV-STATUS-140. v1's mtime rule no longer answers when a listed archive is or may be a v2 archive and none gave a complete manifest; the verdict is "not fully checked". Pages touched: `behaviors/status-diff.md`, `concepts/wall-clock-comparison.md`, `index.md`, `log.md`.

WR-06: `behaviors/backup-engine.md` gains BHV-BACKUP-335 and `behaviors/status-diff.md` BHV-STATUS-141. A game id that is not in the catalog is `Failed(GameNotInCatalog)` from `EnsureBackup` (new `ErrorCode` with its `Strings.resx` text) and "no save data" with a path error from the status check, instead of an `ArgumentException`. `behaviors/robustness.md` no longer calls this an open design question. Pages touched: `behaviors/backup-engine.md`, `behaviors/status-diff.md`, `behaviors/robustness.md`, `index.md`, `log.md`.

WR-07: `behaviors/backup-engine.md` gains BHV-BACKUP-336. `WindowsPathComparer` compares ordinally and ignoring case with no NFC folding, so `é` and `e` plus U+0301 are two files for the walker, the archive writer and verifier, the manifest, the diff and the session cache; the rule is recorded in `docs/DECISIONS.md` as an amendment of ARCH-07. BHV-STATUS-106 and BHV-BACKUP-202, 314 changed to match; `concepts/archive-manifest.md`, `concepts/fixture-corpus.md`, `invariants/untrusted-archive-limits.md` and `pitfalls/zip-entry-names.md` no longer say the pair collides. Pages touched: `behaviors/backup-engine.md`, `behaviors/status-diff.md`, `concepts/archive-manifest.md`, `concepts/fixture-corpus.md`, `invariants/untrusted-archive-limits.md`, `pitfalls/zip-entry-names.md`, `index.md`, `log.md`.

## [2026-12-11] update | phase 4 review fixes

`behaviors/archive-relocation.md` gains BHV-BACKUP-333: a relocation whose old root does not exist (an unplugged drive, an offline share) is refused with `BackupRootUnavailable` before any write instead of ending as an empty success. The file seam (`PhysicalFileOperations`) now retries a sharing violation on `PublishNewAsync` and on opening the source of `CopyNewAsync`, and `CopyNewAsync` copies in chunks so a cancel stops it inside a large copy; both are seam behaviour covered by `PhysicalFileOperationsTests`. Pages touched: `behaviors/archive-relocation.md`, `index.md`, `log.md`.

## [2026-12-11] update | phase 4 exit

`SPEC.md` (sections 2 and 3 and the known-limits verification bullet) and `docs/DECISIONS.md` now state the v2 backup and status behaviour Phase 4 built: the manifest at a reserved path (OD12), verification by SHA-256 against it, skip-if-unchanged with "Back up anyway" (OD8, OD18), no `-pre-restore` names (OD15), the session proof (OD24), "not fully checked", `-partial` naming and access denied never empty. The stale sentence that said backup and restore compare only names and lengths is corrected for v2 archives; legacy archives keep that check. Cross-links: `concepts/archive-layout.md` points at `concepts/archive-manifest.md`; `invariants/partial-archive-is-named.md` (now `applies_to: both`) and `invariants/no-silent-failure.md` list the v2 behaviour IDs that prove them; `pitfalls/verification-must-be-independent.md` gains the v2 verifier checklist line. Pages touched: `concepts/archive-layout.md`, `invariants/partial-archive-is-named.md`, `invariants/no-silent-failure.md`, `pitfalls/verification-must-be-independent.md`, `log.md`.

## [2026-12-11] update | known-games scan on the v2 walker and the archive relocator

New page `behaviors/archive-relocation.md` (BHV-BACKUP-320 to 332): `ArchiveRelocator` copies each game's archives from the old backup folder to a new one through a hidden staging file, verifies every copy like a fresh backup, compares it byte for byte (whole-file SHA-256) with its original and publishes it without overwrite. A same-named archive is compared: identical bytes are already present, other bytes are a reported `RelocationConflict` and both files stay. A game with no archives creates no folder, a second run copies nothing, the target lists exactly like the source, and a new root that is the old one, inside it or around it is refused before any write. A crash, an I/O error or a cancel at each of the 8 counted calls leaves no unverified archive and the originals unchanged. Phase 7 wires it to the UI. `behaviors/known-games-scan.md` gains a "v2 scanner" section and BHV-SCAN-101 to 105: the scan runs on the v2 walker and opens no file, and assumption A7 is recorded for the owner to confirm (a folder whose files are all unreadable is not offered). The Scan slice has no pending member any more and `Scan` leaves `scripts/skip-allowance.json`, which now allows only `Restore`. Pages touched: `behaviors/archive-relocation.md`, `behaviors/known-games-scan.md`, `index.md`, `log.md`.

## [2026-12-11] update | status engine

`behaviors/status-diff.md` gains BHV-STATUS-120 to 138 and a precedence list for `StatusEngine`: one metadata-only walk that opens no save file, the baseline (the first non-partial archive in listing order with a complete manifest, any complete v2 archive beating a newer legacy one, v1's mtime rule over every listed archive when there is none), a comparison at `ManifestMetadata` level with exact times (A1), the session proof from `ProvenEqualCache` (OD24), "last backup partial" for a newest `-partial` over a differing set, and "not fully checked" for any unreadable live path (A8). An archive that cannot be read is skipped as a baseline and never fails the check. Decision for the owner: an archive folder that cannot be listed reads "backup folder not available", not "never backed up". `concepts/wall-clock-comparison.md` gains a "v2" section. The Status slice has no pending member any more and `Status` leaves `scripts/skip-allowance.json`. Pages touched: `behaviors/status-diff.md`, `concepts/wall-clock-comparison.md`, `index.md`, `log.md`.

## [2026-12-11] update | backup reuse decision and session cache

`behaviors/backup-engine.md` gains BHV-BACKUP-300 to 315: `EnsureBackup` returns `Reused` for an unchanged game only on full SHA-256 equality of every live file with the newest archive's manifest, after a metadata check that can only prove "changed" (no live file read) and before a full re-read of that archive's payload; a matching manifest over a corrupt payload is never reused and never deleted (acceptance case 1). Decision D-R1: the candidate is the newest archive in the listing and only if it is a complete v2 archive with a parsed name, so a newer `-partial`, legacy, renamed or broken-manifest archive always leads to a new complete one instead of a status that keeps saying "partial"; searching back for an older complete archive is a one-condition change. "Back up anyway" (BAK-07) skips only that decision and still verifies. A content-proven reuse is remembered for the session in `ProvenEqualCache` (BAK-10, OD24), keyed by game, archive and the live set's path, length and last write time, with paths normalised as `WindowsPathComparer` compares them. The Backup slice has no pending member any more, and `Backup` leaves `scripts/skip-allowance.json`. Pages touched: `behaviors/backup-engine.md`, `behaviors/backup-archive.md`, `index.md`, `log.md`.

## [2026-12-11] update | backup create path and progress step

`behaviors/backup-engine.md` gains BHV-BACKUP-280 to 299: `EnsureBackup` creates a new archive in the load-bearing order (overlap check, sweep of stale `*.zip.tmp`, walk, write to staging, verify, take the clock, publish with a collision ladder of the bare name and `-1` to `-100`). Nothing unreadable becomes "nothing to protect" (BAK-08), a caller that accepts no partial archive gets none (OD20), the name is stamped after verification, and a crash, an I/O error or a cancel at any of the four counted calls leaves no unverified archive and an earlier archive byte-identical (BHV-BACKUP-294). Decision D-P1: `ProgressThrottle` gains an optional byte step per phase and `ReportPhaseEnd`, so a fast pack still shows a moving bar without an unthrottled side channel; `concepts/threading-and-progress.md` records it and now applies to v1 and v2. Pages touched: `behaviors/backup-engine.md`, `concepts/threading-and-progress.md`, `index.md`, `log.md`.

## [2026-12-11] update | archive writer and verifier

`behaviors/backup-engine.md` gains BHV-BACKUP-260 to 277: the writer stages a hidden `.<guid>.zip.tmp` whose manifest is built from the packed length and SHA-256 (BAK-02), lists a file that changed between the walk and the pack in `changedWhileRead`, skips a source that fails to open before its entry exists, reports all-unreadable without leaving a file, and writes a name no archive path can spell as the `.savegamebunker/unrepresentable` marker so the manifest stays parseable. The verifier reads every entry to the end and holds a v2 archive to exact membership and the manifest SHA-256, verifies legacy archives by names and lengths, and turns every damage into a result. Entry names are explicit UTF-8: bit 11 was observed set on every entry. 65,536 files write and verify as Zip64 (about 51 s on Windows, 16 s on Linux). `sources/dotnet-zip-and-file-apis.md` records the encoding and Zip64 observations and the compression measurement: `Optimal` stays, because `Fastest` meets the owner's rule only on data that does not compress. Pages touched: `behaviors/backup-engine.md`, `sources/dotnet-zip-and-file-apis.md`, `index.md`, `log.md`.

## [2026-12-11] update | archive store, open retry and legacy instants

`behaviors/backup-listing.md` gains a "v2 store" section with BHV-BACKUP-240 to 259: every v1 archive form lists with no migration (a renamed `.zip` on its write time), only regular `*.zip` files directly in the game folder are listed, an unlistable folder is unreadable and never "no backups", listing opens no archive, and order is newest first with the sequence as a number. A legacy name stamp becomes an instant through the clock's zone (earlier instant for a repeated hour, one hour forward for a skipped hour; assumption A6). An archive open retries a sharing violation only, on the injected clock and bounded by `MaxAttempts`, and an offline cloud file is a different code from a lock (BAK-12). The manifest reader returns null for a legacy archive, the manifest for a v2 one and `ArchiveManifestInvalid` for a broken reserved folder in any spelling, never a legacy reading (C1). Delete removes exactly one file through the seam. ListArchivesAsync, DeleteArchiveAsync and IsBackupRootReachable now run on the V2 driver, so only BackupAsync stays pending in the Backup slice. Pages touched: `behaviors/backup-listing.md`, `index.md`, `log.md`.

## [2026-12-11] update | save folder walk, classifier and hasher

`behaviors/backup-engine.md` gains BHV-BACKUP-220 to 237: the metadata-only walk of a save folder (missing, empty, unreadable root and subfolder, a held file listed with its true length, the top-level `.savegamebunker` entry left out with a `LeftOutFolder` note, links skipped, case collisions and refused names recorded unreadable), the exception classifier that keeps locked, denied and offline cloud files apart (assumption A3: only 0x8007016A is cloud unavailable until observed on an offline OneDrive machine), the SHA-256 hasher (subset, early exit, no retry of a live file, cumulative progress, clean cancel) and the free-space figure. The size and free-space members of the Backup slice now run on the V2 driver (BHV-BACKUP-106 to 108 and 115 to 120). A file name the archive rules refuse stays in the snapshot's unreadable list under its raw name; the manifest writer in plan 04-05 must map it before it writes the `skipped` list. Pages touched: `behaviors/backup-engine.md`, `index.md`, `log.md`.

## [2026-12-11] create | v2 archive manifest

New pages `concepts/archive-manifest.md` (the JSON members of `.savegamebunker/manifest.json`, the fail-closed parsing rules, the 64 MiB cap, why the bytes are deterministic and why there is no archive kind) and `behaviors/backup-engine.md` (BHV-BACKUP-201 to 208, the manifest round trip, the refusal rows, determinism, encoding and OD15). Parsing is stricter than the plan listed in two places, both on the safe side: a path must already be in the canonical forward-slash spelling, and a null entry inside a list is refused. Pages touched: `concepts/archive-manifest.md`, `behaviors/backup-engine.md`, `index.md`, `log.md`.

## [2026-12-11] create | v2 status rules

New page `behaviors/status-diff.md` (BHV-STATUS-101 to 117): `Diff.Compare` over snapshots with the manifest preset, the pure `BackupNeed` rule, the bulk targets and outcomes and the oversize limit, all Core functions with Linux-portable tests. The page records the owner assumptions A1 (exact time comparison for v2 manifests), A8 (not fully checked needs a backup) and A11 (empty directories are compared). The Compare, NeedsBackup, IsOversized and Bulk members of the Status slice now run on the v2 driver; only GetStatusAsync stays pending. Pages touched: `behaviors/status-diff.md`, `index.md`, `log.md`.

## [2026-12-11] update | phase 3 review fixes

`behaviors/catalog-save.md` gains BHV-CATALOG-060: the D-01 byte comparison is repeated after the overlap check, right before the first write, and the safety copy is cut from the bytes that comparison read, so a hand edit saved while a slow layout check runs is refused and survives. SPEC.md's F3 limit now names that second comparison. BHV-CATALOG-061: the writer applies the loader's entry rules (id, duplicate, display name, save folder) and refuses with the new `CatalogInvalidEntry` code before any write. BHV-CATALOG-062 to 064: a cancel after the catalog is replaced no longer aborts the bookkeeping, a cancelled write deletes its temp, and a cancelled reload restores the previous baseline. BHV-CATALOG-065 and 066: the owner amended D-03, so the safety copy is made once per adopted on-disk version instead of once per session; a reload that finds the session's own bytes keeps the `.bak`. SPEC.md and `docs/DECISIONS.md` carry the amendment. BHV-LAYOUT-019 on `behaviors/layout-overlap.md`: a save that adds or changes a game checks the whole set, so a new archive folder that overlaps an unchanged game's save folder is refused. BHV-LAYOUT-020: a `\\?\` path with a `.` or `..` segment is Unknown instead of being judged lexically. `pitfalls/final-paths-on-windows.md` records the accepted limit that a DNS name or LAN address of this machine is not recognised as loopback (review IN-04). BHV-CATALOG-067 on `behaviors/catalog-load.md`: an illegal command-line path loads as unreadable instead of throwing at startup. BHV-CATALOG-059 now proves the size check by making the file unreadable instead of timing the load. Pages touched: `behaviors/catalog-save.md`, `behaviors/catalog-load.md`, `behaviors/layout-overlap.md`, `pitfalls/final-paths-on-windows.md`, `index.md`, `log.md`.

## [2026-12-10] create | layout overlap and single instance

New pages `behaviors/layout-overlap.md` (BHV-LAYOUT-001 to 018: the overlap verdicts on resolved paths, the spellings, the time limit and the per-volume slow mark, and where the rule applies at load and at save) and `behaviors/single-instance.md` (BHV-INSTANCE-001 to 007: the per-user Global mutex, its survival of a garbage collection, access denied as running, and the open-catalog marker). The Windows spellings are proven in App tests on the real canonicalizer; the junction and `subst` cases ran on the dev host, the 8.3 and loopback cases skip there with `platform: windows-paths`. `pitfalls/final-paths-on-windows.md` now lists its proving IDs in `verified_by`, and `pitfalls/overlapping-backup-and-save-folders.md` links the new layout page. Pages touched: `behaviors/layout-overlap.md`, `behaviors/single-instance.md`, `pitfalls/final-paths-on-windows.md`, `pitfalls/overlapping-backup-and-save-folders.md`, `index.md`, `log.md`.

## [2026-12-10] update | catalog writer rules and load limits tested

`behaviors/catalog-save.md` gains BHV-CATALOG-039 to 053 and 058, the Core tests for the writer rules: the changed-on-disk refusal and reload (D-01, D-02), the per-session `.bak` (D-03 to D-05, including the fault and crash sequences), the damaged-entry block and its order after D-01 (D-06), the malformed session (D-07) and the CAT-05 edge cases. `behaviors/catalog-load.md` gains BHV-CATALOG-054 to 057 and 059: the missing folder, the resolve time limit, entry lines under a BOM and comments, and the size check before the read. `invariants/absent-versus-malformed-catalog.md` has a v2 paragraph on them and the new IDs in `verified_by`. Pages touched: `behaviors/catalog-save.md`, `behaviors/catalog-load.md`, `invariants/absent-versus-malformed-catalog.md`, `index.md`, `log.md`.

## [2026-12-10] update | catalog save on v2

The Catalog slice now runs on the v2 driver with nothing pending. `behaviors/catalog-save.md` says how v2 reads the opaque stamp: it is the session that did the load, and a save on it is refused with `CatalogChangedExternally` when the file no longer holds the bytes that session read (D-01, D-02). A null stamp opens one session per path at the first such save, and a save refused because the file changed is repeated once on the reloaded session. BHV-CATALOG-022 to 024, 027 and 029 each name the v2 mechanism. Pages touched: `behaviors/catalog-save.md`, `log.md`.

## [2026-12-10] create | final paths on Windows

New page `pitfalls/final-paths-on-windows.md`. It is written from spike 02, which ran the shipped `WindowsPathCanonicalizer` against junction, `subst`, volume GUID, loopback and dead-share spellings on NTFS. Two findings matter for the overlap rule. Link-based spellings only compare right after resolution, and a dead share blocked one resolve for 21 s, so every check runs behind a time limit. Pages touched: `pitfalls/final-paths-on-windows.md`, `index.md`, `log.md`.

## [2026-12-10] create | folder swap on Windows

New page `pitfalls/folder-swap-on-windows.md`. It is written from the restore swap spike of 2026-12-10, which ran the swap through the v2 `PhysicalFileOperations` on NTFS and recorded the HResults Windows returns. Two findings matter for Phase 5. A held file makes a folder move fail with `0x80070005` whatever its share mode, so a retry keyed on sharing violations never fires. A tree delete that fails part-way leaves a half-deleted folder. Pages touched: `pitfalls/folder-swap-on-windows.md`, `index.md`, `log.md`.

## [2026-12-10] create | build enforcement

New page `behaviors/build-enforcement.md` with BHV-BUILD-001, a registry call in any v2 project fails the build, proven by `ApiBanFixtureTests.A_registry_call_fails_the_build` (the Registry row left the fixture theory and became its own fact carrying the Behavior trait). `invariants/no-registry.md` now lists BHV-BUILD-001 in `verified_by`, which ends the lint warning it carried since phase 1, and its v2 paragraph says how the ban is proven. Pages touched: `behaviors/build-enforcement.md`, `invariants/no-registry.md`, `index.md`, `log.md`.

## [2026-12-10] update | v1 moved to legacy

The v1 app moved from `src/SavegameBunker` to `legacy/SavegameBunker` with every file an exact rename, and the fixture generator moved from `tests/SavegameBunker.FixtureGen` to `legacy/SavegameBunker.FixtureGen`, because it builds only against v1. `concepts/fixture-corpus.md` and the fixture corpus README now name the new generator path. The v1 unit-test project `tests/SavegameBunker.Tests` was deleted: its inventory is recorded in `behaviors/unmapped-v1-tests.md` and the V1 baseline. The `@v1.0.2` source references on the behaviour pages keep the old paths on purpose, since they name files as the tag holds them. Pages touched: `concepts/fixture-corpus.md`, `log.md`.

## [2026-12-10] update | shared-folder note removed

The owner replaced the known-games table with a larger import and decided the table carries no shared save folders. The Add Game dialog's shared-folder note had nothing left to name, so it and its two strings were removed: `behaviors/ui-dialogs.md` (BHV-UI-042) keeps the v1 record and is now `deferred` with the decision, and `behaviors/ui-acceptance-script.md` (UIA-037) drops the shared-title step. The scan still skips shared templates, and a test asserts the shipped table has none. Pages touched: `behaviors/ui-dialogs.md`, `behaviors/ui-acceptance-script.md`, `log.md`.

## [2026-12-09] review | AppData outside the profile

`behaviors/path-resolution.md` (BHV-PATHS-017) now says the longest-root test skips with `platform: known-folder` on a machine that redirects AppData out of the user profile, as BHV-PATHS-025 already does for Documents. The test previously asserted the redirect away with a bare prefix check, which also accepted a sibling profile such as `Player2` next to `Player`; the shared guard now compares by relative path. Pages touched: `behaviors/path-resolution.md`, `log.md`.

## [2026-12-09] review | temp root sweep wiring

Iteration 2 of the phase 1 code review found that `TempRoot.SweepStale` had no caller, so the "removes old folders on a later run" sentence in `concepts/layout-generators.md` described a sweep that never ran. The first `TempRoot.Create` in each test process now runs it over folders older than six hours, and the page says so. Pages touched: `concepts/layout-generators.md`, `log.md`.

## [2026-12-09] update | no-registry enforcement

Recorded on `invariants/no-registry.md` that v2 enforces the invariant at build time: ARCH-04 now also bans `Microsoft.Win32.Registry` and `Microsoft.Win32.RegistryKey` in every v2 project. The page keeps an empty `verified_by`, and the lint its warning, until Phase 2 adds the ban, because no behaviour test can show a registry read did not happen. Pages touched: `invariants/no-registry.md`, `log.md`.

## [2026-12-09] update | phase 1 pages out of draft

Set `status: stable` and `last_verified: 2026-12-09` on `index.md`, `behaviors/feature-inventory.md`, `behaviors/ui-acceptance-script.md` and `behaviors/unmapped-v1-tests.md`. They were drafts while the phase 1 merges filled them; the exit gate passed with every class ingested and every page indexed, and the owner approved the feature inventory and the UI acceptance script at the phase 1 sign-off. Pages touched: `index.md`, `behaviors/feature-inventory.md`, `behaviors/ui-acceptance-script.md`, `behaviors/unmapped-v1-tests.md`, `log.md`.

## [2026-12-09] review | phase 1 code review fixes

The phase 1 code review (24 findings, all fixed; `01-REVIEW-FIX.md` of phase 1) changed three pages. `behaviors/status-comparison.md` (BHV-STATUS-004) now requires an elapsed span for a changed-since-backup verdict and none for any other verdict; `behaviors/backup-archive.md` (BHV-BACKUP-013, BHV-BACKUP-022) requires a refused second backup to fail with no second archive, and a same-second archive to avoid the plain timestamp name. `concepts/layout-generators.md` now says the TempRoot sweep removes only folders shaped like a TempRoot and the path-taking generators also refuse a path that runs through a link inside the root, and it records `TransientSharingViolation` as kept for UD-3. Pages touched: `behaviors/status-comparison.md`, `behaviors/backup-archive.md`, `concepts/layout-generators.md`, `log.md`.

## [2026-12-09] lint | phase 1 exit gate passed

Set `ExitGatePassed = $true` in `scripts/test-vocabulary.psd1`. The full solution ran in Release with TRX, the skip gate passed with an empty allowance (`pendingAllowedSlices` stays `[]`) and `lint-wiki.ps1 -ExitGate on` reported 0 errors, so the deferred rules (missing tests, unknown trait IDs, `@v1.0.2` files, pending class sections, uncovered features) are errors from now on. All 46 v1 test classes are `Status: ingested`, the tag `v1.0.2` is unchanged and `src/` plus `tests/SavegameBunker.Tests` differ from it by the one `InternalsVisibleTo` line. `WIKI-SCHEMA.md`, the planning draft of the schema, was compared with `about.md` and the wiki section of `CLAUDE.md`, found fully carried and removed; remaining references point at `about.md`. Pages touched: `log.md`.

## [2026-12-09] update | citations in layout generators

Rewrote the 16 bare-filename `@v1.0.2` citations in `concepts/layout-generators.md` (for example `ReparseFile.cs@v1.0.2`) as the full repository paths that exist at the tag, which the exit-gate lint reports as errors. Corrected the row for a save folder that is itself a directory symlink: it said the folder follows "the same link rules" as the subfolders, but `DirectoryWalk.ForEachFile` checks every subfolder with `IsLinkDirectory` and begins at the save folder without checking it (`src/SavegameBunker/Services/DirectoryWalk.cs#L186-L190@v1.0.2`), so v1 reads a linked save folder through, the limit OD17 leaves to v2 (`concepts/reparse-points.md`). Added `merge` and `review` to the ops list of `about.md`, which the log already used. Pages touched: `concepts/layout-generators.md`, `about.md`, `log.md`.

## [2026-12-09] merge | wave 6 returns

Applied the returns files of plans 01-19 and 01-20 to `index.md`, this log, `behaviors/unmapped-v1-tests.md` and the
`verified_by` lists of five invariants (`returns/01-19-returns.md`, `returns/01-20-returns.md`). 19 index lines were added (nine cases,
eight pitfall, one behavior and one concept page, and the `## cases` section that held no entry before). The last pending class,
`ServiceContractTests`, was set to `Status: ingested`, so all 46 classes are ingested. Verified with
`check-returns-merged.ps1 -Merger 01-21`. Pages touched: `index.md`, `log.md`, `behaviors/unmapped-v1-tests.md`,
`invariants/no-silent-failure.md`, `invariants/absent-versus-malformed-catalog.md`, `invariants/untrusted-archive-limits.md`,
`invariants/save-folder-never-half-written.md` and `invariants/destination-is-the-users-choice.md`.

## [2026-12-09] ingest | ServiceContractTests.cs@v1.0.2

Ported the two behavioural `ServiceContractTests` as `RobustnessContract` (BHV-ROBUST-001 to 020): the hostile-input pass became per-slice tests over strings, catalogs, folders and archives that return an outcome and leave everything outside the save and backup folders unchanged, and the failed-backup test became BHV-ROBUST-011. New tests with no v1 counterpart hold `DeleteArchive` (012, 013, the gap plan 01-16 reported), a restore into an unusable save template (017), the `hostile-names.zip` restore (019) and archives that cannot be extracted as they stand (020: duplicate names, `case-pair.zip`, `empty.zip`). The reflection test of the public surface is listed as `impl-detail`. A game id absent from the catalog is not tested: the neutral outcomes have no code for it and v1 never receives an id. Observed v1 outcomes: the hostile archive fails as `ArchiveUnreadable` because `a.` and `a ` both extract to `a`, and v1 removes its staging folder; the dictionary at `BackupService.cs#L689@v1.0.2` that commit 030053d says tolerates duplicate names still throws on one, but only after an extraction that a duplicate name already stops.

## [2026-12-09] review | V1Driver message mapping

Reviewed every message-producing line of the v1 services against `v1.0.2` and wrote `concepts/v1-driver-mapping.md` (67 rows plus the eight bulk-sentence rules). All cited source lines held their messages; two citation faults were fixed in the driver (the bulk rules had no line numbers, the left-out note cited the signature). A run of the whole V1 suite with a temporary log in the matching engine recorded which rule each of 107 messages matched, none twice. Rules no contract test reaches, and the three OD1 backup texts that stay unmapped on purpose, are listed on the page.

## [2026-12-08] ingest | v1 fix history@v1.0.2

Read the 61 commits whose subject starts with fix at tag v1.0.2, the retrospective, the concerns map, both phase reviews with their fix report and dispositions, and both UAT files. Wrote `cases/README.md`, a ledger with one row per fix commit and the page that now holds its knowledge, and eight case pages for the defects with user-visible impact or a diagnosis that went long or wrong first: `cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md`, `cases/2026-11-20-restore-picker-delete-confirmation-hidden.md`, `cases/2026-11-18-save-subfolders-silently-left-out.md`, `cases/2026-11-18-restore-deleted-the-games-own-archives.md`, `cases/2026-11-18-archive-name-in-the-users-calendar.md`, `cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md`, `cases/2026-11-17-incomplete-walk-verified-clean.md` and `cases/2026-11-17-torn-file-passed-verification.md`. Pages touched: the nine new pages.

## [2026-12-08] create | pitfalls from v1 history

Created eight pitfall pages from the fix ledger, the retrospective, the concerns map and the phase reviews: the six the plan names (`pitfalls/onedrive-known-folder-move.md`, `pitfalls/reparse-points-in-save-folders.md`, `pitfalls/zip-entry-names.md`, `pitfalls/same-second-archive-names.md`, `pitfalls/hand-edited-json.md`, `pitfalls/files-locked-during-backup.md`) and two more for classes with several fixes (`pitfalls/overlapping-backup-and-save-folders.md`, `pitfalls/verification-must-be-independent.md`). Each follows the pitfall template with a Rebuild checklist and names the BHV IDs that guard it. The ledger rows now point at the pitfalls and the case pages gained links to them. One finding is recorded in `pitfalls/zip-entry-names.md`: the subject of `030053d` says duplicate entry names are tolerated, but its diff does not change the expected-set dictionary and line 689 of `BackupService.cs` at v1.0.2 still throws on a duplicate. Pages touched: the eight new pitfall pages, `cases/README.md` and the eight case pages.

## [2026-12-08] create | UI acceptance script

Created `behaviors/ui-acceptance-script.md`: 53 items (UIA-001 to UIA-053) that together cover all 43 active rows of the feature inventory, ordered as a tester walks them (startup, games list file, status, backup, bulk runs, restore, scan and add game, dialogs, scaling and theme). Each item states its own precondition, describes its steps by function and takes the v1 strings at `v1.0.2` as the starting expected text; the busy-gating items name the running operation and the disabled actions. The three deferred functions have no item. Derived from the prose blocks of `behaviors/ui-main-window.md` and `behaviors/ui-dialogs.md` and from the v1 UAT files. Also pointed 20 rows of `behaviors/feature-inventory.md` at the engine pages that now exist. Pages touched: `behaviors/ui-acceptance-script.md` (new), `behaviors/feature-inventory.md`, `index.md`, `log.md`.

## [2026-12-08] merge | wave 5 returns

Applied the returns files of plans 01-09, 01-13, 01-14, 01-16 and 01-24 to `index.md`, this log, `behaviors/unmapped-v1-tests.md`
and the `verified_by` lists of seven invariants (`returns/01-09-returns.md`, `returns/01-13-returns.md`,
`returns/01-14-returns.md`, `returns/01-16-returns.md`, `returns/01-24-returns.md`). 24 index lines were added (two catalog,
two backup, three restore and five pitfall pages, six concept pages and six source pages). 37 classes were set to
`Status: ingested` (`GameCatalogTests`, `BackupServiceTests`, `RestoreServiceTests` and the 34 view-model, coordinator and leaf
classes); only `ServiceContractTests` stays pending until plan 01-20. Verified with `check-returns-merged.ps1 -Merger 01-18`.
Pages touched: `index.md`, `log.md`, `behaviors/unmapped-v1-tests.md`, `invariants/absent-versus-malformed-catalog.md`,
`invariants/destination-is-the-users-choice.md`, `invariants/links-are-never-followed.md`, `invariants/no-silent-failure.md`,
`invariants/restore-ordering.md`, `invariants/save-folder-never-half-written.md`, `invariants/untrusted-archive-limits.md`.

## [2026-12-08] ingest | GameCatalogTests.cs@v1.0.2

Ported 30 of the 31 `GameCatalogTests` through `ICatalogDriver` as `CatalogContract` methods (BHV-CATALOG-001 to 030), and added eight tests with no v1 counterpart (BHV-CATALOG-031 to 038): one per fixture catalog (`comments`, `trailing-commas`, `forward-slashes`, `malformed`, `empty-games`) so the corpus has a consumer, a catalog that cannot be read (`Unreadable`), and an entry without an id or without a display name. The one v1 test not ported, `Shipped_games_json_is_the_same_empty_seed_template_a_fresh_run_would_write`, pins a build-output file and is listed as implementation detail. The driver surface grew by `DefaultCatalogPath`, the engine's own report on a fatal load and on a save outcome, and the problem kinds `MissingId` and `NullEntry`, because ported assertions read them. The "file changed on disk" test sets the other writer's file time explicitly instead of sleeping 20 ms. Pages touched: `behaviors/catalog-load.md`, `behaviors/catalog-save.md` (both new). The class is ingested.

## [2026-12-08] ingest | BackupServiceTests.cs lines 757-1626@v1.0.2

Ported the second half of the backup slice through `IBackupDriver`: 40 of the 42 `BackupServiceTests` declared at lines 757 to 1626 became `BackupLayoutContract` methods (BHV-BACKUP-101 to 127), and the two rename-limit tests are listed as implementation detail, which with the 37 handled by plan 01-10 accounts for all 79 methods of the class. `IBackupDriver` gained `ComputeSaveDataSizeAsync` and `TryGetAvailableFreeSpace`. The overlap block is the OD1 change: six contract tests (BHV-BACKUP-122 to 127, some with theory cases) assert the v2 expectation that a backup in an overlapping layout fails with `LayoutOverlap`, writes nothing and leaves every existing file byte-identical, and are skipped on V1 with `decision:OD1`; their entries record what v1 did. The safety-archive writing half of line 757 is tagged OD15 (BHV-BACKUP-102). The `Backup` next to `Backups` layout is a decision-free test that backs up normally (BHV-BACKUP-121). Pages touched: `behaviors/backup-size-and-progress.md` (new), `behaviors/backup-overlap.md` (new). Class `BackupServiceTests` is now fully accounted for.

## [2026-12-08] ingest | RestoreServiceTests.cs@v1.0.2

Ported all 37 `RestoreServiceTests` through `IRestoreDriver` as `RestoreContract` methods (BHV-RESTORE-001 to 037), and added four tests with no v1 counterpart: two edges of the archive limits (BHV-RESTORE-038 and 039) and the two OD17 tests for the suspected v1 defects (BHV-RESTORE-040 and 041). `IRestoreDriver` gained a `ArchiveNotInBackupFolder` failure code and `RestoreOutcome` gained `Subject` and `Detail`. `V1Driver.Restore` records every question with its answer, so a declined restore is the only way to `Declined`, and maps every v1 restore failure text through a table that fails closed. Decision tags: OD13 on 002 (with OD20), 005 and 025, OD15 on 003 and 012 (012 also OD8), OD1 on 036 and 037, OD17 on 040 and 041; every one asserts the v2 expectation and is skipped on V1. The 100,001-file and 33.75 GiB limits are asserted end to end through a restore, with the size built as a central directory that declares sizes and holds no data. The class `RestoreServiceTests` is fully accounted for. Pages touched: `behaviors/restore-swap.md` (new), `behaviors/restore-safety-backup.md` (new), `behaviors/restore-limits.md` (new).

## [2026-12-08] ingest | view-model and coordinator tests@v1.0.2

Listed all 325 methods of the 22 view-model, coordinator and dialog test classes as unmapped rows with a reason and the BHV-UI or engine block that holds the rule; none is ported. Where one reason and one pointer fit a whole class the row is `Class.*` with the inventory count (ScanHitRowViewModelTests, AboutDialogViewModelTests, MainViewModelStartupHealthTests, AddGameFlowTests). Four prose blocks were added for rules no block held (BHV-UI-058 to 061: row note precedence, the stored form of a picked backup folder, edits refused while the games list cannot be trusted, the plain-language crash report), and nine existing blocks gained the detail a test pinned (BHV-UI-003, 011, 012, 013, 026, 038, 043, 046, 049). One engine gap is reported to plan 01-20: `BackupService.DeleteArchive` has no contract test. Pages touched: `behaviors/ui-main-window.md`, `behaviors/ui-dialogs.md`.

## [2026-12-08] create | UI pitfalls

Created five pitfall pages distilled from the view-model tests, v1 commits and the retrospective: `pitfalls/ui-busy-gating.md`, `pitfalls/ui-progress-on-the-thread-pool.md`, `pitfalls/ui-readonly-grid-bindings.md`, `pitfalls/ui-dialog-thread-marshalling.md` and `pitfalls/ui-silent-resource-failures.md`. Each follows the pitfall template with a Rebuild checklist and names the BHV-UI blocks that guard it. Pages touched: the five new pages.

## [2026-12-08] create | source summaries

Created six pages under `sources/`, one per external reference the wiki relies on: `sources/karpathy-llm-wiki.md`, `sources/okf-frontmatter.md` and `sources/keystone-wiki.md` (the origin of the wiki's shape, each linking to `about.md`), `sources/dotnet-zip-and-file-apis.md` and `sources/windows-reparse-points-and-cloud-files.md` (each linked from `concepts/archive-layout.md` and `concepts/reparse-points.md` respectively) and `sources/ludusavi.md` (peer precedent, cited by no page as a source). Each gives its URL or says none is recorded, when it was consulted, a summary in the wiki's own words and what the wiki took from it. Pages touched: the six new source pages, with a link added to each of `concepts/archive-layout.md` and `concepts/reparse-points.md`.

## [2026-12-08] create | concept pages

Created six concept pages that the behaviour pages and the other returns point at: `concepts/archive-naming.md` (name format, the `-pre-restore`, `-partial` and `-N` suffixes, the 100-name collision ladder, how a name is read back, notes for OD8, OD12 and OD15), `concepts/archive-layout.md` (files at the archive root, no directory entries, entry times, what the walk leaves out, verification, the OD12 manifest folder), `concepts/reparse-points.md` (junction, symlink and OneDrive placeholder, the `LinkTarget` test, and the two limits of the rule that OD17 leaves to v2), `concepts/known-folders.md` (the two pseudo-variables, their resolution and the longest-match conversion back), `concepts/threading-and-progress.md` (v1's threading arrangement and the test host without a synchronization context) and `concepts/wall-clock-comparison.md` (the eight-step verdict rule and the restored-archive hint). All cite v1 code at `v1.0.2`. Pages touched: the six new concept pages.

## [2026-12-08] merge | wave 4 returns

Applied the returns files of plans 01-10, 01-11, 01-12 and 01-15 to `index.md`, this log, `behaviors/unmapped-v1-tests.md`
and the `verified_by` lists of three invariants (`returns/01-10-returns.md`, `returns/01-11-returns.md`,
`returns/01-12-returns.md`, `returns/01-15-returns.md`). `KnownGamesScannerTests`, `BackupComparerTests`,
`SaveStatusScannerTests` and `BulkRunRulesTests` now read `Status: ingested`; `BackupServiceTests` stays pending with its four
`DescribeVerificationFailure_*` rows until the second half of the class is ingested. Verified with
`check-returns-merged.ps1 -Merger 01-17`. Pages touched: `index.md`, `log.md`, `behaviors/unmapped-v1-tests.md`,
`invariants/partial-archive-is-named.md`, `invariants/links-are-never-followed.md`, `invariants/no-silent-failure.md`.

## [2026-12-08] ingest | BackupServiceTests.cs lines 78-756@v1.0.2

Ported the first half of the backup slice through `IBackupDriver`: 33 of the 37 `BackupServiceTests` declared at lines 78 to 737 became `BackupContract` methods (BHV-BACKUP-001 to 033), and the four `DescribeVerificationFailure_*` tests are listed as implementation detail. One new test, BHV-BACKUP-034, asserts the OD8 expectation that a backup of unchanged saves reuses the newest archive; it is skipped on V1 with `decision:OD8`. Archive contents are asserted as entry-name sets that ignore `.savegamebunker/` (OD12). Pages touched: `behaviors/backup-archive.md` (new), `behaviors/backup-listing.md` (new). The class stays pending until the second half (lines 757 and later) is ingested.

## [2026-12-08] ingest | KnownGamesScannerTests.cs@v1.0.2

Ported all 22 `KnownGamesScannerTests` through `IScanDriver` as `ScanContract` methods (BHV-SCAN-001 to 022); none is listed as unmapped. Tables are built under the test's own temp folder, so no real known-games table or save folder is read. Results compare as sets of game ids, except the two display-name orders the window shows (BHV-SCAN-003 and 012), which keep their order and use ids that sort opposite to the display names. Pages touched: `behaviors/known-games-scan.md` (new). The class is ingested.

## [2026-12-08] create | feature inventory

Created `behaviors/feature-inventory.md`: 46 rows (FI-001 to FI-046) naming each user-visible v1 function by what it does, with the controls and shortcuts that reach it cited at `v1.0.2`. High Contrast support, screen-reader support and Alt access keys are listed with the status `deferred (2026-12-07)`. Pages touched: `behaviors/feature-inventory.md` (new).

## [2026-12-08] create | UI behaviour prose blocks

Created `behaviors/ui-main-window.md` (BHV-UI-001 to 036) and `behaviors/ui-dialogs.md` (BHV-UI-037 to 057): 57 prose blocks for the v1 behaviour that no engine test can hold, each with Given, When, Then, Evidence and v2 coverage, quoting the v1 strings at `v1.0.2`. Three blocks (High Contrast, screen-reader names, Alt access keys) carry the coverage `deferred (..., 2026-12-07)`. Every feature-inventory row now links the blocks that describe it. Two points where v1's code differs from its SPEC or ships dead wording are recorded in the blocks (BHV-UI-005, BHV-UI-043). Pages touched: `behaviors/ui-main-window.md` (new), `behaviors/ui-dialogs.md` (new), `behaviors/feature-inventory.md`.

## [2026-12-08] ingest | BackupComparerTests, SaveStatusScannerTests, BulkRunRulesTests@v1.0.2

Ported 41 of the 42 tests of the three classes through `IStatusDriver` as `StatusContract` methods (BHV-STATUS-001 to 041): all 18 `BackupComparerTests` as a pure truth table over `Compare`, 13 of the 14 `SaveStatusScannerTests` through `GetStatusAsync` and the pure `IsOversized` member, and all 10 `BulkRunRulesTests` through `NeedsBackup`, the two target selections and the two closing-outcome members. The one test not ported, `FormatSkippedList_names_five_and_counts_the_rest`, pins v1's wording of a skipped-path list and is listed as implementation detail. The `NeedsBackup` theory gains a `LastBackupPartial` row that v1's own theory lacked, and loses its transient "checking" row, which has no driver kind. One v1 assertion has no counterpart: the scan's error text is not null (implied by the path-error kind). Pages touched: `behaviors/status-comparison.md`, `behaviors/save-status-scan.md`, `behaviors/bulk-runs.md` (all new). The three classes are ingested.

## [2026-12-08] ingest | PathResolverTests, IdSlugTests, PathCompareTests@v1.0.2

Ported the whole Paths slice of v1 through `IPathsDriver`: 26 `PathResolverTests` (BHV-PATHS-001 to 026),
3 `PathCompareTests` (BHV-PATHS-027 to 029) and 7 `IdSlugTests` (BHV-IDS-001 to 007) became
`PathsContract` methods. `SizeFormatTests` (1) is listed in `behaviors/unmapped-v1-tests.md` as a
leaf copy; all four class sections read `Status: ingested`. Pages touched: `behaviors/path-resolution.md`,
`behaviors/game-ids.md` (new), `behaviors/unmapped-v1-tests.md`, `index.md`.

## [2026-12-08] merge | wave 3 returns

Applied the returns files of plans 01-03, 01-04, 01-05, 01-06 and 01-07 to `index.md` and this log
(`returns/01-03-returns.md` through `returns/01-07-returns.md`). Their Unmapped rows and Invariant links
sections were empty, so `behaviors/unmapped-v1-tests.md` and the `verified_by` lists did not change.
Verified with `check-returns-merged.ps1 -Merger 01-08`. Pages touched: `index.md`, `log.md`.

## [2026-12-08] create | layout generators

Created `concepts/layout-generators.md`: one row per generator in `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs` with the v1 risk it reproduces and its capability probe, plus the two known gaps (OneDrive placeholder UD-2, writer-open versus `FileShare.Read` UD-3).

## [2026-12-08] create | unmapped-v1-tests skeleton

Created `behaviors/unmapped-v1-tests.md`: one `Status: pending` section for each of the 46 v1.0.2 test classes (676 methods), generated from `scripts/inventory-v1-tests.ps1`. Port plans fill the rows and set their classes ingested.

## [2026-12-08] ingest | v1.0.2 test baseline

Recorded the real result of the v1 suite at tag `v1.0.2` (commit `2eebb47`, .NET SDK 10.0.404) in `behaviors/v1-baseline.md`: 676 test methods, 782 results (Theory rows), all Passed, none Failed or Skipped. Pages touched: `behaviors/v1-baseline.md` (new).

## [2026-12-08] create | invariants from SPEC and DECISIONS

Created nine invariant pages from `SPEC.md`, `docs/DECISIONS.md` and the code at `v1.0.2`: `restore-ordering`, `save-folder-never-half-written`, `partial-archive-is-named`, `links-are-never-followed`, `absent-versus-malformed-catalog`, `destination-is-the-users-choice`, `no-silent-failure`, `untrusted-archive-limits` and `no-registry`. Each states the promise, why it exists, the failure modes it guards against, the v1 behaviour with `@v1.0.2` line citations and, where a decision changes it, the v2 change (OD1, OD8, OD12, OD13, OD15, OD17, OD20). `verified_by` is empty until the port plans' invariant links are merged.

## [2026-12-08] create | fixture corpus

Created `concepts/fixture-corpus.md`: one row per fixture under `tests/SavegameBunker.Acceptance/Fixtures` (six archives written by v1's own `BackupService`, four crafted archives, five catalogs) with how it was made and what it proves for v2, the hash manifest and binary-marking rules, and the rule that the corpus changes only by a deliberate decision. The corpus is the work of plan 01-07.

## [2026-12-08] ingest | PathResolverTests.cs@v1.0.2 (tracer)

First behaviour ported end to end: `PathResolverTests.Forward_and_back_slashes_resolve_identically` became
`PathsContract.Forward_and_back_slashes_resolve_identically` (BHV-PATHS-001). Pages touched:
`behaviors/path-resolution.md` (new), `index.md` (new).
