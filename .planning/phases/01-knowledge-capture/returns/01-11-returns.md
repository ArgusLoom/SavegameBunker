# Returns of plan 01-11

## Index lines

- behaviors: - [Known-games scan](behaviors/known-games-scan.md): what the Find Games scan offers from the known-games table and what it leaves out as shared, already known, unsafe or empty (BHV-SCAN-001 to 022).

## Log lines

## [2026-12-08] ingest | KnownGamesScannerTests.cs@v1.0.2

Ported all 22 `KnownGamesScannerTests` through `IScanDriver` as `ScanContract` methods (BHV-SCAN-001 to 022); none is listed as unmapped. Tables are built under the test's own temp folder, so no real known-games table or save folder is read. Results compare as sets of game ids, except the two display-name orders the window shows (BHV-SCAN-003 and 012), which keep their order and use ids that sort opposite to the display names. Pages touched: `behaviors/known-games-scan.md` (new). The class is ingested.

## Unmapped rows

### KnownGamesScannerTests — set ingested

## Invariant links
