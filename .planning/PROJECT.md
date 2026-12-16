# SavegameBunker

## What This Is

SavegameBunker is a Windows 11 desktop application (WPF, .NET 10 LTS, WPF-UI Fluent dark shell)
that backs up PC game save data to a folder the user chooses and restores it again. Games and the
backup destination both live in one catalog file, edited from the UI or by hand, with an optional
known-games scan (about 1,000 curated entries) that can find and add several games' save folders in one
pass. It also does bulk work: checkbox selection with "Back up selected" and "Restore selected", a
real-time name search, and keyboard access to per-row actions. It is a single-user, offline,
local-only tool — no accounts, no network, no registry access. Ships as a single self-contained
`.exe` that needs no .NET runtime installed and seeds its own catalog on first run.

## Core Value

A user can put a game's save data somewhere safe and get it back again, from one window, and can
see at a glance whether either action is worth doing right now.

## Current Milestone: v2.0 Architecture rebuild

**Goal:** Rebuild SavegameBunker so that every safety promise is structurally enforced and
provably tested instead of held by comments and discipline; the user notices only fewer odd
states, clearer messages, more accurate status and the ability to cancel.

**Target features** (phases 1–9; full plan, owner decisions OD1–OD17 and rejected options in
`.planning/MILESTONE-CONTEXT.md` as of commit `8f89bc3`):
- Knowledge capture: `docs/wiki/` with lint in CI, fixture corpus, black-box acceptance suite
  proven against v1 through `V1Driver`, v1 test inventory, feature inventory and UI acceptance
  script
- Skeleton and contracts: v1 moved to `legacy/`; `SavegameBunker.Core` (`net10.0`) and
  `SavegameBunker.App` (WPF); architecture tests, strict build, API bans proven by failing
  fixtures; `GameId`/`ArchiveName`, typed outcomes, `.resx` strings, `TimeProvider`,
  cancellation, `IFileOperations`, operation-queue contract, `V2Driver`
- Catalog: overlap rule on resolved paths (OD1), compare-before-replace writes, catalog
  resolution order, single instance (OD14)
- Backup and status: `Snapshot`/`Diff`, `EnsureBackup`, manifest inside every archive (OD12),
  persisted hashes, skip-if-unchanged with "Back up anyway" (OD8), legacy reader for v1 archives
- Restore: ask first (OD13), `RestorePlan` journal, recovery state table, swap at a link's
  target, call-index crash-point tests and a recovery drill; then `legacy/` is deleted
- Design: screenshot inventory, main-window variants, owner decision, `UI-SPEC.md` (OD16)
- App shell and remaining UI: one operation queue as state, small thread-agnostic view models,
  Cancel, crash-recovery prompt, overlap fix with backup-root change, `settings.json` (OD2),
  file log, every v1 function and shortcut kept
- Cutover: SPEC/DECISIONS/CLAUDE.md/README/user guide/CHANGELOG for v2, deterministic release
  build, v2.0.0 release with a v1 fallback note

**Previous milestone:** v1.0.1 — Hardening & Refactoring — released (phases 01–02, archived
under `.planning/milestones/v1.0.1-phases/`).

## Requirements

### Validated

<!-- Implemented, tested, and confirmed working via UAT. -->

- Catalog loading, seeding and validation.
- Path resolution incl. `%DOCUMENTS%`/`%SAVEDGAMES%`/`%APPDATA%`/`%LOCALAPPDATA%`/`%USERPROFILE%`,
  forward slashes accepted.
- One authoritative catalog reaching the build output.
- Catalog chosen by command-line argument with `backupRoot` relative to it.
- Add Game dialog with known-games type-ahead suggestions, drag-and-drop, PCGamingWiki lookup, and
  template-resolution preview.
- Off-UI-thread save-status scanning, sortable grid, merged relative-time Status cell.
- Crash-safe backup writes (temp-name-then-rename, reopen-and-verify), row-scoped progress ring,
  bulk "back up all changed", free-space advisory.
