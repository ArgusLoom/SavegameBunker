---
last_mapped_commit: a901839af973db327fd11d7a880b048a02631b8a
last_mapped_at: 2026-12-21
---
# Technology Stack

**Analysis Date:** 2026-12-21 (v2.0 milestone, Phase 7 of 9). The rules behind the stack are in
`CLAUDE.md` (Hard constraints); this page lists what is there.

## Languages

- C# (the .NET 10 SDK's default language version, `Nullable` and `ImplicitUsings` on) for all code.
- XAML for the WPF views of `src/SavegameBunker.App/` and the frozen v1 app in `legacy/SavegameBunker/`.
- JSON for the catalog `games.json`, the embedded table `src/SavegameBunker.Core/KnownGames/known-games.json`,
  the archive manifest, the restore journals and `settings.json`.
- PowerShell 7 for the repository scripts in `scripts/` (wiki lint, skip gate, Linux test leg, v1 test inventory).
- Python 3 only for the user-guide toolchain (`zensical`) and `scripts/verify_help_pack_hrefs.py`.

## Runtime

- .NET 10 LTS. `global.json` pins SDK `10.0.400` with `rollForward: latestFeature`.
- `src/SavegameBunker.Core`: `net10.0`, no Windows or WPF API, so it builds and is tested on Linux too.
- `src/SavegameBunker.App`: `net10.0-windows`, `WinExe`, WPF, `Version 2.0.0`, assembly name still
  `SavegameBunker.App` while v1 and v2 coexist.
- `legacy/SavegameBunker`: the shipped v1 app (v1.0.2), frozen until Phase 9 deletes it.
- `Directory.Build.props` sets `EnableWindowsTargeting`, so the WPF compile is also checked on Linux.

## Packages

**Shipped (App only, exactly two):** `WPF-UI` 4.3.0 and `CommunityToolkit.Mvvm` 8.4.2. Core ships none.

**Build-only:** `Microsoft.CodeAnalysis.BannedApiAnalyzers` 5.6.0 with `PrivateAssets="all"` in every v2
project (`src/Directory.Build.props`, `tests/Directory.Build.props`).

**Test-only:** `xunit.v3.mtp-off` 4.0.4, `xunit.runner.visualstudio` 4.0.2, `Microsoft.NET.Test.Sdk` 18.12.0,
`Microsoft.Extensions.TimeProvider.Testing` 10.11.1.

No DI container, logging library, serialization library or auto-update framework. Trimming is off.

## Base class library in use

- `System.Text.Json` (`JsonNode`, strict reader) for catalog, manifest, journal and settings.
- `System.IO.Compression` for archives, only behind `IFileOperations` (`PhysicalFileOperations`).
- `System.Security.Cryptography.IncrementalHash` for SHA-256 of saves and archives; `Crc32` is hand-written in Core for legacy archives.
- `TimeProvider` for every clock read; `FakeTimeProvider` in tests.
- `System.Resources` (`Strings.resx`) for every user-facing sentence.

## Strictness

`src/Directory.Build.props` and `tests/Directory.Build.props` set `TreatWarningsAsErrors`,
`AnalysisLevel 10.0-all`, `Nullable` and `ImplicitUsings`. They import the root file first, so nothing
of it reaches `legacy/`. Suppressions live in `src/.editorconfig` with a reason per line, never in `NoWarn`.

## CI

- `.github/workflows/test.yml`: job `test` on `windows-latest` (whole solution) and job `test-linux` on
  `ubuntu-latest` (Core tests and the V2 acceptance suite). Both end with the pending-skip gate
  `scripts/check-test-skips.ps1`. Runs on pushes to `dev/refactoring` and `main` and on pull requests to `main`.
- `.github/workflows/wiki-lint.yml`: `scripts/lint-wiki.ps1` over `docs/wiki/` and `tests/`.
- `.github/workflows/release.yml` and `pages.yml`: release on `v*` tags after `test.yml`. They still
  publish v1 from `legacy/` until Phase 9 points them at `src/`.

---

*Stack analysis: 2026-12-21*
