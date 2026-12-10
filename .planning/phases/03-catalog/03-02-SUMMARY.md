---
phase: 03-catalog
plan: 02
subsystem: catalog
tags: [single-instance, mutex, overlap, tests, wiki, spec, decisions]

requires:
  - phase: 03-catalog
    provides: "CatalogService, CatalogSession, CatalogLoad, LayoutChecker, BoundedCanonicalizer, the Catalog slice on V2Driver (plan 03-01)"
provides:
  - "SingleInstanceGuard (Global\\SavegameBunker.<SID> mutex) wired into App.OnStartup and OnExit"
  - "StartupErrorBox.ShowWarning and three second-instance strings"
  - "CatalogService.RecordOpenCatalogAsync, ReadOpenCatalogMarker, ClearOpenCatalogMarkerAsync (open-catalog.txt)"
  - "Core tests BHV-CATALOG-039 to 059, BHV-LAYOUT-001 to 014, BHV-INSTANCE-006 and 007"
  - "App tests BHV-LAYOUT-015 to 018 and BHV-INSTANCE-001 to 005"
  - "Wiki pages layout-overlap and single-instance; SPEC.md and docs/DECISIONS.md v2.0 notes"
  - "Phase 3 exit: V2 progress 151 of 357"
affects: [phase-04-backup, phase-05-restore, phase-07-app]

requirements-completed: [CAT-01, CAT-02, CAT-03, CAT-04, CAT-05, CAT-06]

actuals:
  tokens: 32000
  tasks: 4
  commits: 4
plan_head_before: 73081f9d1e3ba3a770b5a313e4c181a7cc928801
plan_head_after: d29f07a442730977cee3822c61f207ad8c98d818

tech-stack:
  added: []
  patterns:
    - "Process-wide static root keeps a native handle guard alive; Dispose clears the root and closes the handle, never ReleaseMutex"
    - "Test world helper (CatalogWorld) plus a scripted canonicalizer to hold a resolve open on a FakeTimeProvider"
    - "Windows-only path spellings are proven in App.Tests through AppComposition.CreateEngine().Layout"

key-files:
  created:
    - src/SavegameBunker.App/Infrastructure/SingleInstanceGuard.cs
    - tests/SavegameBunker.Core.Tests/Catalog/CatalogWorld.cs
    - tests/SavegameBunker.Core.Tests/Catalog/ScriptedCanonicalizer.cs
    - tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs
    - tests/SavegameBunker.Core.Tests/Catalog/CatalogLoadTests.cs
    - tests/SavegameBunker.Core.Tests/Catalog/CatalogFaultTests.cs
    - tests/SavegameBunker.Core.Tests/Catalog/OpenCatalogMarkerTests.cs
    - tests/SavegameBunker.Core.Tests/Layout/LayoutCheckerTests.cs
    - tests/SavegameBunker.App.Tests/LayoutWindowsFixtureTests.cs
    - tests/SavegameBunker.App.Tests/SingleInstanceGuardTests.cs
    - docs/wiki/behaviors/layout-overlap.md
    - docs/wiki/behaviors/single-instance.md
  modified:
    - src/SavegameBunker.App/App.xaml.cs
    - src/SavegameBunker.App/StartupErrorBox.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - src/SavegameBunker.Core/Catalog/CatalogService.cs
    - tests/SavegameBunker.Core.Tests/TestEngine.cs
    - docs/wiki/behaviors/catalog-save.md
    - docs/wiki/behaviors/catalog-load.md
    - docs/wiki/invariants/absent-versus-malformed-catalog.md
    - docs/wiki/pitfalls/final-paths-on-windows.md
    - docs/wiki/pitfalls/overlapping-backup-and-save-folders.md
    - docs/wiki/index.md
    - docs/wiki/log.md
    - SPEC.md
    - docs/DECISIONS.md
    - .planning/ROADMAP.md
    - .planning/STATE.md

key-decisions:
  - "The guard's internal factory is Func<string, Mutex?>: null means another copy holds the name, so a test can throw UnauthorizedAccessException through the same seam"
  - "The marker is written through a temp and a rename (ReplaceFileAsync or PublishNewAsync) and read synchronously; a stale marker after a crash is accepted"
  - "OnExit bounds the marker clear with Task.WaitAsync(2 s, TimeProvider.System) because Task.Wait(TimeSpan) is banned"
  - "Windows-only spellings run in App.Tests; the loopback admin-share test skips with platform: windows-paths smb-loopback on hosts without admin shares"

duration: about 20 min (22:18Z to 22:37Z)
completed: 2026-12-10
status: complete