- Restore: safety-backup → temp-sibling-extract → rename-aside → rename-in, three-step progress
  bar, corrupt/mismatch/locked-folder handling, archive delete.
- Known-games scan: bounded-parallel sweep, shared-template and already-known dedup, collision
  refusal by name, stable per-entry ids.
- Checkbox selection per-row + header select-all; "Back up selected" / "Restore selected"
  (per-game confirmation, strictly sequential); real-time name search.
- Startup reminder for games with unbacked-up changes; startup backup-destination health check.
- Alt-key toolbar access, Ctrl+B/Ctrl+R row actions; dialogs usable at 125–150% text scaling.
- Minimal shippable UI, plain-language crash handling (dispatcher and unobserved-task paths),
  self-contained single-file `.exe`, Windows High Contrast (dark case) followed.

Covered by 555+ xUnit tests in `tests/SavegameBunker.Tests/`.

v2.0, validated by phase:

- ✓ KNOW-01 to KNOW-10, knowledge capture (wiki with lint in CI, fixture corpus, black-box acceptance
  suite green against v1 through `V1Driver`, v1 test inventory, feature inventory, UI acceptance
  script) — Phase 1, verified, Nyquist-validated and threat-verified 2026-12-09
- ✓ BAK-01 to BAK-15, backup and status (self-describing verified archives, one snapshot comparison for
  status and skip-if-unchanged, legacy archives readable, scan and relocator on v2) — Phase 4, verified,
  UAT complete and threat-verified 2026-12-11; real-OneDrive check deferred to before Phase 9
