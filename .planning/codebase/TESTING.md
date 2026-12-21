---
last_mapped_commit: a901839af973db327fd11d7a880b048a02631b8a
last_mapped_at: 2026-12-21
---
# Testing

**Analysis Date:** 2026-12-21. Local run on the Windows dev host: 3246 passed, 0 failed, 61 skipped.

## Projects

| Project | Target | What it proves | Runs on |
|---------|--------|----------------|---------|
| `tests/SavegameBunker.Core.Tests` | net10.0 | engine units and integration over real temp folders; architecture, ban-list and convention guards (`Architecture/`, `Guards/`); crash sweeps over restore | Windows, Linux |
| `tests/SavegameBunker.Acceptance` | net10.0 | black-box contracts per slice (`Contracts/`: Paths, Catalog, Backup, BackupLayout, Status, Scan, Restore, Robustness) run against `V2Driver` (`V2/`); layout generators and the fixture corpus | Windows, Linux |
| `tests/SavegameBunker.Acceptance.V1` | net10.0-windows | the same contracts against `V1Driver` over `legacy/`; deleted in Phase 9 | Windows |
| `tests/SavegameBunker.App.Tests` | net10.0-windows | view models over `FakeEngine` or the real engine (`Harness/EngineRig`, `WorldRig`, `ManualDispatcher`, `FakeDialogs`); real windows on an STA thread (`Harness/StaHost`, `Views/`) with binding-error traces | Windows |
| `tests/SavegameBunker.Drill` | exe | the fresh-process recovery drill the restore crash tests start | Windows |
| `tests/Shared` | source | `PathCanonicalizerContract.cs`, shared by the Windows and portable canonicalizer tests | — |

## Commands

```powershell
dotnet build SavegameBunker.sln -c Release -warnaserror
dotnet test tests/SavegameBunker.Core.Tests -c Release --no-build          # the suites are independent:
dotnet test tests/SavegameBunker.App.Tests -c Release --no-build           # run them side by side
dotnet test tests/SavegameBunker.Acceptance -c Release --no-build
dotnet test tests/SavegameBunker.Acceptance.V1 -c Release --no-build
pwsh -NoProfile -File scripts/test-linux-leg.ps1                           # Core and V2 acceptance in the SDK container
pwsh -NoProfile -File scripts/lint-wiki.ps1
```

Use Release while the owner has the app open: a Debug build fails on the locked output.

## Rules

- **Progress metric:** passing `_V2` acceptance results, printed by the skip gate as
  `V2 progress: <passed> of <total>`. Last recorded: 354 of 357 (2026-12-16; the other 3 are platform skips).
- **Skip reasons:** `pending:` (not built yet; `scripts/skip-allowance.json` allows none now),
  `decision:` (v1 behaviour changed by an owner decision, V1 classes only), `platform:` (the host cannot
  build the case, e.g. symlinks without the privilege).
- **No sleeps.** Waits are tasks, gates (`TaskCompletionSource`) or `FakeTimeProvider`. The test host has no
  `SynchronizationContext`, so assert settled state with a wait (`Queue.Drained`, `UntilAsync`), not a snapshot.
- **Real disk, no mocks of the filesystem.** Fault injection goes through a wrapping `IFileOperations`
  (`Core.Tests/Faults/`), never through a mock library.
- **Behaviour IDs.** 1314 `[Trait("Behavior", …)]` attributes; the wiki lint fails on a test that names an
  unknown ID and on an entry that names a missing test.
- **The App test host** creates `App` with `ResourcesOnly`, so it never runs the real start (log, settings,
  single-instance guard of the machine).

## Known intermittent tests

- `CatalogLoadTests.A_catalog_path_that_does_not_resolve_within_the_time_limit_is_unavailable_without_waiting` failed once under load.
- `RestoreContract_V2.A_restore_that_needs_no_safety_backup_still_reports_all_three_steps` failed once
  under load (2026-12-18), not reproduced in four loaded runs.

---

*Testing analysis: 2026-12-21*