coverage:
  - id: D1
    description: "Single-instance guard, second-copy notice and open-catalog marker (CAT-06)"
    requirement: "CAT-06"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/SingleInstanceGuardTests.cs#BHV-INSTANCE-001..005; tests/SavegameBunker.Core.Tests/Catalog/OpenCatalogMarkerTests.cs#BHV-INSTANCE-006..007"
        status: pass
    human_judgment: true
    rationale: "The notice box and exit code 0 in App.OnStartup are wired but no automated test starts a second WPF process; a person should start two copies once"
  - id: D2
    description: "Writer rules D-01..D-07, CAT-02 and CAT-05 with discriminating Core tests"
    requirement: "CAT-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Catalog#BHV-CATALOG-039..059 (Windows and Linux leg)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Overlap verdicts, spellings, time limit and per-volume slow mark (CAT-03, CAT-04)"
    requirement: "CAT-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Layout/LayoutCheckerTests.cs#BHV-LAYOUT-001..014; tests/SavegameBunker.App.Tests/LayoutWindowsFixtureTests.cs#BHV-LAYOUT-015..016"
        status: pass
    human_judgment: false
  - id: D4
    description: "8.3 and loopback admin-share spellings on the real Windows canonicalizer"
    requirement: "CAT-03"
    verification: []
    human_judgment: true
    rationale: "Both tests skip on the dev host (8.3 names disabled, no admin shares); their proof is the windows-latest CI run, not yet observed"
  - id: D5
    description: "SPEC.md and docs/DECISIONS.md v2.0 notes, progress row 151 of 357"
    requirement: "CAT-01"
    verification:
      - kind: integration
        ref: "scripts/check-test-skips.ps1 prints 'V2 progress: 151 of 357 _V2 result(s) pass.'"
        status: pass
    human_judgment: false
---

# Phase 3 Plan 02: Single Instance, Catalog Tests and Phase Exit Summary

**Per-user Global mutex guard with a second-copy notice through the one exempt MessageBoxW file, 45 discriminating tests for D-01..D-07, CAT-01..CAT-06 mapped as BHV entries, SPEC and DECISIONS v2.0 notes, and the Phase 3 exit gate at 151 of 357.**

## Performance

- **Duration:** about 20 min (22:18Z to 22:37Z)
- **Tasks:** 4 of 4
- **Files:** 29 changed, 2086 insertions, 11 deletions (base `73081f9`)

## Accomplishments

- Task 5: `SingleInstanceGuard` (`Global\SavegameBunker.<SID>`, static root, `UnauthorizedAccessException` counts as running, Dispose never calls `ReleaseMutex`). `App.OnStartup` builds the engine, resolves the catalog path, acquires the guard before any window exists, and on a second copy reads the marker, shows `StartupErrorBox.ShowWarning` and calls `Shutdown(0)`. `OnExit` clears the marker (bounded to 2 s), then closes the guard. MessageBoxW is still declared only in `StartupErrorBox.cs`; the P/Invoke inventory test is green.
- Task 6: BHV-CATALOG-039 to 053, 054 to 057, 058, 059 as Core tests. 058 proves D-01 runs before D-06. 059 proves the size check runs before the read (1 GiB sparse file, under 1 s, under 64 MiB allocated). 052 and 053 run the first save under `FailBefore` and `CrashAfter` at every counted call and assert the safety copy comes first.
- Task 7: BHV-LAYOUT-001 to 014 (Core, portable), 015 to 018 (App, real `WindowsPathCanonicalizer`), BHV-INSTANCE-001 to 007. New wiki pages `layout-overlap.md` and `single-instance.md`.
- Task 8: SPEC.md v2.0 notes (writer rules, CAT-02, one copy per user, overlap refusal), DECISIONS.md rows, ROADMAP row and STATE figure from the gate output.

## Task Commits

1. **Task 5: single-instance guard, notice, marker** - `caf41bc` (feat)
2. **Task 6: writer, load and fault tests** - `744616d` (test)
3. **Task 7: overlap, spellings, time limit, single instance tests** - `6cd4e63` (test)
4. **Task 8: SPEC, DECISIONS, progress row** - `d29f07a` (docs)

The `subst` letter fix in `LayoutWindowsFixtureTests` and this summary go in the close-out commit.

## Gate Results

| Check | Result |
|-------|--------|
| `dotnet build SavegameBunker.sln -warnaserror` | 0 warnings, 0 errors |
| `dotnet test SavegameBunker.sln` (Windows) | Acceptance 206 passed / 209 skipped, App.Tests 129 / 8, Acceptance.V1 348 / 25, Core.Tests 568 / 10; 0 failed |
| `_V2` run + skip gate | 152 passed / 206 skipped, 0 failed, **"V2 progress: 151 of 357 _V2 result(s) pass."** |
| Linux leg (`scripts/test-linux-leg.ps1`) | Acceptance 173 / 242, Core.Tests 571 / 7, 0 failed; skip gate 0 violations; its V2 figure is 126 of 357 because Windows-only slices skip on Linux |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| Acceptance csproj App references | 0 |