- ✓ RST-01 to RST-07 and RST-09 to RST-13, restore engine (ask first, verified safety copy, swap at a
  link's target, write-once journal, recovery state table, crash-point tests) — Phase 5, verified and
  threat-verified, UAT complete 2026-12-16; the prompts and startup calls follow in Phase 7, and three
  OneDrive and mounted-volume cases were accepted without a test run and move to the Phase 7 UAT

### Active

v2.0 scope: `.planning/REQUIREMENTS.md` (REQ-IDs) and `.planning/ROADMAP.md`. In v2.0 by owner
decision: cancel-in-flight, `settings.json` (OD2), logging, the overlap rule (OD1), single
instance (OD14), skip-if-unchanged (OD8). Deferred to v2.1 (OD10): mutation testing, SBOM,
winget. Deferred beyond v2.0: online known-games source (OD7), High Contrast, screen-reader
support, Alt access keys.

Candidates not yet scoped into a milestone, carried in `.planning/WISHLIST.md`:

- Proactive, scheduled backup reminder — today's startup nudge is one-time per session, not a
  recurring schedule.
- Extensible known-games table — the about-1,000-entry table is embedded in the `.exe` and can only grow
  by rebuilding from source.
- `DialogService.Error` is fire-and-forget; `Confirm` blocks on `.GetResult()` from a worker
  thread — two `Report()` calls racing from different background operations could show two
  overlapping dialogs or silently drop one.

Already-known v2 candidates: per-game backup destination override, backup pruning/retention,
catalog entry edit/remove, cancel-in-flight, `settings.json`, logging.

### Out of Scope

Boundaries, not backlog.

- **Launching games** — Steam, the Start menu and the desktop already do it.
- **Uninstalling games** — Windows' Apps & Features does it.
- **Registry / installation detection** — nothing in the product consumes `InstallLocation` or
  `UninstallString`; save data is install-independent.
- **Automatic detection of unknown games** — partially addressed by the known-games scan; true
  auto-discovery of arbitrary games remains out of scope.
- **Cloud backup / cloud sync** — the destination is a local folder the user picks; no service
  dependency, no accounts.
- **Automatic backup pruning** — listing and deleting a single backup is in scope; retention
  policies are not.
- **Support for other operating systems** — the design leans on Windows volume semantics and WPF.
- **Save data encryption** — backups are plain ZIPs; encryption would block manual recovery.
- **Auto-update** — the deliverable is a hand-copied `.exe`.
- **Localization** — UI text language is irrelevant; code and comments stay English. (The user
  guide itself is bilingual, English/German.)
- **Light Windows High Contrast theme** — the app's single fixed HighContrast dictionary is dark;
  a user on a *light* contrast theme still gets a dark window (accent colors correctly follow the
  OS palette, the window ground does not).

## Context

SavegameBunker started as a brownfield repo with a larger scope — `RegistryScanner`,
`LaunchService`, `UninstallService` alongside `BackupService`, `PathResolver` and `GameCatalog`.
Those three and the installed/not-installed model were deleted early on, since Steam and Windows
already cover launching and uninstalling. The rest of the app — catalog editing, save-status
scanning, the known-games scan, backup, restore, the WPF-UI Fluent shell, resilience (crash
handling, per-row progress, plain-language errors), bulk selection/search, startup health checks,
and keyboard/text-scaling accessibility — shipped together as v1.0.

**Current codebase state:** ~9,750 LOC (C# + XAML), 555+ xUnit tests, `net10.0-windows` WPF, x64,
SDK pinned to .NET 10 LTS. Two shipping NuGet dependencies (WPF-UI 4.3.0, CommunityToolkit.Mvvm
8.4.2) — the original zero-dependency rule was amended for a theme dictionary and MVVM source
generator that don't threaten control-flow readability. Hand-rolled MVVM otherwise;
`IDialogService` is the only UI seam.

**Known carried-forward items** (see `.planning/WISHLIST.md` for full detail):
- Light Windows High Contrast theme stays dark (documented limitation, see Out of Scope above).
- `BackupService`/`RestoreService`'s own success messages diverge slightly from the UI copywriting
  contract — cosmetic.
- v2 candidates — per-game backup destination override, backup pruning, catalog entry edit/remove,
  cancel-in-flight, `settings.json`, logging.
- Backup/restore verification compares entry names and lengths only, never a checksum (.NET has no
  CRC-32 validation on read) — SPEC.md *Known limits*.
- Two writers (a second row action, or bulk backup) can still run concurrently against *different*
  rows with no cross-row lock — same-row and preflight-window collisions are closed, and a per-row
  action against a *running bulk operation* is blocked; two unrelated per-row actions in parallel
  remain possible by design (different save folders, no data-corruption risk).
- `IdSlug` has no length cap — an overlong id fails with `PathTooLong` only at write time, not at
  entry. Phase 2's `GameId` (plan 02-07) copies the character rule and adds no length cap either.

**Deliverable definition (met):** a self-contained `SavegameBunker.exe` runs on a clean Windows 11
machine with no .NET runtime install, seeds its own `games.json`, backs up and restores saves, and
survives a removable drive changing letter.

## Constraints

Derived from `SPEC.md`. No ADRs exist, so nothing here is decision-locked — these are
specification constraints and may be revised only by revising the SPEC.

- **Tech stack**: .NET 10 LTS / C#, WPF, WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2, `net10.0-windows`, x64
- **Platform**: Windows 11 only — volume semantics and WPF have no cross-platform path
- **Dependencies**: exactly two shipping NuGet packages (WPF-UI, CommunityToolkit.Mvvm); no DI
  container, no logging library, no serialization library, no auto-update framework; test-only
  packages (xUnit) are the separate exception. v2.0 (OD3, plan 02-04) rewords this to "exactly two
  *shipped* packages" so build-only analyzers (`PrivateAssets=all`) are allowed
- **Data**: the catalog file holds `backupRoot` and the games; it comes from a command-line
  argument or `games.json` next to the .exe; absent means seed a template, malformed means report
  and never overwrite
- **Paths**: forward slashes accepted everywhere; a relative `backupRoot` resolves next to the
  catalog file
- **Backup target**: the configured `backupRoot`, any folder at all, including one on the save
  data's own volume — never redirected, never refused, no warning
- **Backup path**: `<backupRoot>\<id>\<yyyy-MM-dd_HHmmss>.zip`, written under a temporary name and
  renamed on success, then verified by reopening
- **Restore order**: safety backup → extract to temp sibling → remove old → rename in. No other
  order is acceptable
- **Error handling**: every filesystem operation is guarded; failures surface via `OperationResult`
  through `MainViewModel.Report()`; no silent failures and the app must never crash — both the
  dispatcher and unobserved-task exception paths are caught and reported
- **Threading**: every filesystem operation runs off the UI thread
- **UI**: WPF-UI Fluent dark shell, fixed green accent, one grid with per-row actions, merged
  Status cell, plus Add game / Scan / Refresh / Open catalog file / Change backup folder; Windows
  High Contrast (dark) followed; no onboarding, no settings screen

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Remove Uninstall and Launch | Both duplicate functionality Windows and Steam already provide; together they were the only consumers of the registry layer | ✓ Good |
| Drop the registry layer entirely with them | With no consumer for `InstallLocation`/`UninstallString`, keeping the scanner would serve nothing | ✓ Good |
| All actions independent of installation status | Save data outlives an uninstall; archiving saves of a just-removed game is a primary use case | ✓ Good |
| Seed `games.json` when absent, never when malformed | Absent and broken are different situations; overwriting a broken catalog would destroy user configuration | ✓ Good — verified end-to-end on a clean-machine walkthrough |
| In-app "Add game" dialog | Hand-editing JSON was too high a barrier for the app's one job | ✓ Good — later extended with known-games suggestions, drag-and-drop and a wiki lookup |
| Automatic pre-restore backup, taken as an ordinary backup | Makes restore recoverable using the existing backup path instead of a second mechanism | ✓ Good |
| Show a save-vs-backup comparison per row | Turns backup and restore from gambles into decisions | ✓ Good |
| Backup destination is a user-configured folder, same-disk allowed, no warning | Same-disk backups still cover deletion, corruption and bad patches, the case saves are actually lost to; a warning on a deliberate configuration is noise | ✓ Good — no complaints raised |
| `DriveType.Removable` is not a rule anywhere | External USB SSDs and HDDs report as `Fixed`; volume type only picks a starting folder for the picker | ✓ Good |
| `backupRoot` lives in the catalog file, not in a `settings.json` | Catalog-level, not machine-level; pointing the .exe at a different catalog brings its destination with it | ✓ Good — no `settings.json` was ever added |
| Catalog path accepted on the command line; relative `backupRoot` resolved next to it | Makes one .exe drive any number of catalogs, and survives a changing drive letter | ✓ Good — verified directly on a removable drive |
| JSON kept over XML or INI, with forward slashes accepted | Doubled backslashes were JSON's one real hand-editing hazard; accepting `/` removes it | ✓ Good |
| Self-contained single-file publish as the exit gate | Success metric is "another Windows 11 user runs it with no setup" | ✓ Good — verified on a clean machine with no .NET runtime |
| Add a test project (xUnit) even though SPEC did not mention testing | Filesystem flows with hand-rolled path and archive handling cannot be re-verified by hand on every change | ✓ Good — grew to 555+ tests, caught real regressions |
| Amend zero-NuGet rule to exactly-two (WPF-UI, CommunityToolkit.Mvvm) | Neither a theme dictionary nor an MVVM source generator threatens control-flow readability, the rule's original target | ✓ Good |
| Windows High Contrast: follow OS palette | Accessibility — the app must not force its fixed dark theme on a user who has opted into a system contrast theme | ⚠️ Revisit — works for dark contrast schemes; a light contrast scheme still renders the window dark |
| Free-space check is advisory only, never a gate | Backup destination choice is the user's; a warning on a deliberate configuration is noise | ✓ Good |
| Per-row keyboard shortcuts (Ctrl+B/Ctrl+R) route through the existing RelayCommands | One command implementation for keyboard and mouse; no parallel code path to drift | ✓ Good |
| Block per-row backup/restore while a bulk operation runs | A per-row action on an unrelated row could otherwise start concurrently with a bulk run | ✓ Good |
| REF-02's ~700-line `MainViewModel.cs` ceiling accepted as measured (1,556 total / 761 code-only) rather than re-split further | Not reachable under the phase's own constraints (no abstraction beyond the named seams, XML docs explaining why); owner accepted the measured figure — Phase 2 (2026-11-17) | ✓ Good — accepted, no further split attempted |
| Phase 1 exit gate: `ExitGatePassed = $true`, skip allowance stays empty | From here on the CI lint treats missing tests, unknown trait IDs, missing `@v1.0.2` files and uncovered features as errors, so the knowledge base cannot silently rot | ✓ Good |
| `V1MessageMap` fails closed: unmapped, empty or ambiguous v1 text throws | A mapping that guesses would let a wrong v1 outcome pass as truth; every message site was reviewed against `v1.0.2` | ✓ Good |
| Decision-changed tests are tagged `[Trait("Decision", "ODn")]` and skipped only on `_V1` classes, tied to that trait by the skip gate | The suite holds the v2 expectation now, and v1 cannot quietly satisfy a decision it never implemented | ✓ Good |
| Layout generators refuse paths outside a TempRoot and through links inside it; `TransientSharingViolation` kept for UD-3 | Tests run with the developer's rights; a wrong argument must not delete anything outside the test root | ✓ Good |
| The intermittent v1 test `MainViewModelBusyTests.Two_overlapping_row_backups...` is not fixed | `tests/SavegameBunker.Tests` stays identical to `v1.0.2` until ARCH-01 deletes it; BHV-UI-002 holds the behaviour | — Pending (ends with plan 02-14, which deletes `tests/SavegameBunker.Tests`) |
| ARCH-04 also bans `Microsoft.Win32.Registry`/`RegistryKey` in every v2 project | Gives the no-registry invariant a build-enforced check, which no black-box behaviour test can provide | — Pending (plans 02-03 and 02-04; verified by BHV-BUILD-001) |
| Phase 2 skips `/gsd-discuss-phase`; `MILESTONE-CONTEXT.md` is the locked-decision document | All owner decisions for the phase were already made (OD3, OD4, OD11, OD13, OD15, OD17, OD20-OD22) | — Pending |
| Phase 2 cross-AI review scoped to the contracts and the mutation inventory, not ban-list syntax (owner, 2026-12-10) | A wrong contract is expensive to change in phases 3-8; ban syntax is already proven by failing fixture builds (plans 02-03, 02-04) | — Pending |
| `tests/SavegameBunker.FixtureGen` moves into `legacy/` rather than a named ARCH-02 exception | It runs only against v1; ARCH-02 lets only `Acceptance.V1` reference `legacy/` | — Pending (plan 02-14) |
| Every ARCH-07 leaf is copied in Phase 2, not when first consumed | ARCH-07 lists all of them; copying now keeps phases 4, 7 and 8 free of leaf porting | — Pending (plans 02-07, 02-09, 02-10) |
| Phase 4 planner defaults A1-A11, D-P1, D-R1, the BAK-07 reading, the relocator root check and the sweep order accepted (decided by Claude on the owner's delegation, 2026-12-11) | Each errs toward safety (a needless backup or verification over a wrong up-to-date) and is reversible in one line; see `.planning/phases/04-backup-and-status/04-UAT.md` | ✓ Good |
| When the rename of the old folder to trash fails after the new saves are in, recovery ends as completed with the leftover named and the journal deleted (owner, 2026-12-16) | Matches the recovery state table in plan 05-01; the old folder stays on disk and is reported, so nothing is lost | ✓ Good |

## Evolution

This document evolves at phase transitions and milestone boundaries.

**After each phase transition** (via `/gsd-transition`):
1. Requirements invalidated? → Move to Out of Scope with reason
2. Requirements validated? → Move to Validated with phase reference
3. New requirements emerged? → Add to Active
4. Decisions to log? → Add to Key Decisions
5. "What This Is" still accurate? → Update if drifted

**After each milestone** (via `/gsd-complete-milestone`):
1. Full review of all sections
2. Core Value check — still the right priority?
3. Audit Out of Scope — reasons still valid?
4. Update Context with current state

---
*Last updated: 2026-12-16 after Phase 5 (Restore) completion*
