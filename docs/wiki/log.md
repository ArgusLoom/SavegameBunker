# Wiki log

Newest entry first. Format: `## [YYYY-MM-DD] <op> | <subject>`, where `<op>` is `ingest`, `query`, `lint`, `update`, `create` or `merge`.

## [2026-12-08] ingest | PathResolverTests, IdSlugTests, PathCompareTests@v1.0.2

Ported the whole Paths slice of v1 through `IPathsDriver`: 26 `PathResolverTests` (BHV-PATHS-001 to 026),
3 `PathCompareTests` (BHV-PATHS-027 to 029) and 7 `IdSlugTests` (BHV-IDS-001 to 007) became
`PathsContract` methods. `SizeFormatTests` (1) is listed in `behaviors/unmapped-v1-tests.md` as a
leaf copy; all four class sections read `Status: ingested`. Pages touched: `behaviors/path-resolution.md`,
`behaviors/game-ids.md` (new), `behaviors/unmapped-v1-tests.md`, `index.md`.

## [2026-12-08] merge | wave 3 returns

Applied the returns files of plans 01-03, 01-04, 01-05, 01-06 and 01-07 to `index.md` and this log
(`returns/01-03-returns.md` through `returns/01-07-returns.md`). Their Unmapped rows and Invariant links
sections were empty, so `behaviors/unmapped-v1-tests.md` and the `verified_by` lists did not change.
Verified with `check-returns-merged.ps1 -Merger 01-08`. Pages touched: `index.md`, `log.md`.

## [2026-12-08] create | layout generators

Created `concepts/layout-generators.md`: one row per generator in `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs` with the v1 risk it reproduces and its capability probe, plus the two known gaps (OneDrive placeholder UD-2, writer-open versus `FileShare.Read` UD-3).

## [2026-12-08] create | unmapped-v1-tests skeleton

Created `behaviors/unmapped-v1-tests.md`: one `Status: pending` section for each of the 46 v1.0.2 test classes (676 methods), generated from `scripts/inventory-v1-tests.ps1`. Port plans fill the rows and set their classes ingested.

## [2026-12-08] ingest | v1.0.2 test baseline

Recorded the real result of the v1 suite at tag `v1.0.2` (commit `2eebb47`, .NET SDK 10.0.404) in `behaviors/v1-baseline.md`: 676 test methods, 782 results (Theory rows), all Passed, none Failed or Skipped. Pages touched: `behaviors/v1-baseline.md` (new).

## [2026-12-08] create | invariants from SPEC and DECISIONS

Created nine invariant pages from `SPEC.md`, `docs/DECISIONS.md` and the code at `v1.0.2`: `restore-ordering`, `save-folder-never-half-written`, `partial-archive-is-named`, `links-are-never-followed`, `absent-versus-malformed-catalog`, `destination-is-the-users-choice`, `no-silent-failure`, `untrusted-archive-limits` and `no-registry`. Each states the promise, why it exists, the failure modes it guards against, the v1 behaviour with `@v1.0.2` line citations and, where a decision changes it, the v2 change (OD1, OD8, OD12, OD13, OD15, OD17, OD20). `verified_by` is empty until the port plans' invariant links are merged.

## [2026-12-08] create | fixture corpus

Created `concepts/fixture-corpus.md`: one row per fixture under `tests/SavegameBunker.Acceptance/Fixtures` (six archives written by v1's own `BackupService`, four crafted archives, five catalogs) with how it was made and what it proves for v2, the hash manifest and binary-marking rules, and the rule that the corpus changes only by a deliberate decision. Commit of the corpus: `9b57a7a`.

## [2026-12-08] ingest | PathResolverTests.cs@v1.0.2 (tracer)

First behaviour ported end to end: `PathResolverTests.Forward_and_back_slashes_resolve_identically` became
`PathsContract.Forward_and_back_slashes_resolve_identically` (BHV-PATHS-001). Pages touched:
`behaviors/path-resolution.md` (new), `index.md` (new).
