# Returns of plan 01-14

## Index lines

- behaviors: - [Restore swap](behaviors/restore-swap.md): restore's extract, verify and swap stages as observable state after each failure point, the leftovers of an earlier run and the three progress steps (BHV-RESTORE-001, 011, 013 to 024, 027 and 028).
- behaviors: - [Restore safety backup](behaviors/restore-safety-backup.md): the safety copy a restore takes first and the question it asks, changed in v2 by ask first (OD13), plain safety archives (OD15), a readability probe (OD20), reuse (OD8) and two v1 defects closed by design (OD17) (BHV-RESTORE-002 to 006, 008 to 010, 012, 025, 026, 040 and 041).
- behaviors: - [Restore limits](behaviors/restore-limits.md): what restore refuses before it writes anything: archives over 100,000 files or 32 GB declared, and layouts where replacing the save folder would delete archives, refused for more layouts in v2 (OD1) (BHV-RESTORE-007, 029 to 039).

## Log lines

## [2026-12-08] ingest | RestoreServiceTests.cs@v1.0.2

Ported all 37 `RestoreServiceTests` through `IRestoreDriver` as `RestoreContract` methods (BHV-RESTORE-001 to 037), and added four tests with no v1 counterpart: two edges of the archive limits (BHV-RESTORE-038 and 039) and the two OD17 tests for the suspected v1 defects (BHV-RESTORE-040 and 041). `IRestoreDriver` gained a `ArchiveNotInBackupFolder` failure code and `RestoreOutcome` gained `Subject` and `Detail`. `V1Driver.Restore` records every question with its answer, so a declined restore is the only way to `Declined`, and maps every v1 restore failure text through a table that fails closed. Decision tags: OD13 on 002 (with OD20), 005 and 025, OD15 on 003 and 012 (012 also OD8), OD1 on 036 and 037, OD17 on 040 and 041; every one asserts the v2 expectation and is skipped on V1. The 100,001-file and 33.75 GiB limits are asserted end to end through a restore, with the size built as a central directory that declares sizes and holds no data. The class `RestoreServiceTests` is fully accounted for. Pages touched: `behaviors/restore-swap.md` (new), `behaviors/restore-safety-backup.md` (new), `behaviors/restore-limits.md` (new).

## Unmapped rows

### RestoreServiceTests — set ingested

## Invariant links

- invariants/restore-ordering.md: BHV-RESTORE-002, BHV-RESTORE-003, BHV-RESTORE-005, BHV-RESTORE-006, BHV-RESTORE-008, BHV-RESTORE-009, BHV-RESTORE-010, BHV-RESTORE-012, BHV-RESTORE-019, BHV-RESTORE-023, BHV-RESTORE-024, BHV-RESTORE-025, BHV-RESTORE-026, BHV-RESTORE-027, BHV-RESTORE-028, BHV-RESTORE-040
- invariants/save-folder-never-half-written.md: BHV-RESTORE-001, BHV-RESTORE-011, BHV-RESTORE-013, BHV-RESTORE-016, BHV-RESTORE-017, BHV-RESTORE-018, BHV-RESTORE-019, BHV-RESTORE-020, BHV-RESTORE-021
- invariants/untrusted-archive-limits.md: BHV-RESTORE-008, BHV-RESTORE-014, BHV-RESTORE-015, BHV-RESTORE-029, BHV-RESTORE-030, BHV-RESTORE-031, BHV-RESTORE-038, BHV-RESTORE-039
- invariants/destination-is-the-users-choice.md: BHV-RESTORE-007, BHV-RESTORE-032, BHV-RESTORE-033, BHV-RESTORE-034, BHV-RESTORE-035, BHV-RESTORE-036, BHV-RESTORE-037
- invariants/links-are-never-followed.md: BHV-RESTORE-004, BHV-RESTORE-041
- invariants/no-silent-failure.md: BHV-RESTORE-022
