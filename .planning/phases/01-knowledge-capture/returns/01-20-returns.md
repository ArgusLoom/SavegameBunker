# Returns of plan 01-20

## Index lines

- behaviors: - [Robustness](behaviors/robustness.md): hostile input never makes the engine throw or touch anything outside the save and backup folders: bad strings, damaged catalogs, unusable folders, missing and locked archives, and the crafted hostile and duplicate-name archives (BHV-ROBUST-001 to 020).
- concepts: - [V1 driver mapping](concepts/v1-driver-mapping.md): how V1Driver turns v1's prose failure messages into neutral codes: derivation order, matching rules, and one reviewed row per message-producing line of the v1 services.

## Log lines

## [2026-12-09] ingest | ServiceContractTests.cs@v1.0.2

Ported the two behavioural `ServiceContractTests` as `RobustnessContract` (BHV-ROBUST-001 to 020): the hostile-input pass became per-slice tests over strings, catalogs, folders and archives that return an outcome and leave everything outside the save and backup folders unchanged, and the failed-backup test became BHV-ROBUST-011. New tests with no v1 counterpart hold `DeleteArchive` (012, 013, the gap plan 01-16 reported), a restore into an unusable save template (017), the `hostile-names.zip` restore (019) and archives that cannot be extracted as they stand (020: duplicate names, `case-pair.zip`, `empty.zip`). The reflection test of the public surface is listed as `impl-detail`. A game id absent from the catalog is not tested: the neutral outcomes have no code for it and v1 never receives an id. Observed v1 outcomes: the hostile archive fails as `ArchiveUnreadable` because `a.` and `a ` both extract to `a`, and v1 removes its staging folder; the dictionary at `BackupService.cs#L689@v1.0.2` that commit 030053d says tolerates duplicate names still throws on one, but only after an extraction that a duplicate name already stops.

## [2026-12-09] review | V1Driver message mapping

Reviewed every message-producing line of the v1 services against `v1.0.2` and wrote `concepts/v1-driver-mapping.md` (67 rows plus the eight bulk-sentence rules). All cited source lines held their messages; two citation faults were fixed in the driver (the bulk rules had no line numbers, the left-out note cited the signature). A run of the whole V1 suite with a temporary log in the matching engine recorded which rule each of 107 messages matched, none twice. Rules no contract test reaches, and the three OD1 backup texts that stay unmapped on purpose, are listed on the page.

## Unmapped rows

### ServiceContractTests — set ingested

| `ServiceContractTests.The_public_service_surface_is_exactly_the_cases_plus_the_documented_exemptions` | 1 | impl-detail: v1 public service surface (reflection) | BHV-ROBUST-001 |

## Invariant links

- invariants/no-silent-failure.md: BHV-ROBUST-001, BHV-ROBUST-002, BHV-ROBUST-005, BHV-ROBUST-007, BHV-ROBUST-008, BHV-ROBUST-010, BHV-ROBUST-011, BHV-ROBUST-012, BHV-ROBUST-013, BHV-ROBUST-014, BHV-ROBUST-015, BHV-ROBUST-016
- invariants/absent-versus-malformed-catalog.md: BHV-ROBUST-003, BHV-ROBUST-004
- invariants/untrusted-archive-limits.md: BHV-ROBUST-019, BHV-ROBUST-020
- invariants/save-folder-never-half-written.md: BHV-ROBUST-017, BHV-ROBUST-018
- invariants/destination-is-the-users-choice.md: BHV-ROBUST-009
