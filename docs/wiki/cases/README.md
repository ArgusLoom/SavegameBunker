---
type: index
description: "Ledger of every v1 fix commit up to v1.0.2, with the page that now holds its knowledge, and the list of full case pages"
last_verified: 2026-12-08
status: stable
applies_to: v1
---

# v1 fix history

Every commit whose subject starts with `fix` in the history of tag `v1.0.2` has one row below, newest first (61 rows, counted with
`git log v1.0.2 --grep='^fix' --regexp-ignore-case`). The last column says where its knowledge now lives: a
pitfall page, a case page, a behaviour ID, or a one-line reason why the fix needs no page. A case
page exists only for a defect with user-visible impact, or one whose diagnosis took long or went wrong first (rule in
`CLAUDE.md`, section "The Wiki"). Most fixes are distilled into the checklist of a pitfall page instead.

Several subjects read "close N findings from the Nth review pass". Those commits bundle many unrelated fixes, so their
row names the destinations of the findings that carry a rule; the one-line fixes inside them (comment corrections,
unused usings, string moves) are not listed one by one. The texts of the numbered review passes are not in the repository;
only the commit messages are. The two phase reviews and their dispositions are cited from the pages that use them.

| Commit | Date | Subject | Knowledge now in |
|--------|------|---------|------------------|
| 2051ffb | 2026-11-25 | `fix(02): re-verify phase 02 gates and fix WR-01, WR-02, IN-01, snackbar overlap` | [Files locked during backup](../pitfalls/files-locked-during-backup.md); BHV-STATUS-024, BHV-UI-058 |
| 214f6ba | 2026-11-25 | `fix(01): end the skipped-path and not-backed-up warnings with a full stop (WR-05)` | too small: two warning sentences now end with a full stop; the wording is UI text and no engine rule depends on it |
| 30d8634 | 2026-11-25 | `fix(01): keep each game's backup warning in a bulk backup's closing message (WR-04)` | BHV-BACKUP-009, BHV-UI-009, BHV-UI-010; [Files locked during backup](../pitfalls/files-locked-during-backup.md) |
| be8169b | 2026-11-25 | `fix(01): re-scan and clear restore progress when a bulk restore loop throws (WR-03)` | [Busy gating](../pitfalls/ui-busy-gating.md) |
| e9e7c78 | 2026-11-25 | `fix(01): skip a folder whose listing fails midway instead of aborting the walk (WR-02)` | BHV-STATUS-024; [Files locked during backup](../pitfalls/files-locked-during-backup.md) |
| 8a0c1db | 2026-11-25 | `fix: close four findings from the sixteenth review pass` | [A partial archive is named](../invariants/partial-archive-is-named.md); BHV-STATUS-003, BHV-STATUS-032 |
| 8ad0cf8 | 2026-11-25 | `fix: close five findings from the fifteenth review pass` | BHV-STATUS-003, BHV-STATUS-004; [Same-second archive names](../pitfalls/same-second-archive-names.md) |
| 84e6292 | 2026-11-25 | `fix: close five findings from the fourteenth review pass` | [case: OneDrive folders skipped](2026-11-25-onedrive-cloud-folders-skipped-as-links.md); [Reparse points in save folders](../pitfalls/reparse-points-in-save-folders.md); [Files locked during backup](../pitfalls/files-locked-during-backup.md); BHV-BACKUP-011, BHV-STATUS-003 |
| 43c065b | 2026-11-25 | `fix: close six findings from the thirteenth review pass` | BHV-BACKUP-123; [Files locked during backup](../pitfalls/files-locked-during-backup.md); [ZIP entry names](../pitfalls/zip-entry-names.md); [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md) |
| 69b9cbf | 2026-11-25 | `fix: close four findings from the twelfth review pass` | BHV-BACKUP-106; [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md); [Files locked during backup](../pitfalls/files-locked-during-backup.md); [Same-second archive names](../pitfalls/same-second-archive-names.md) |
| 2b99d74 | 2026-11-25 | `fix: close three findings from the eleventh review pass` | [Busy gating](../pitfalls/ui-busy-gating.md); BHV-RESTORE-002 |
| b8dde53 | 2026-11-25 | `fix: close seven findings from the tenth review pass` | BHV-RESTORE-002; [Files locked during backup](../pitfalls/files-locked-during-backup.md); [Busy gating](../pitfalls/ui-busy-gating.md) |
| 4b1fa61 | 2026-11-25 | `fix: serialize catalog writes and close the ninth review pass` | BHV-CATALOG-029; [Hand-edited JSON](../pitfalls/hand-edited-json.md); [Busy gating](../pitfalls/ui-busy-gating.md) |
| b0741b3 | 2026-11-25 | `fix: close ten findings from the eighth review pass` | BHV-BACKUP-123; [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md); [Busy gating](../pitfalls/ui-busy-gating.md) |
| f8a03ed | 2026-11-25 | `fix: close five findings from the seventh review pass` | BHV-BACKUP-123; [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md); [Files locked during backup](../pitfalls/files-locked-during-backup.md) |
| f488d24 | 2026-11-24 | `fix: close three findings from the sixth review pass` | BHV-BACKUP-123; [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md); [Busy gating](../pitfalls/ui-busy-gating.md) |
| d5aae73 | 2026-11-24 | `fix: close five findings from the fifth review pass` | BHV-BACKUP-123, BHV-RESTORE-035; [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md); [Busy gating](../pitfalls/ui-busy-gating.md) |
| 68f2372 | 2026-11-24 | `fix: close five findings from the fourth review pass` | [case: subfolders silently left out](2026-11-18-save-subfolders-silently-left-out.md); [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md); [Busy gating](../pitfalls/ui-busy-gating.md) |
| 5c10aac | 2026-11-24 | `fix: close four nits from the third review pass` | [case: hidden delete confirmation](2026-11-20-restore-picker-delete-confirmation-hidden.md); [Dialog thread marshalling](../pitfalls/ui-dialog-thread-marshalling.md) |
| 8a4676d | 2026-11-24 | `fix: close six findings from the second review pass` | BHV-UI-024; [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md) |
| f5bcaf8 | 2026-11-24 | `fix: close nine review findings in backup exclusion, dialogs and bulk prep` | [case: subfolders silently left out](2026-11-18-save-subfolders-silently-left-out.md); [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md); [Dialog thread marshalling](../pitfalls/ui-dialog-thread-marshalling.md) |
| a64e387 | 2026-11-24 | `fix(ui): resolve Alt+B mnemonic collision between About and Back up` | BHV-UI-036 |
| 575f5ef | 2026-11-24 | `fix: close three post-v1.0 correctness/efficiency gaps found in review` | BHV-UI-019; [Same-second archive names](../pitfalls/same-second-archive-names.md) |
| f4a42d3 | 2026-11-24 | `fix(ui): shorten Back up/Restore/Backup folder toolbar labels` | too small: toolbar buttons renamed; the shipped strings are held in the UI acceptance script |
| aa1c78a | 2026-11-24 | `fix(02-18): capture.ps1 beats Windows' foreground-lock before every screen capture` | too small: screenshot capture script, a developer tool outside the app |
| 34e906f | 2026-11-24 | `fix(02-18): capture.ps1 Shot-07Statusbar raises the app window before cropping` | too small: screenshot capture script, a developer tool outside the app |
| 7e69555 | 2026-11-24 | `fix(02-17): capture.ps1 drives the restore picker, overflow menu and dialogs it opens` | too small: screenshot capture script, a developer tool outside the app |
| a5f546f | 2026-11-20 | `fix(02-17): capture.ps1 arithmetic arguments and DataItem row lookup` | too small: screenshot capture script, a developer tool outside the app |
| 0d9d45a | 2026-11-20 | `fix(ui): mute restore-picker row selection, fix delete-icon spacing` | too small: restore picker row colour and one margin, styling only |
| 1156099 | 2026-11-20 | `fix(dialogs): host the restore picker's delete confirmation in the picker window` | [case: hidden delete confirmation](2026-11-20-restore-picker-delete-confirmation-hidden.md) |
| 880442f | 2026-11-19 | `fix(ui): refresh + single-source the marketing screenshot` | too small: one column width and a refreshed marketing screenshot, layout only |
| 0e546ae | 2026-11-19 | `fix(02-03): demo-data.ps1 backtick-continuation parse failure` | too small: demo data script parse error, a developer tool outside the app |
| bbd6a4f | 2026-11-19 | `fix(help): fall back to GitHub Pages when the offline user guide is missing` | BHV-UI-052 |
| a3e858c | 2026-11-18 | `fix(backup): refuse to write an archive with nothing in it` | BHV-BACKUP-125, BHV-BACKUP-011; [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md) |
| 8b7bc70 | 2026-11-18 | `fix(paths): keep a drive root a root when turning a folder into a template` | BHV-PATHS-020, BHV-PATHS-029 |
| fb63563 | 2026-11-18 | `fix(bulk): guard Back up selected while it resolves its backup folder [ITEM-2,D-13]` | [Busy gating](../pitfalls/ui-busy-gating.md) |
| f04fdf3 | 2026-11-18 | `fix(startup): evaluate the unsecured-games prompt when it is armed after the first sweep [ITEM-1,D-13]` | BHV-UI-024 |
| 92fcc8b | 2026-11-18 | `fix(02-05): skip the readiness probe for drives that can never be suggested [ITEM-3,D-05]` | BHV-UI-003 |
| 995d9f7 | 2026-11-18 | `fix(02-01): refuse a save folder that holds the game's own archives [D-11]` | [case: restore deleted the archives](2026-11-18-restore-deleted-the-games-own-archives.md); BHV-RESTORE-034 |
| 34db26f | 2026-11-18 | `fix(02-01): archive the subfolders of a save folder inside the backup folder [D-10]` | [case: subfolders silently left out](2026-11-18-save-subfolders-silently-left-out.md); [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md) |
| 4b5ef8d | 2026-11-18 | `fix: say "1 file" in Find Games and take the text from the string resource` | too small: singular wording of one scan row string and moving it into the resource file |
| 7fa6e29 | 2026-11-18 | `fix: use the on-accent text brush for the selected picker row's safety tag` | too small: text brush of a tag on a selected picker row, styling only |
| ebc795c | 2026-11-18 | `fix: rescan the row when the restore picker is cancelled` | BHV-UI-004 |
| bfb2920 | 2026-11-18 | `fix: name backup archives with an invariant-culture timestamp` | [case: archive name in the user's calendar](2026-11-18-archive-name-in-the-users-calendar.md); BHV-BACKUP-002; [Same-second archive names](../pitfalls/same-second-archive-names.md) |
| 2591a6e | 2026-11-18 | `fix(ci): repair the release pipeline for tag runs` | too small: release workflow script (an awk variable and a rerun of release creation), CI and not product behaviour |
| 8d3569a | 2026-11-17 | `fix(01-04): show unreadable save-folder paths on the game's row [REF-04]` | BHV-UI-058, BHV-STATUS-028; [Files locked during backup](../pitfalls/files-locked-during-backup.md) |
| 1adf9cd | 2026-11-17 | `fix(01-04): report unreadable save-folder paths the way Backup does [REF-04]` | BHV-STATUS-028, BHV-STATUS-029, BHV-STATUS-030, BHV-STATUS-031; [Files locked during backup](../pitfalls/files-locked-during-backup.md) |
| 70e0458 | 2026-11-17 | `fix(01-03): name the rename-retry limit instead of reporting a disk error [REF-04]` | [case: collision deleted the archive](2026-11-17-same-second-collision-deleted-the-verified-archive.md); BHV-BACKUP-022; [Same-second archive names](../pitfalls/same-second-archive-names.md) |
| 030053d | 2026-11-17 | `fix(verify): tolerate duplicate zip entry names in verification` | [Archive layout](../concepts/archive-layout.md); [ZIP entry names](../pitfalls/zip-entry-names.md); [Verification must be independent](../pitfalls/verification-must-be-independent.md) |
| e40fd20 | 2026-11-17 | `fix(walk): report skipped paths relative so verification can exclude them` | BHV-BACKUP-008; [ZIP entry names](../pitfalls/zip-entry-names.md); [Verification must be independent](../pitfalls/verification-must-be-independent.md) |
| 72e8be7 | 2026-11-17 | `fix(restore): require the archive to lie under <backupRoot>/<gameId> (audit A11)` | too small: a guard against a future caller pointing restore at a zip outside the game's archive folder; the commit names no current caller and no test pins it |
| 578badb | 2026-11-17 | `fix(catalog): name the real cause when a Known Folder cannot be resolved (audit A10)` | BHV-PATHS-007; [OneDrive Known Folder Move](../pitfalls/onedrive-known-folder-move.md) |
| d742409 | 2026-11-17 | `fix(vm): clear RestoredArchiveTakenAt on the UI thread in the bulk-backup loop (audit A9)` | [Progress on the thread pool](../pitfalls/ui-progress-on-the-thread-pool.md) |
| e320396 | 2026-11-17 | `fix(catalog): wrap the post-save stamp read so it cannot escape an async-void path (audit A8)` | BHV-CATALOG-022; [Hand-edited JSON](../pitfalls/hand-edited-json.md) |
| 4132c95 | 2026-11-17 | `fix(catalog): reuse the Move fallback when File.Replace races an external delete (audit A7)` | BHV-CATALOG-027; [Hand-edited JSON](../pitfalls/hand-edited-json.md) |
| 9938fde | 2026-11-17 | `fix(restore): surface the real post-swap exception and clean up the temp dir when the old save is back (audit A6)` | BHV-RESTORE-019, BHV-RESTORE-020 |
| bee817b | 2026-11-17 | `fix(backup): guard per-file length read in the archive listing (audit A5)` | BHV-BACKUP-031; [Files locked during backup](../pitfalls/files-locked-during-backup.md) |
| 89de244 | 2026-11-17 | `fix(backup): collision-safe final archive naming instead of deleting the verified archive (audit A4)` | [case: collision deleted the archive](2026-11-17-same-second-collision-deleted-the-verified-archive.md); BHV-BACKUP-022; [Same-second archive names](../pitfalls/same-second-archive-names.md) |
| b10d3fa | 2026-11-17 | `fix(backup): verify per-file SHA-256 so torn mid-write files fail verification (audit A3)` | [case: torn file passed verification](2026-11-17-torn-file-passed-verification.md); BHV-RESTORE-017; [Verification must be independent](../pitfalls/verification-must-be-independent.md) |
| 61a8a6e | 2026-11-17 | `fix(backup): skip an unreadable file with a warning instead of aborting the whole backup (audit A2)` | [case: incomplete walk verified clean](2026-11-17-incomplete-walk-verified-clean.md); BHV-BACKUP-008; [Files locked during backup](../pitfalls/files-locked-during-backup.md) |
| 5c94f3c | 2026-11-17 | `fix(backup): surface incomplete walks as a warning instead of silently verifying a possibly-incomplete archive (audit A1)` | [case: incomplete walk verified clean](2026-11-17-incomplete-walk-verified-clean.md); BHV-BACKUP-009; [Files locked during backup](../pitfalls/files-locked-during-backup.md); [Verification must be independent](../pitfalls/verification-must-be-independent.md) |

## Case pages

- [OneDrive cloud folders were skipped as if they were links](2026-11-25-onedrive-cloud-folders-skipped-as-links.md): OneDrive cloud folders were skipped as if they were links
- [The restore picker's delete confirmation was hidden behind the picker](2026-11-20-restore-picker-delete-confirmation-hidden.md): The restore picker's delete confirmation was hidden behind the picker
- [Save subfolders were silently left out of a backup](2026-11-18-save-subfolders-silently-left-out.md): Save subfolders were silently left out of a backup
- [Restore could delete the archives it restores from](2026-11-18-restore-deleted-the-games-own-archives.md): Restore could delete the archives it restores from
- [The archive name was written in the user's calendar](2026-11-18-archive-name-in-the-users-calendar.md): The archive name was written in the user's calendar
- [A name collision made the backup destroy its own output](2026-11-17-same-second-collision-deleted-the-verified-archive.md): A name collision made the backup destroy its own output
- [An incomplete backup verified clean](2026-11-17-incomplete-walk-verified-clean.md): An incomplete backup verified clean
- [A torn file passed verification](2026-11-17-torn-file-passed-verification.md): A torn file passed verification

## Reading the dates

The date is the commit date. Release 1.0.0 shipped on 2026-11-17 (`RETROSPECTIVE.md` in the planning files of tag `v1.0.2`). The commits of
2026-11-17 and 2026-11-18 come from the post-release audit rounds and the audit scan after them
(`ROADMAP.md` in the planning files of tag `v1.0.2`); the numbered review-pass commits run from 2026-11-24 to 2026-11-25.
