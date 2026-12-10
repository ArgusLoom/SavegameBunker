---
type: invariant
description: "The app never reads the registry, detects installs, launches games or uninstalls them, and every action works whether or not the game is installed"
last_verified: 2026-12-10
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/KnownGamesScanner.cs#L7-L22@v1.0.2
  - src/SavegameBunker/Services/PathResolver.cs#L6-L24@v1.0.2
  - src/SavegameBunker/Services/KnownFolders.cs#L5-L19@v1.0.2
  - SPEC.md#scope-v1
  - SPEC.md#non-goals-explicitly-out-of-scope
  - docs/DECISIONS.md#scope
verified_by:
  - BHV-BUILD-001
---

# No registry, no install detection

## Promise

SavegameBunker does not touch the Windows registry. It does not read `InstallLocation` or
`UninstallString`, does not detect whether a game is installed, and does not launch or uninstall games.
Backup, restore and every other action work the same whether or not the game is installed.

## Why

[SPEC, scope](../../../SPEC.md#scope-v1) says save data outlives an uninstall and that archiving the saves
of a game you just removed is a primary use case. The
[non-goals](../../../SPEC.md#non-goals-explicitly-out-of-scope) drop launching (the Steam library, the
Start menu and the desktop already do it), uninstalling (Windows Apps and Features does it) and
installation detection ("nothing left in the product needs it"). The
[design decisions](../../DECISIONS.md#scope) record that these were the only reasons to read the registry,
and [CLAUDE.md](../../../CLAUDE.md) forbids adding them back.

## Failure modes it guards against

- A button disabled, or an action refused, because the game is not found as installed.
- The whole registry layer coming back for one redundant button (launch), as SPEC puts it.
- Installation status leaking into the UI as a second, contradicting signal next to the save status.
- Scan turning into automatic detection of unknown games. Scan only checks the bundled known-games table
  against this PC's save folders.

## v1 behaviour

- Save locations come from path templates in the catalog, expanded by `PathResolver` from environment
  variables and from two pseudo-variables, `%DOCUMENTS%` and `%SAVEDGAMES%`. The latter is read through
  `SHGetKnownFolderPath`, not the registry (`src/SavegameBunker/Services/PathResolver.cs#L6-L24@v1.0.2`,
  `src/SavegameBunker/Services/KnownFolders.cs#L5-L19@v1.0.2`).
- `KnownGamesScanner` only resolves the bundled table's templates and looks at the folders they name
  (`src/SavegameBunker/Services/KnownGamesScanner.cs#L7-L22@v1.0.2`).
- A search of the v1 source for `registry` (case-insensitive) finds nothing at the tag
  (`git grep -i registry v1.0.2 -- src`). The one `Microsoft.Win32` reference is WPF's
  `OpenFolderDialog` in `DialogService`, which is not registry access.
- The row buttons never depend on installation status; Restore is disabled only while `backupRoot` is
  unset or unreachable (SPEC, UI section).

## v2 change

None. The rebuild keeps the scope exactly: no registry, no launch, no uninstall, no install detection.

v2 also enforces it at build time: ARCH-04 bans `Microsoft.Win32.Registry` and `Microsoft.Win32.RegistryKey` in every
v2 project through BannedApiAnalyzers, so a registry call fails the build. No black-box behaviour test can show
the absence of a registry read, so [BHV-BUILD-001](../behaviors/build-enforcement.md) proves the ban instead:
a fixture project that calls the registry must fail its own nested build with `error RS0030` at the documented
line. The assembly-reference tests of Core and App are the second layer for anything the symbol ban misses.
