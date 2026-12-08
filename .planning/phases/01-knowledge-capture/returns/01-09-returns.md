# Returns of plan 01-09

## Index lines

- behaviors: - [Catalog load](behaviors/catalog-load.md): how a catalog file is found, seeded, read and validated, from absent versus malformed to the entries that are dropped and the backup folder it names (BHV-CATALOG-001 to 013 and 030 to 038).
- behaviors: - [Catalog save](behaviors/catalog-save.md): how a catalog is written back, with game order, the atomic write, the changed-on-disk guard and what a failed save leaves behind (BHV-CATALOG-014 to 029).

## Log lines

## [2026-12-08] ingest | GameCatalogTests.cs@v1.0.2

Ported 30 of the 31 `GameCatalogTests` through `ICatalogDriver` as `CatalogContract` methods (BHV-CATALOG-001 to 030), and added eight tests with no v1 counterpart (BHV-CATALOG-031 to 038): one per fixture catalog (`comments`, `trailing-commas`, `forward-slashes`, `malformed`, `empty-games`) so the corpus has a consumer, a catalog that cannot be read (`Unreadable`), and an entry without an id or without a display name. The one v1 test not ported, `Shipped_games_json_is_the_same_empty_seed_template_a_fresh_run_would_write`, pins a build-output file and is listed as implementation detail. The driver surface grew by `DefaultCatalogPath`, the engine's own report on a fatal load and on a save outcome, and the problem kinds `MissingId` and `NullEntry`, because ported assertions read them. The "file changed on disk" test sets the other writer's file time explicitly instead of sleeping 20 ms. Pages touched: `behaviors/catalog-load.md`, `behaviors/catalog-save.md` (both new). The class is ingested.

## Unmapped rows

### GameCatalogTests — set ingested

| `GameCatalogTests.Shipped_games_json_is_the_same_empty_seed_template_a_fresh_run_would_write` | 1 | impl-detail: compares the build-output file `src/SavegameBunker/games.json` byte for byte with v1's seed template constant; no driver-visible outcome, and the Acceptance project holds no reference to the app source | [Catalog load](catalog-load.md) |

## Invariant links

- invariants/absent-versus-malformed-catalog.md: BHV-CATALOG-001, BHV-CATALOG-004, BHV-CATALOG-005, BHV-CATALOG-006, BHV-CATALOG-020, BHV-CATALOG-022, BHV-CATALOG-028, BHV-CATALOG-034, BHV-CATALOG-036
- invariants/no-silent-failure.md: BHV-CATALOG-007, BHV-CATALOG-008, BHV-CATALOG-011, BHV-CATALOG-025
