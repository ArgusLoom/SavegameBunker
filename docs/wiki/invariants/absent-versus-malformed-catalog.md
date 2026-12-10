---
type: invariant
description: "An absent games.json is seeded with a template; a malformed one is reported and left byte-for-byte untouched; startup has no fatal path"
last_verified: 2026-12-10
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/GameCatalog.cs#L9-L28@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L60-L131@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L252-L253@v1.0.2
  - src/SavegameBunker/App.xaml.cs#L178-L199@v1.0.2
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L807-L814@v1.0.2
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L1153-L1171@v1.0.2
  - SPEC.md#catalog-bootstrap
  - docs/DECISIONS.md#catalog-and-configuration
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/03-catalog/03-CONTEXT.md
verified_by:
  - BHV-CATALOG-001
  - BHV-CATALOG-004
  - BHV-CATALOG-005
  - BHV-CATALOG-006
  - BHV-CATALOG-020
  - BHV-CATALOG-022
  - BHV-CATALOG-028
  - BHV-CATALOG-034
  - BHV-CATALOG-036
  - BHV-CATALOG-039
  - BHV-CATALOG-041
  - BHV-CATALOG-044
  - BHV-CATALOG-045
  - BHV-CATALOG-047
  - BHV-CATALOG-048
  - BHV-CATALOG-050
  - BHV-CATALOG-051
  - BHV-CATALOG-052
  - BHV-CATALOG-053
  - BHV-CATALOG-054
  - BHV-CATALOG-055
  - BHV-CATALOG-057
  - BHV-CATALOG-058
  - BHV-CATALOG-059
  - BHV-ROBUST-003
  - BHV-ROBUST-004
---

# Absent is not the same as malformed

## Promise

A missing catalog file is created from a commented template. A catalog file that exists but cannot be read
or parsed is reported by name and is never written to, so a file the user hand-edited is never lost.

## Why

[SPEC, catalog bootstrap](../../../SPEC.md#catalog-bootstrap) keeps the three startup states deliberately
distinct, and says silently replacing a broken catalog "would destroy the user's own configuration".
The [design decisions](../../DECISIONS.md#catalog-and-configuration) give the same reason: absent and
broken are different situations. The catalog file is the app's entire configuration, so losing it loses
the game list and the backup folder at once.

## Failure modes it guards against

- A typo in a hand-edited file (a missing comma, an unclosed brace) being "fixed" by overwriting it
  with the empty seed template.
- A startup that refuses to open the window because the catalog is broken, leaving the user no way to
  read the error. Startup has no fatal path: the error is reported in the running window and the app
  continues with an empty list.
- A Refresh onto a file that has become malformed emptying the list the user is working from.

## v1 behaviour

- `GameCatalog.LoadAsync` writes only when `File.Exists(path)` is false, and then writes the seed
  template with `Seeded: true` (`src/SavegameBunker/Services/GameCatalog.cs#L78-L97@v1.0.2`). If even that write fails, the result
  is a fatal error that names the path.
- A file that exists is read and parsed; a read failure, invalid JSON, empty content or a null `games`
  list returns a `CatalogLoad` with `FatalError` set and an empty catalog, and the file is not touched
  (`src/SavegameBunker/Services/GameCatalog.cs#L99-L131@v1.0.2`). No exception crosses the boundary.
- `OnStartup` always builds the window and the view model from the `CatalogLoad` it receives
  (`src/SavegameBunker/App.xaml.cs#L178-L199@v1.0.2`); `MainViewModel.ReportLoad` then shows the fatal error in the status
  line and an error dialog (`src/SavegameBunker/ViewModels/MainViewModel.cs#L807-L814@v1.0.2`).
- Refresh reports a malformed file exactly as at startup and leaves the previously loaded rows on screen
  (`src/SavegameBunker/ViewModels/MainViewModel.cs#L1153-L1171@v1.0.2`).
- Which catalog is loaded is stateless: a path on the command line, else `games.json` beside the
  executable (`src/SavegameBunker/Services/GameCatalog.cs#L60-L69@v1.0.2`).

## v2 change

The milestone keeps the rule as a guardrail ("catalog loading keeps v1's rules: an absent catalog
is seeded, a malformed one is reported and left untouched"), and adds only that the loaded catalog is
never chosen silently.

Phase 3 adds three rules around it. A catalog whose folder is missing or unreachable is reported as
`CatalogFolderUnavailable`; the folder is never created and no file is seeded anywhere else
(CAT-02, BHV-CATALOG-054 and 055). A fully malformed catalog gives a session with no baseline, so no
save can ever write over it (D-07, BHV-CATALOG-047), and a file over the size limit is rejected before it
is read (BHV-CATALOG-057 and 059). For a catalog that does load, the writer never loses a hand edit
either: a save is refused when the file changed since the load (D-01, BHV-CATALOG-039), refused while
entries are damaged (D-06, BHV-CATALOG-045), and keeps the previous file as `<name>.bak` through a temp
and a rename before the session's first write (D-03 to D-05, BHV-CATALOG-041, 052 and 053).
