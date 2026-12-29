---
type: concept
description: "History: how V1Driver turned v1's prose failure messages into neutral codes: derivation order, matching rules, and one reviewed row per message-producing line of the v1 services"
last_verified: 2026-12-29
status: stable
applies_to: v1
sources:
  - src/SavegameBunker/Services/PathResolver.cs#L40-L120@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L85-L135@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L170-L235@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L259-L315@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L80-L250@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L290-L300@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L336-L375@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L480-L510@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L60-L240@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L285-L305@v1.0.2
  - src/SavegameBunker/ViewModels/BulkRunRules.cs#L55-L105@v1.0.2
  - src/SavegameBunker/Themes/Strings.en.xaml#L145@v1.0.2
---

# V1 driver mapping

`V1Driver`, the adapter that ran the acceptance suite against v1, was deleted with v1 at the cutover. This page is
history. The file, table and test names below are those of the deleted adapter; it is not part of the tag `v1.0.2`.

v1's services said why something failed in prose only: `OperationResult.Message`, the strings in `CatalogLoad.Problems`,
`CatalogLoad.FatalError` and the error text of `PathResolver.TryResolve`. A contract test asserted a neutral code
(`BackupFailureCode`, `RestoreFailureCode`, `PathFailureKind`, `CatalogProblemKind`, `CatalogFatalKind`,
`CatalogSaveFailure`, `BulkOutcomeKind`), so `V1Driver` learned the code from the text. That mapping was the one place the
driver read text, and a wrong row would have made a v1 result look like a different outcome, with every v2 test built on it
inheriting the error. This page lists every message-producing line of the v1 services with the rule it mapped to, and records
that each was reviewed against the code at `v1.0.2` (KNOW-05).

## How a result becomes a code

The driver derived an outcome in this order and read text only at the end:

1. **An exception was a test failure.** The driver never mapped one. A v1 service that threw across its boundary was a defect
   to report ([Robustness](../behaviors/robustness.md)), not a code.
2. **`Cancelled`**, the flag on the result. A declined restore was derived from the recorded answer to the question, never
   from the cancel text.
3. **Structured fields**: `Success`, `HasWarning`, the archive file name suffix (`-partial`, `-pre-restore`), the skipped
   paths v1 handed out in an `out` parameter, `Seeded`, whether `FatalError` was set, the catalog's last write time.
4. **Filesystem state**: which archives existed, whether the safety copy was still on disk.
5. **The map**, for the one thing nothing else says: why a failure happened.

The map failed closed. Text that matched no rule, empty or null text, and text that matched two rules all threw
`UnmappedV1MessageException`, which was a test failure with the text in its message. A rule was an exact text compared with
`StringComparison.Ordinal`, or a regular expression anchored as `\A(?:pattern)\z`, culture-invariant. No rule matched by substring
or ignored case, and `V1MessageMapTests` pinned case variants and partial matches as unmapped. Authored sentences (`str_restore_*`, the bulk sentences) were built from
`Strings` at run time, so a reworded sentence changed the pattern with it; the one sentence copied as literal wording
was `str_backup_nothingReadable`, and a change to it would have made the rule stop matching, which threw. Each rule carried a
`Source` (`path#Lx@v1.0.2`) naming the line that produces the message.

## Review of 2026-12-08

- Every `Source` of every rule was read at `v1.0.2` (`git show`): all of the cited lines hold the message they claim, with
  two citation faults, both fixed in the driver: the eight bulk-sentence rules carried no line number, and the left-out note
  pointed at the signature (`#L350`) instead of the sentence (`#L350-L351`).
- The services were searched for every `OperationResult.Fail`, `OperationResult.Ok`, `Cancel`, `Problems.Add`, `Fatal(`,
  `PathError` and `Strings.Get` or `Strings.Format` site. Each is a row below. `KnownGamesScanner`, `DropFolder`, `ShellOpen`,
  `HelpPath`, `WikiUrl`, `ElapsedFormat`, `SizeFormat` and the comparers produced no message text.
