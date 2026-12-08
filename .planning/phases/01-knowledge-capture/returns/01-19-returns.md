# Returns of plan 01-19

## Index lines

- cases: - [v1 fix history](cases/README.md): ledger of the 61 v1 fix commits up to v1.0.2, each with the page that now holds its knowledge, and the list of case pages.
- cases: - [OneDrive cloud folders skipped as links](cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md): the walk skipped every reparse-flagged folder, so online-only OneDrive folders were in no backup while restore still replaced them.
- cases: - [The restore picker's delete confirmation was hidden](cases/2026-11-20-restore-picker-delete-confirmation-hidden.md): the question rendered behind the modal picker, and a UI Automation check first reported it as working.
- cases: - [Save subfolders silently left out](cases/2026-11-18-save-subfolders-silently-left-out.md): a save folder inside the backup folder lost every subfolder from its backups with no message.
- cases: - [Restore could delete the game's own archives](cases/2026-11-18-restore-deleted-the-games-own-archives.md): the restore guard missed the case where the game's archive folder lies inside the save folder.
- cases: - [Archive name in the user's calendar](cases/2026-11-18-archive-name-in-the-users-calendar.md): a Thai, Persian or Arabic regional format named backups in another calendar's year, so every game read up to date.
- cases: - [Same-second collision deleted the verified archive](cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md): a taken final name threw, and the cleanup deleted the archive that had just been verified.
- cases: - [Incomplete walk verified clean](cases/2026-11-17-incomplete-walk-verified-clean.md): unreadable subtrees were dropped silently and verification re-ran the same walk, so an incomplete archive read as a plain success.
- cases: - [Torn file passed verification](cases/2026-11-17-torn-file-passed-verification.md): name-and-length verification could not see a file torn mid-write whose length survived.
- pitfalls: - [OneDrive Known Folder Move](pitfalls/onedrive-known-folder-move.md): why `%USERPROFILE%\Documents` is wrong where Documents or Saved Games is relocated, and why a failed known-folder lookup must surface as the unresolved token (BHV-PATHS-002, BHV-PATHS-007).
- pitfalls: - [Reparse points in save folders](pitfalls/reparse-points-in-save-folders.md): why the reparse attribute cannot decide whether a folder is a link, so junctions and symlinks are skipped and OneDrive placeholders are data (BHV-BACKUP-019, BHV-STATUS-025).
- pitfalls: - [ZIP entry names](pitfalls/zip-entry-names.md): the entry name, the relative skip path and the extracted file are three strings that must be compared in one key form (BHV-RESTORE-017).
- pitfalls: - [Same-second archive names](pitfalls/same-second-archive-names.md): a wall-clock name is neither unique nor culture-safe, so the final publish never overwrites and one reader parses every suffix (BHV-BACKUP-002, BHV-BACKUP-022).
- pitfalls: - [Hand-edited JSON](pitfalls/hand-edited-json.md): the catalog is edited by hand and while the app runs, so loading tolerates the dialect and every save survives an external change (BHV-CATALOG-022, BHV-CATALOG-027).
- pitfalls: - [Files locked during backup](pitfalls/files-locked-during-backup.md): an unreadable file, a vanished file and a failing listing are three outcomes, and a partial archive is never complete (BHV-BACKUP-008, BHV-BACKUP-011).
- pitfalls: - [Overlapping backup and save folders](pitfalls/overlapping-backup-and-save-folders.md): excluding the backup folder by location or name took nine review-pass commits, so v2 refuses overlapping layouts instead (BHV-BACKUP-121 to 127).
- pitfalls: - [Verification must be independent](pitfalls/verification-must-be-independent.md): a check that derives its expectation from the same walk, or compares only names and lengths, cannot fail (BHV-RESTORE-017).

## Log lines

## [2026-12-08] ingest | v1 fix history@v1.0.2

Read the 61 commits whose subject starts with fix at tag v1.0.2, the retrospective, the concerns map, both phase reviews with their fix report and dispositions, and both UAT files. Wrote `cases/README.md`, a ledger with one row per fix commit and the page that now holds its knowledge, and eight case pages for the defects with user-visible impact or a diagnosis that went long or wrong first: `cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md`, `cases/2026-11-20-restore-picker-delete-confirmation-hidden.md`, `cases/2026-11-18-save-subfolders-silently-left-out.md`, `cases/2026-11-18-restore-deleted-the-games-own-archives.md`, `cases/2026-11-18-archive-name-in-the-users-calendar.md`, `cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md`, `cases/2026-11-17-incomplete-walk-verified-clean.md` and `cases/2026-11-17-torn-file-passed-verification.md`. Pages touched: the nine new pages.

## [2026-12-08] create | pitfalls from v1 history

Created eight pitfall pages from the fix ledger, the retrospective, the concerns map and the phase reviews: the six the plan names (`pitfalls/onedrive-known-folder-move.md`, `pitfalls/reparse-points-in-save-folders.md`, `pitfalls/zip-entry-names.md`, `pitfalls/same-second-archive-names.md`, `pitfalls/hand-edited-json.md`, `pitfalls/files-locked-during-backup.md`) and two more for classes with several fixes (`pitfalls/overlapping-backup-and-save-folders.md`, `pitfalls/verification-must-be-independent.md`). Each follows the pitfall template with a Rebuild checklist and names the BHV IDs that guard it. The ledger rows now point at the pitfalls and the case pages gained links to them. One finding is recorded in `pitfalls/zip-entry-names.md`: the subject of `030053d` says duplicate entry names are tolerated, but its diff does not change the expected-set dictionary and line 689 of `BackupService.cs` at v1.0.2 still throws on a duplicate. Pages touched: the eight new pitfall pages, `cases/README.md` and the eight case pages.

## Unmapped rows

## Invariant links
