---
type: index
description: "Every v1.0.2 test that was not ported, with the reason and where its knowledge now lives"
last_verified: 2026-12-08
status: draft
applies_to: v1
---

# Unmapped v1 tests

Every test method (`[Fact]` or `[Theory]`) at tag `v1.0.2` is either named in a **Ported from** line of a
behaviour entry or listed on this page, so that nothing is lost silently. The wiki lint checks this in both
directions: a key that is named in a **Ported from** line and listed here is a double claim, and a section
marked `Status: ingested` must account for every method of its class.

There is one section per test class. A section starts as `Status: pending` and becomes `Status: ingested` once the
plan that owns the class has ported or listed every method. A pending section is a warning until the
exit gate, an error after it.

Rows have the columns `Test`, `Count`, `Reason` and `Knowledge now in`:

- `Test` is `` `Class.Method` ``, or `` `Class.*` `` for a whole class that gets one reason. A `Class.*` row carries the
  class's method count in `Count` (the lint compares it with the `v1.0.2` inventory) and is the only row of
  its section; the class then has no **Ported from** key.
- `Reason` starts with one of `impl-detail:` (the test pins an implementation detail, say which),
  `leaf-copy` (a helper that Phase 2 copies unchanged), `vm-structure` (view-model wiring that the
  rebuild replaces) or `duplicate:` (another test already holds the behaviour, name it).
- `Knowledge now in` holds a relative link to the page or a behaviour ID. A `leaf-copy` row may instead say
  `Phase 2 leaf copy (ARCH-07)`.

The list of keys comes from `scripts/inventory-v1-tests.ps1`; the counts below are its output at `v1.0.2`.

## AboutDialogViewModelTests

Status: pending
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## AddGameDialogViewModelTests

Status: pending
Methods at v1.0.2: 37

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## AddGameFlowTests

Status: pending
Methods at v1.0.2: 1

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## BackupComparerTests

Status: ingested
Methods at v1.0.2: 18

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## BackupServiceTests

Status: pending
Methods at v1.0.2: 79

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `BackupServiceTests.DescribeVerificationFailure_returns_null_when_the_archive_matches_its_source` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_names_the_entry_count_difference_after_a_file_is_added` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_names_the_byte_counts_after_a_source_file_grows` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |
| `BackupServiceTests.DescribeVerificationFailure_reports_an_unreadable_archive_without_throwing` | 1 | impl-detail: internal verification message builder; outcome covered by BHV-BACKUP-007 | BHV-BACKUP-007 |

## BulkBackupCoordinatorTests

Status: pending
Methods at v1.0.2: 12

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## BulkRunRulesTests

Status: ingested
Methods at v1.0.2: 10

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## CatalogSessionTests

Status: pending
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## ChangeSaveFolderDialogViewModelTests

Status: pending
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## CrashReportTests

Status: pending
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## DirectoryWalkTests

Status: pending
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## DriveHintsTests

Status: pending
Methods at v1.0.2: 11

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## DropFolderTests

Status: pending
Methods at v1.0.2: 6

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## ElapsedFormatTests

Status: pending
Methods at v1.0.2: 15

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## GameCatalogTests

Status: pending
Methods at v1.0.2: 31

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## GameRowViewModelTests

Status: pending
Methods at v1.0.2: 23

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## HelpPathTests

Status: pending
Methods at v1.0.2: 8

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## IdSlugTests

Status: ingested
Methods at v1.0.2: 7

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## KnownGamesCatalogTests

Status: pending
Methods at v1.0.2: 20

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## KnownGamesScannerTests

Status: ingested
Methods at v1.0.2: 22

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelBulkTests

Status: pending
Methods at v1.0.2: 30

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelBusyTests

Status: pending
Methods at v1.0.2: 25

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelGuardPinTests

Status: pending
Methods at v1.0.2: 6

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelRestoreTests

Status: pending
Methods at v1.0.2: 46

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelRowListTests

Status: pending
Methods at v1.0.2: 10

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelStartupHealthTests

Status: pending
Methods at v1.0.2: 4

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelStatusLineTests

Status: pending
Methods at v1.0.2: 12

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## MainViewModelTests

Status: pending
Methods at v1.0.2: 34

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## PathCompareTests

Status: ingested
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## PathResolverTests

Status: ingested
Methods at v1.0.2: 26

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## RelativeTimeConverterTests

Status: pending
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## ResourceKeyTests

Status: pending
Methods at v1.0.2: 2

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## RestorePickerDeleteTests

Status: pending
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## RestorePickerViewModelTests

Status: pending
Methods at v1.0.2: 13

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## RestoreServiceTests

Status: pending
Methods at v1.0.2: 37

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## RowActionsCoordinatorTests

Status: pending
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## SaveStatusScannerTests

Status: ingested
Methods at v1.0.2: 14

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `SaveStatusScannerTests.FormatSkippedList_names_five_and_counts_the_rest` | 1 | impl-detail: DirectoryWalk's wording of a skipped-path list in v1 messages ("a, b, c, d, e, and 2 more"); the contract carries skipped paths as a list, not as prose | BHV-STATUS-028 |

## ScanHitRowViewModelTests

Status: pending
Methods at v1.0.2: 2

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## ScanWindowViewModelTests

Status: pending
Methods at v1.0.2: 14

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## ServiceContractTests

Status: pending
Methods at v1.0.2: 3

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## ShellOpenTests

Status: pending
Methods at v1.0.2: 5

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## SizeFormatTests

Status: ingested
Methods at v1.0.2: 1

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
| `SizeFormatTests.*` | 1 | leaf-copy | Phase 2 leaf copy (ARCH-07) |

## StartupUnsecuredPromptTests

Status: pending
Methods at v1.0.2: 12

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## StatusSweepCoordinatorTests

Status: pending
Methods at v1.0.2: 7

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## StringsTests

Status: pending
Methods at v1.0.2: 9

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|

## WikiUrlTests

Status: pending
Methods at v1.0.2: 4

| Test | Count | Reason | Knowledge now in |
|------|-------|--------|------------------|
