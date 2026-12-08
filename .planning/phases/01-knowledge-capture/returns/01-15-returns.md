# Returns of plan 01-15

## Index lines

- behaviors: - [Status comparison](behaviors/status-comparison.md): how a save folder's state is compared with the newest backup to give the status verdict, including partial archives and the hint after a restore (BHV-STATUS-001 to 018).
- behaviors: - [Save status scan](behaviors/save-status-scan.md): what the status scan reports about a save folder, its counts and write time, skipped paths and the size warning (BHV-STATUS-019 to 031).
- behaviors: - [Bulk runs](behaviors/bulk-runs.md): which verdicts make a bulk run back a game up, which rows it covers and how a bulk backup or restore closes (BHV-STATUS-032 to 041).

## Log lines

## [2026-12-08] ingest | BackupComparerTests, SaveStatusScannerTests, BulkRunRulesTests@v1.0.2

Ported 41 of the 42 tests of the three classes through `IStatusDriver` as `StatusContract` methods (BHV-STATUS-001 to 041): all 18 `BackupComparerTests` as a pure truth table over `Compare`, 13 of the 14 `SaveStatusScannerTests` through `GetStatusAsync` and the pure `IsOversized` member, and all 10 `BulkRunRulesTests` through `NeedsBackup`, the two target selections and the two closing-outcome members. The one test not ported, `FormatSkippedList_names_five_and_counts_the_rest`, pins v1's wording of a skipped-path list and is listed as implementation detail. The `NeedsBackup` theory gains a `LastBackupPartial` row that v1's own theory lacked, and loses its transient "checking" row, which has no driver kind. One v1 assertion has no counterpart: the scan's error text is not null (implied by the path-error kind). Pages touched: `behaviors/status-comparison.md`, `behaviors/save-status-scan.md`, `behaviors/bulk-runs.md` (all new). The three classes are ingested.

## Unmapped rows

### BackupComparerTests — set ingested

### SaveStatusScannerTests — set ingested

| `SaveStatusScannerTests.FormatSkippedList_names_five_and_counts_the_rest` | 1 | impl-detail: DirectoryWalk's wording of a skipped-path list in v1 messages ("a, b, c, d, e, and 2 more"); the contract carries skipped paths as a list, not as prose | BHV-STATUS-028 |

### BulkRunRulesTests — set ingested

## Invariant links

- invariants/partial-archive-is-named.md: BHV-STATUS-003, BHV-STATUS-004
- invariants/no-silent-failure.md: BHV-STATUS-012, BHV-STATUS-024, BHV-STATUS-028, BHV-STATUS-029, BHV-STATUS-030, BHV-STATUS-031, BHV-STATUS-035, BHV-STATUS-036, BHV-STATUS-037, BHV-STATUS-039
- invariants/links-are-never-followed.md: BHV-STATUS-025