- The whole V1 suite was run once with a temporary log in the matching engine (not kept) and recorded which rule matched
  for which test. The column "reachable by a contract test" is that record. 107 mapped messages matched exactly one rule
  each; none matched two.
- **Rules no contract test reaches** (they stayed, fail-closed, with the source line checked): `VerificationFailed` (needed a
  corrupt fresh archive), `RenameLimitReached` (needed 100 numbered archives of one second), the three `WriteFailed` lines
  (an I/O error mid-backup), `SafetyBackupIncomplete` (its tests are OD13 and OD20 tests, skipped on V1 then), and the
  left-out note regex (no contract test asserts a left-out warning).
- **Unmapped on purpose**: the three OD1 backup failure texts (`L170`, `L172`, `L174`). Adding a rule would have forced a choice
  between `LayoutOverlap` and `SaveFolderEmpty` that no v1 test makes, and every test that builds such a layout was skipped
  on V1. The `WriteFailed` rule excluded them by lookahead, so they would have thrown.
- **Fail-closed on adversarial text**: a rule whose pattern ended in free text (the path errors, the catalog fatal texts)
  could match twice when that text held the sentence of another rule: a template that contained `" is not a usable path: `
  under the not-absolute sentence, a catalog path that contains ` could not be read: ` under the not-valid-JSON sentence.
  The driver then threw instead of choosing, so the worst outcome was a test failure, never a wrong code. The per-entry
  catalog problems ended in distinct fixed sentences and could not collide this way.
- **Messages the driver did not read**: success texts, the delete messages (only `Success` was read), the cancel text, the
  `SaveStatus.PathError` text (only the kind was read), the view-model texts of `CrashReport` and `SaveFolderPreview`, and
  the two `Strings` programmer-error throws, which the v1 never-throw test exempted on purpose.
- One success text was parsed: the left-out note (`LeftOutNote` in `V1Driver.Backup.cs`), because the folders existed only in
  the message. A message announcing the note that the regex could not read threw. The one `Contains` call in that file
  guarded this; it was not a rule.

## The services

