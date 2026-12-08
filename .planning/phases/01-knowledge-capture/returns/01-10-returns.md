# Returns of plan 01-10

## Index lines

- behaviors: - [Backup archive](behaviors/backup-archive.md): what a backup writes, verifies and warns about, from the archive contents to skipped paths, empty and unreadable folders, links and name collisions (BHV-BACKUP-001 to 023 and 034).
- behaviors: - [Backup listing](behaviors/backup-listing.md): how a game's archives are listed, newest first, and the difference between none yet and cannot look (BHV-BACKUP-024 to 033).

## Log lines

## [2026-12-08] ingest | BackupServiceTests.cs lines 78-756@v1.0.2

Ported the first half of the backup slice through `IBackupDriver`: 33 of the 37 `BackupServiceTests` declared at lines 78 to 737 became `BackupContract` methods (BHV-BACKUP-001 to 033), and the four `DescribeVerificationFailure_*` tests are listed as implementation detail. One new test, BHV-BACKUP-034, asserts the OD8 expectation that a backup of unchanged saves reuses the newest archive; it is skipped on V1 with `decision:OD8`. Archive contents are asserted as entry-name sets that ignore `.savegamebunker/` (OD12). Pages touched: `behaviors/backup-archive.md` (new), `behaviors/backup-listing.md` (new). The class stays pending until the second half (lines 757 and later) is ingested.

## Unmapped rows

### BackupServiceTests — keep pending

| `BackupServiceTests.DescribeVerificationFailure_returns_null_when_the_archive_matches_its_source` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_names_the_entry_count_difference_after_a_file_is_added` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_names_the_byte_counts_after_a_source_file_grows` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_reports_an_unreadable_archive_without_throwing` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |

## Invariant links

- invariants/partial-archive-is-named.md: BHV-BACKUP-008, BHV-BACKUP-009, BHV-BACKUP-010, BHV-BACKUP-011
- invariants/links-are-never-followed.md: BHV-BACKUP-019, BHV-BACKUP-020
