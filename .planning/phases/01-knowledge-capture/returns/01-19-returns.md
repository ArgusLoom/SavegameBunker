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

## Log lines

## [2026-12-08] ingest | v1 fix history@v1.0.2

Read the 61 commits whose subject starts with fix at tag v1.0.2, the retrospective, the concerns map, both phase reviews with their fix report and dispositions, and both UAT files. Wrote `cases/README.md`, a ledger with one row per fix commit and the page that now holds its knowledge, and eight case pages for the defects with user-visible impact or a diagnosis that went long or wrong first: `cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md`, `cases/2026-11-20-restore-picker-delete-confirmation-hidden.md`, `cases/2026-11-18-save-subfolders-silently-left-out.md`, `cases/2026-11-18-restore-deleted-the-games-own-archives.md`, `cases/2026-11-18-archive-name-in-the-users-calendar.md`, `cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md`, `cases/2026-11-17-incomplete-walk-verified-clean.md` and `cases/2026-11-17-torn-file-passed-verification.md`. Pages touched: the nine new pages.

## Unmapped rows

## Invariant links