| v1 site | message key or text | rule (table and code) | reachable by a contract test | reviewed |
|---------|---------------------|-----------------------|------------------------------|----------|
| `src/SavegameBunker/Services/PathResolver.cs#L47@v1.0.2` | `path is empty` | `PathRules` -> `PathFailureKind.Empty` (exact) | yes: BHV-CATALOG-013, BHV-PATHS-013, BHV-ROBUST-001, BHV-ROBUST-007 | reviewed |
| `src/SavegameBunker/Services/PathResolver.cs#L93@v1.0.2` | `unresolved variable %X% in "T"` | `PathRules` -> `UnresolvedVariable` (pattern, `subject` = the token) | yes: BHV-PATHS-005, BHV-PATHS-007, BHV-PATHS-008, BHV-ROBUST-001 (+1) | reviewed |
| `src/SavegameBunker/Services/PathResolver.cs#L111@v1.0.2` | `"T" is not an absolute path` | `PathRules` -> `NotAbsolute` (pattern, `subject` = T) | yes: BHV-PATHS-010, BHV-ROBUST-001 | reviewed |
| `src/SavegameBunker/Services/PathResolver.cs#L117@v1.0.2` | `"T" is not a usable path: {ex.Message}` | `PathRules` -> `Unusable` (pattern, `subject` = T) | yes: BHV-ROBUST-001 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L92@v1.0.2` | `No catalog at P, and it could not be created: {ex.Message}` | `CatalogRules.Fatal` -> `Unreadable` | yes: BHV-ROBUST-005 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L112@v1.0.2` | `P could not be read: {ex.Message}` | `CatalogRules.Fatal` -> `Unreadable` | yes: BHV-CATALOG-036 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L122@v1.0.2` | `P is not valid JSON: {ex.Message}` | `CatalogRules.Fatal` -> `Malformed` | yes: BHV-CATALOG-005, BHV-CATALOG-034, BHV-ROBUST-003, BHV-ROBUST-004 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L126@v1.0.2` | `P is empty.` | `CatalogRules.Fatal` -> `Malformed` | yes: BHV-ROBUST-003 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L129@v1.0.2` | `P: "games" must be a list, not null.` | `CatalogRules.Fatal` -> `Malformed` | yes: BHV-CATALOG-006, BHV-ROBUST-003 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L175@v1.0.2` | `Could not save P: the path has no directory.` | `CatalogRules.Save` -> `WriteFailed` (shared rule with L232) | yes: BHV-CATALOG-025, BHV-CATALOG-028, BHV-ROBUST-005 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L198@v1.0.2` | `str_save_changedOnDisk` (Strings.en.xaml#L145) | `CatalogRules.Save` -> `ChangedOnDisk` (exact, em dash U+2014) | yes: BHV-CATALOG-022 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L227@v1.0.2` | `Catalog saved to P.` | no rule: success text; the driver read `Success` only | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/GameCatalog.cs#L232@v1.0.2` | `Could not save P: {ex.Message}` | `CatalogRules.Save` -> `WriteFailed` (shared rule with L175) | yes: BHV-CATALOG-025, BHV-CATALOG-028, BHV-ROBUST-005 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L268@v1.0.2` | `backupRoot: {path error}` | `CatalogRules.Problems` -> `UnresolvablePath` (pattern built from `PathRules`) | yes: BHV-CATALOG-011 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L276@v1.0.2` | `entry N: is null, not a game object.` | `CatalogRules.Problems` -> `NullEntry` | yes: BHV-CATALOG-007 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L286@v1.0.2` | `LABEL: "id" is missing.` | `CatalogRules.Problems` -> `MissingId` | yes: BHV-CATALOG-037, BHV-ROBUST-006 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L292@v1.0.2` | `LABEL: id "X" may only contain a-z, 0-9 and '-'.` | `CatalogRules.Problems` -> `UnsafeId` | yes: BHV-CATALOG-010, BHV-ROBUST-006 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L298@v1.0.2` | `ID: "displayName" is missing.` | `CatalogRules.Problems` -> `MissingDisplayName` | yes: BHV-CATALOG-038 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L304@v1.0.2` | `LABEL: "saveDirTemplate" is missing.` | `CatalogRules.Problems` -> `MissingSaveDir` | yes: BHV-CATALOG-008 | reviewed |
| `src/SavegameBunker/Services/GameCatalog.cs#L310@v1.0.2` | `LABEL: duplicate id "X".` | `CatalogRules.Problems` -> `DuplicateId` | yes: BHV-CATALOG-009 | reviewed |
| `src/SavegameBunker/Services/BackupService.cs#L87@v1.0.2` | `Save folder for NAME: {path error}` | `BackupRules` -> `PathUnresolvable` | yes: BHV-BACKUP-006, BHV-ROBUST-008, BHV-ROBUST-011 | reviewed |
| `src/SavegameBunker/Services/BackupService.cs#L90@v1.0.2` | `Save folder not found: DIR` | `BackupRules` -> `SaveFolderMissing` | yes: BHV-BACKUP-005, BHV-ROBUST-008 | reviewed |
| `src/SavegameBunker/Services/BackupService.cs#L95@v1.0.2` | `Save folder is empty: DIR` | `BackupRules` -> `SaveFolderEmpty` (shared rule with L175) | yes: BHV-BACKUP-014, BHV-BACKUP-015, BHV-BACKUP-021, BHV-BACKUP-114 | reviewed |
| `src/SavegameBunker/Services/BackupService.cs#L97@v1.0.2` | `Save folder could not be read: DIR` | `BackupRules` -> `SaveFolderUnreadable` | yes: BHV-BACKUP-016 | reviewed |
| `src/SavegameBunker/Services/BackupService.cs#L154@v1.0.2` | `Backup failed for NAME: {ex.Message}` (walk failed) | `BackupRules` -> `WriteFailed` (shared rule with L219, L243) | no (see the findings) | reviewed; no contract test makes the walk fail |
| `src/SavegameBunker/Services/BackupService.cs#L170@v1.0.2` | `Backup failed for NAME: DIR is also the backup folder, so its subfolders cannot be told apart ...` | no rule: failed closed. Layouts that produce it are OD1 layouts, whose tests were skipped on V1 (`decision:OD1`); a rule would have had to choose between `LayoutOverlap` and `SaveFolderEmpty`, which no v1 test pins | no (OD1 layouts, skipped on V1 then) | reviewed: failed closed on purpose |
| `src/SavegameBunker/Services/BackupService.cs#L172@v1.0.2` | `Backup failed for NAME: DIR holds nothing but the backup folder, so there is nothing to back up.` | no rule: same reason as L170; excluded from `WriteFailed` by its lookahead so it stayed unmapped | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L174@v1.0.2` | `Backup failed for NAME: DIR holds nothing but backups made by this app, so there is nothing to back up.` | no rule: same reason as L170 | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L175@v1.0.2` | `Save folder is empty: DIR` (fall-through of the same statement) | `BackupRules` -> `SaveFolderEmpty` (shared rule with L95) | yes: BHV-BACKUP-014, BHV-BACKUP-015, BHV-BACKUP-021, BHV-BACKUP-114 | reviewed |
| `src/SavegameBunker/Services/BackupService.cs#L184@v1.0.2` | `str_backup_nothingReadable` (Strings.en.xaml#L324) | `BackupRules` -> `AllFilesUnreadable` (pattern copies the wording, `skipped` group) | yes: BHV-BACKUP-011 | reviewed |
| `src/SavegameBunker/Services/BackupService.cs#L195@v1.0.2` | `Backup verification failed for NAME: DETAIL.` | `BackupRules` -> `VerificationFailed` | no (see the findings) | reviewed; no contract test corrupts a fresh archive |
| `src/SavegameBunker/Services/BackupService.cs#L219@v1.0.2` | `Backup failed for NAME: {ex.Message}` (rename failed) | `BackupRules` -> `WriteFailed` (shared rule) | no (see the findings) | reviewed; not reached by a contract test |
| `src/SavegameBunker/Services/BackupService.cs#L243@v1.0.2` | `Backup failed for NAME: {ex.Message}` (outer catch) | `BackupRules` -> `WriteFailed` (shared rule) | no (see the findings) | reviewed; not reached by a contract test |
| `src/SavegameBunker/Services/BackupService.cs#L297@v1.0.2` | `Backup failed for NAME: rename retry limit reached - ...` | `BackupRules` -> `RenameLimitReached` | no (see the findings) | reviewed; the limit is 100 numbered variants, which no contract test creates |
| `src/SavegameBunker/Services/BackupService.cs#L341@v1.0.2` | ` Warning: N path(s) could not be read and are NOT in this backup: LIST.` | no rule: appended to a success message; the driver took the skipped paths from the `out` parameter, not from this text | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L351@v1.0.2` | ` Left out: LIST (backup folder or backup folders).` | `LeftOutNote` regex -> `BackupWarning(LeftOutFolder)` (the one success text the driver parsed) | no (see the findings) | reviewed; no contract test asserts a left-out warning. A text announcing a note the regex could not read threw |
| `src/SavegameBunker/Services/BackupService.cs#L361@v1.0.2` | ` Warning: the save folder is also the backup folder, so N subfolder(s) are NOT in this backup: LIST.` | no rule: appended to a success message; only OD1 layouts produce it, and no neutral warning kind exists for it | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L372@v1.0.2` | `str_backup_exceedsRestoreCap` | no rule: appended to a success message; no neutral warning kind exists and no contract asserts it | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L487@v1.0.2` | `Archive not found: PATH` | no rule: `DeleteArchiveAsync` read `Success` only; the picker's text is not part of the contract | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L490@v1.0.2` | `Archive deleted: PATH` | no rule: success text; `Success` only | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L497@v1.0.2` | `The archive could not be deleted - it may be open in another program: ...` | no rule: `Success` only (BHV-ROBUST-013 holds the failure) | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L502@v1.0.2` | `The archive could not be deleted - access is denied: ...` | no rule: `Success` only; no contract denies access to an archive | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L506@v1.0.2` | `Could not delete archive: PATH (...)` | no rule: `Success` only | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/BackupService.cs#L574@v1.0.2` | `Backup folder not available: ROOT (DETAIL)` | `BackupRules` -> `BackupRootUnavailable` | yes: BHV-BACKUP-017, BHV-ROBUST-009 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L68@v1.0.2` | `Save folder for NAME: {path error}` | `RestoreRules` -> `PathUnresolvable` | yes: BHV-ROBUST-017 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L88-L89@v1.0.2` | `Archive is not a backup of NAME in the configured backup folder: PATH` | `RestoreRules` -> `ArchiveNotInBackupFolder` | yes: BHV-RESTORE-008, BHV-ROBUST-018 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L92@v1.0.2` | `str_restore_archiveTooLarge` (Strings.en.xaml#L290) | `RestoreRules` -> `ArchiveTooLarge` (built from `Strings`) | yes: BHV-RESTORE-030, BHV-RESTORE-031 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L107-L109@v1.0.2` | the safety backup's own failure text, returned as is | `RestoreRules` -> `SafetyBackupFailed` (the backup table without its path rule) | yes: BHV-RESTORE-026 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L121@v1.0.2` | `str_restore_safetyBackupIncomplete` (Strings.en.xaml#L287) | `RestoreRules` -> `SafetyBackupIncomplete` (built from `Strings`, `skipped` group) | no (see the findings) | reviewed; its tests were tagged OD13 and OD20 and skipped on V1 |
| `src/SavegameBunker/Services/RestoreService.cs#L135@v1.0.2` | `Restore cancelled for NAME.` | no rule: `Cancelled` flag; a declined restore is derived from the recorded answer, never from this text | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/RestoreService.cs#L149@v1.0.2` | `Restore failed for NAME: {ex.Message}` (extraction) | `RestoreRules` -> `ArchiveUnreadable` (shared rule with L238) | yes: BHV-RESTORE-013, BHV-RESTORE-014, BHV-RESTORE-015, BHV-RESTORE-016 (+3) | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L165@v1.0.2` | `Restore verification failed for ARCHIVE: DETAIL.` | `RestoreRules` -> `VerificationFailed` | yes: BHV-RESTORE-017 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L188@v1.0.2` | `Restore failed for NAME: the save folder is in use (DETAIL).` | `RestoreRules` -> `SwapFailed` (shared rule with L225) | yes: BHV-RESTORE-019, BHV-ROBUST-020 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L225@v1.0.2` | `Restore failed for NAME: the restored folder could not be put in place (DETAIL).` | `RestoreRules` -> `SwapFailed` (shared rule with L188) | yes: BHV-RESTORE-019, BHV-ROBUST-020 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L234@v1.0.2` | `str_restore_done` | no rule: success text; `Success` only | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/RestoreService.cs#L238@v1.0.2` | `Restore failed for NAME: {ex.Message}` (outer catch) | `RestoreRules` -> `ArchiveUnreadable` (shared rule with L149) | yes: BHV-RESTORE-013, BHV-RESTORE-014, BHV-RESTORE-015, BHV-RESTORE-016 (+3) | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L293@v1.0.2` | `str_restore_backupFolderInsideSaveFolder` (Strings.en.xaml#L289) | `RestoreRules` -> `LayoutOverlap` (built from `Strings`) | yes: BHV-RESTORE-007, BHV-RESTORE-032, BHV-RESTORE-033, BHV-RESTORE-034 | reviewed |
| `src/SavegameBunker/Services/RestoreService.cs#L301@v1.0.2` | `str_restore_saveFolderHoldsOtherBackups` (Strings.en.xaml#L288) | `RestoreRules` -> `LayoutOverlap` (built from `Strings`) | yes: BHV-RESTORE-035 | reviewed |
| `src/SavegameBunker/Services/SaveStatusScanner.cs#L41@v1.0.2` | `{path error}` or `unresolved save folder` in `SaveStatus.PathError` | no rule: `SaveKind.PathError` was read, the text was not (wording is not part of the contract) | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/SaveStatusScanner.cs#L103@v1.0.2` | `{ex.Message}` in `SaveStatus.PathError` | no rule: same as L41 | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/CrashReport.cs#L26@v1.0.2` | `str_crash_unexpected` | no rule: view-model text for the crash dialog; no driver operation reached it | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/CrashReport.cs#L44@v1.0.2` | `str_crash_noDetail` | no rule: same as L26 | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/SaveFolderPreview.cs#L23@v1.0.2` | `str_common_folderNotFound` | no rule: preview line of the Add Game dialog; no driver operation | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/SaveFolderPreview.cs#L27@v1.0.2` | `str_common_fileCountOne` | no rule: same as L23 | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/SaveFolderPreview.cs#L28@v1.0.2` | `str_common_fileCount` | no rule: same as L23 | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/Strings.cs#L61@v1.0.2` | `No string is authored for key 'K' in Strings.en.xaml.` (throws) | no rule: programmer error that must fail loudly; the one exemption of the v1 never-throw test; a driver rule built sentences from keys that exist, so it never reached this | n/a | reviewed: not read by the driver |
| `src/SavegameBunker/Services/Strings.cs#L107@v1.0.2` | `Embedded resource 'R' was not found.` (throws) | no rule: same as L61 | n/a | reviewed: not read by the driver |

## Bulk-run sentences (outside the services)

`V1Driver.BulkBackupOutcome` and `BulkRestoreOutcome` read the sentence `BulkRunRules` composed. Each rule was the exact
sentence for these inputs, built from `Strings`; the "reachable" column lists the tests that matched a rule of that kind
(backup and restore rules of one kind were not told apart).

| v1 site | message key or text | rule (table and code) | reachable by a contract test | reviewed |
|---------|---------------------|-----------------------|------------------------------|----------|
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L69@v1.0.2` | `str_bulkBackup_one` (one target) | `BulkBackupOutcome` -> `SingleSucceeded` (exact, from `Strings`) | yes: BHV-STATUS-035, BHV-STATUS-041 | reviewed; the Source of each rule carried no line number before this review |
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L70@v1.0.2` | the caller's all-succeeded key | `BulkBackupOutcome` -> `AllSucceeded` (exact) | yes: BHV-STATUS-036, BHV-STATUS-041 | reviewed; the Source of each rule carried no line number before this review |
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L71-L72@v1.0.2` | the caller's partial-failure key | `BulkBackupOutcome` -> `PartialFailure` (exact) | yes: BHV-STATUS-037, BHV-STATUS-039 | reviewed; the Source of each rule carried no line number before this review |
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L90@v1.0.2` | `str_restore_cancelled` | `BulkRestoreOutcome` -> `Cancelled` (exact) | yes: BHV-STATUS-038 | reviewed; the Source of each rule carried no line number before this review |
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L93-L94@v1.0.2` | `str_bulkRestoreSelected_partialFailure` | `BulkRestoreOutcome` -> `PartialFailure` (exact) | yes: BHV-STATUS-037, BHV-STATUS-039 | reviewed; the Source of each rule carried no line number before this review |
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L97-L98@v1.0.2` | `str_bulkRestoreSelected_partialSkipped` | `BulkRestoreOutcome` -> `PartialSkipped` (exact) | yes: BHV-STATUS-040 | reviewed; the Source of each rule carried no line number before this review |
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L101@v1.0.2` | `str_bulkRestore_one` (one target) | `BulkRestoreOutcome` -> `SingleSucceeded` (exact) | yes: BHV-STATUS-035, BHV-STATUS-041 | reviewed; the Source of each rule carried no line number before this review |
| `src/SavegameBunker/ViewModels/BulkRunRules.cs#L102@v1.0.2` | `str_bulkRestoreSelected_allSucceeded` | `BulkRestoreOutcome` -> `AllSucceeded` (exact) | yes: BHV-STATUS-036, BHV-STATUS-041 | reviewed; the Source of each rule carried no line number before this review |