Platform skips: on this Windows host `BHV-LAYOUT-017` (`platform: windows-paths 8.3 names disabled`) and `BHV-LAYOUT-018` (`platform: windows-paths smb-loopback admin share unavailable`), and `BHV-CATALOG-049` (`platform: symlink`, no privilege). On the Linux leg `BHV-CATALOG-051` skips (`platform: file-lock`); the symlink test runs and passes there. Junction (BHV-LAYOUT-015) and `subst` (016) run on this host.

## Deviations from Plan

**1. [Rule 3 - Blocking] Guard factory returns `Mutex?`**
- **Found during:** Task 5
- **Issue:** The plan names `Func<string, Mutex>`, but the default factory must say "another copy holds the name" and the created-new flag cannot travel through a plain `Mutex` return.
- **Fix:** `Func<string, Mutex?>`, null meaning held. The test still throws `UnauthorizedAccessException` through the same seam.
- **Commit:** `caf41bc`

**2. [Rule 3 - Blocking] Banned `Task.Wait(TimeSpan)` and CA1062 in App**
- **Found during:** Task 5
- **Issue:** The App ban list forbids `Task.Wait(TimeSpan)` ("Use TimeProvider"), and `OnStartup` needed a null check on its argument.
- **Fix:** `OnExit` uses `WaitAsync(2 s, TimeProvider.System)` with `TimeoutException` swallowed; `OnStartup` starts with `ArgumentNullException.ThrowIfNull(e)`.
- **Commit:** `caf41bc`

**3. [Rule 3 - Blocking] Two helper files not in the plan's file list**
- **Found during:** Task 6
- **Issue:** Three test classes share one scratch layout, and two tests need a canonicalizer they can block.
- **Fix:** `tests/SavegameBunker.Core.Tests/Catalog/CatalogWorld.cs` (temp layout, engine, `AdvanceUntilCompletedAsync`) and `tests/SavegameBunker.Core.Tests/Catalog/ScriptedCanonicalizer.cs`. Both are test helpers, not guards or lints.
- **Commit:** `744616d`

**4. [Rule 1 - Bug] `subst` letter collided with an existing test**
- **Found during:** final full `dotnet test` run
- **Issue:** `LayoutWindowsFixtureTests` and `WindowsPathCanonicalizerContractTests` both started at drive `Z:` and run in parallel, so one of them skipped on a lost race.
- **Fix:** the new test scans from `Y:` downward.
- **Commit:** close-out commit

**Total deviations:** 4 auto-fixed (1 bug, 3 blocking). **Impact:** none on scope; all keep the plan's own outcomes true.

## Implementation Choices

- `BHV-LAYOUT-006` is one Theory over three spellings. "Nonexistent" shifts the whole layout below a missing folder, because shifting only one side changes the relation.
- `BHV-LAYOUT-004` and `007` make their link with a symlink, and on Windows fall back to a junction (`mklink /J`); they run on this host through the fallback.
- The marker reader returns null for empty, over 4 KiB or multi-line content and accepts one trailing line break.
- `RecordOpenCatalogAsync` is started without awaiting in `OnStartup`; its failure only drops the path from a later notice.

## Issues Encountered

None blocking. A stale marker after a crash stays until the next start rewrites it; a second copy started in that window names the earlier catalog. Accepted, as the plan recorded.

## Owner Sign-off Items

- Start two copies of the built app once and confirm the second shows "SavegameBunker is already running with the games list <path>" and exits; no automated test drives a second WPF process.
- `BHV-LAYOUT-017` (8.3) and `018` (loopback admin share) skip on this host. Their proof is the windows-latest CI run, and the loopback mapping from spike 02 stays unverified until that run is green and does not skip.

## Known Stubs

None.

## Next Phase Readiness

Phase 3 is complete: the Catalog slice passes on V2 with none pending, and `LayoutChecker.RequireDisjointAsync` is ready for the backup and restore pre-action checks of Phases 4 and 5.

## Self-Check: PASSED

- FOUND: SingleInstanceGuard.cs, all Core and App test files named above, layout-overlap.md, single-instance.md
- FOUND: commits caf41bc, 744616d, 6cd4e63, d29f07a on HEAD
- Key links: `SingleInstanceGuard.TryAcquire` and `StartupErrorBox.ShowWarning` in App.xaml.cs, `CreateEngine().Layout` in LayoutWindowsFixtureTests.cs
