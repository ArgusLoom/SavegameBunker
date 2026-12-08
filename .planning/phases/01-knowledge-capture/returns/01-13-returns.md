# Returns of plan 01-13

## Index lines

- behaviors: - [Backup size and progress](behaviors/backup-size-and-progress.md): the pre-restore archive name, save-data size, byte progress, entry times and free space of the backup volume (BHV-BACKUP-101 to 120).
- behaviors: - [Backup overlap](behaviors/backup-overlap.md): backups where the backup folder and a save folder are equal, nested or containing, refused in v2 (OD1) and honoured by stepping over the backup folder in v1 (BHV-BACKUP-121 to 127).

## Log lines

## [2026-12-08] ingest | BackupServiceTests.cs lines 757-1626@v1.0.2

Ported the second half of the backup slice through `IBackupDriver`: 40 of the 42 `BackupServiceTests` declared at lines 757 to 1626 became `BackupLayoutContract` methods (BHV-BACKUP-101 to 127), and the two rename-limit tests are listed as implementation detail, which with the 37 handled by plan 01-10 accounts for all 79 methods of the class. `IBackupDriver` gained `ComputeSaveDataSizeAsync` and `TryGetAvailableFreeSpace`. The overlap block is the OD1 change: six contract tests (BHV-BACKUP-122 to 127, some with theory cases) assert the v2 expectation that a backup in an overlapping layout fails with `LayoutOverlap`, writes nothing and leaves every existing file byte-identical, and are skipped on V1 with `decision:OD1`; their entries record what v1 did. The safety-archive writing half of line 757 is tagged OD15 (BHV-BACKUP-102). The `Backup` next to `Backups` layout is a decision-free test that backs up normally (BHV-BACKUP-121). Pages touched: `behaviors/backup-size-and-progress.md` (new), `behaviors/backup-overlap.md` (new). Class `BackupServiceTests` is now fully accounted for.

## Unmapped rows

### BackupServiceTests — set ingested

| `BackupServiceTests.Backup_one_name_below_the_rename_retry_limit_still_succeeds_as_the_last_suffix` | 1 | impl-detail: v1 collision suffix limit (`MaxRenameRetries = 100`); the contract holds that a collision never loses an archive (BHV-BACKUP-022), not the number of tries | [Archive naming](../concepts/archive-naming.md) |
| `BackupServiceTests.Backup_at_the_rename_retry_limit_reports_the_limit_not_a_generic_disk_error` | 1 | impl-detail: v1 collision suffix limit (`MaxRenameRetries = 100`) and the wording of its failure; knowledge in concepts/archive-naming.md | [Archive naming](../concepts/archive-naming.md) |

## Invariant links

- invariants/destination-is-the-users-choice.md: BHV-BACKUP-115, BHV-BACKUP-116, BHV-BACKUP-118, BHV-BACKUP-121, BHV-BACKUP-122, BHV-BACKUP-123, BHV-BACKUP-124, BHV-BACKUP-125, BHV-BACKUP-126, BHV-BACKUP-127
- invariants/no-silent-failure.md: BHV-BACKUP-104, BHV-BACKUP-107, BHV-BACKUP-108, BHV-BACKUP-114, BHV-BACKUP-117, BHV-BACKUP-119, BHV-BACKUP-120
- invariants/links-are-never-followed.md: BHV-BACKUP-109
