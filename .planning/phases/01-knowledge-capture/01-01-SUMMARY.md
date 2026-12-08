---
phase: 01-knowledge-capture
plan: 01
subsystem: testing
tags: [xunit-v3, acceptance-suite, contract-tests, driver-seam, trx, powershell, gitattributes]

requires: []
provides:
  - "tests/SavegameBunker.Acceptance (net10.0): neutral driver interfaces and abstract contracts, no project reference"
  - "tests/SavegameBunker.Acceptance.V1 (net10.0-windows): V1Driver adapting v1 PathResolver/IdSlug/PathCompare, PathsContract_V1"
  - "BHV-PATHS-001 green end to end, trx at TestResults/tracer/tracer.trx (hand-over to plan 01-22)"
  - "scripts/inventory-v1-tests.ps1: 676 Class.Method keys in 46 classes at v1.0.2, optional TRX join and Markdown rows"
  - ".gitattributes fixture protection (*.zip binary, Fixtures/** -text) before any fixture exists"
affects: [01-02, 01-04, 01-05, 01-08, 01-22]

actuals:
  tokens: 3500
  tasks: 2
  commits: 2
plan_head_before: 852a23c7081713b95743eb8f2480db89f9c54182
plan_head_after: baf771c04547ba855e4edb703dafc638b2566101

tech-stack:
  added: [xunit.v3.mtp-off 4.0.4, xunit.runner.visualstudio 4.0.2, Microsoft.NET.Test.Sdk 18.12.0 (test projects only)]
  patterns:
    - "Abstract contract class per slice plus one sealed <Name>Contract_V1 subclass; xUnit discovers inherited tests across assemblies"
    - "Decision-tagged tests skip themselves on the legacy driver from AcceptanceContract.InitializeAsync (tag and skip cannot drift)"
    - "Engine knowledge lives only in V1Driver; neutral records (PathResolution) are owned by the test project"

key-files:
  created:
    - tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj
    - tests/SavegameBunker.Acceptance/Driver/IEngineDriver.cs
    - tests/SavegameBunker.Acceptance/Driver/IPathsDriver.cs
    - tests/SavegameBunker.Acceptance/Contracts/AcceptanceContract.cs
    - tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs
    - tests/SavegameBunker.Acceptance.V1/SavegameBunker.Acceptance.V1.csproj
    - tests/SavegameBunker.Acceptance.V1/V1Driver.cs
    - tests/SavegameBunker.Acceptance.V1/V1Driver.Paths.cs
    - tests/SavegameBunker.Acceptance.V1/PathsContract_V1.cs
    - scripts/inventory-v1-tests.ps1
  modified:
    - SavegameBunker.sln
    - src/SavegameBunker/SavegameBunker.csproj
    - .gitattributes
    - .gitignore

key-decisions:
  - "Appended .gitattributes and .gitignore lines with LF endings so the plan's `grep '^\\.obsidian/$'` criterion matches in a CRLF working copy; git normalises line endings at commit"
  - "inventory-v1-tests.ps1 -Format Markdown requires -TrxFile because each row carries the recorded result count and outcome"

requirements-completed: [KNOW-03, KNOW-04, KNOW-06, KNOW-07]

coverage:
  - id: D1
    description: "BHV-PATHS-001 (Forward_and_back_slashes_resolve_identically) runs as PathsContract_V1 through V1Driver into v1 PathResolver and passes; the trx holds the passed result"
    requirement: "KNOW-03"
    verification:
      - kind: integration
        ref: "dotnet test tests/SavegameBunker.Acceptance.V1 -c Release --filter FullyQualifiedName~PathsContract_V1 (TestResults/tracer/tracer.trx, 1 Passed)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The only v1 change is one InternalsVisibleTo line; v1 keeps exactly two shipping PackageReferences; the Acceptance project has no ProjectReference"
    requirement: "KNOW-04"
    verification:
      - kind: other
        ref: "git diff --numstat v1.0.2 -- src tests/SavegameBunker.Tests prints 1 0 src/SavegameBunker/SavegameBunker.csproj; grep -c ProjectReference Acceptance.csproj prints 0; PackageReference count 2"
        status: pass
    human_judgment: false
  - id: D3
    description: ".gitattributes marks *.zip binary and Fixtures/** -text before any fixture exists"
    requirement: "KNOW-07"
    verification:
      - kind: other
        ref: "git check-attr binary / text on Fixtures paths"
        status: pass
    human_judgment: false
  - id: D4
    description: "inventory-v1-tests.ps1 prints 676 distinct ordinal-sorted keys in 46 classes from v1.0.2, deterministically, and joins to a real v1 TRX (782 results, all Passed)"
    requirement: "KNOW-06"
    verification:
      - kind: other
        ref: "pwsh scripts/inventory-v1-tests.ps1 (676 keys, 46 classes, two runs diff-identical); -TrxFile TestResults/v1base/v1.trx -Format Markdown (676 rows, 782 results)"
        status: pass
    human_judgment: false

duration: 7min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 01: Tracer part 1 and repository hygiene Summary

**xUnit v3 contract/driver acceptance suite proven on BHV-PATHS-001 through V1Driver into v1 and out as trx, plus a column-0 v1.0.2 test extractor (676 keys, 46 classes) and fixture-safe .gitattributes**

## Performance

- **Duration:** ~7 min
- **Started:** 2026-12-08T08:06Z (approximate; start time was not captured)
- **Completed:** 2026-12-08T08:13Z
- **Tasks:** 2
- **Files modified:** 14 (10 created, 4 modified)

## Accomplishments

- The two-project shape works across assemblies on the first run: the abstract `[Fact]` in the net10.0 `Acceptance` project is discovered and executed on the sealed `PathsContract_V1` subclass in the net10.0-windows project, passes, and the trx records exactly one Passed result.
- v1 is untouched apart from `<InternalsVisibleTo Include="SavegameBunker.Acceptance.V1" />`; `git diff --numstat v1.0.2 -- src tests/SavegameBunker.Tests` is `1 0 src/SavegameBunker/SavegameBunker.csproj`. v1's own suite still passes (782/782) and the solution builds warning-free in Release.
- `scripts/inventory-v1-tests.ps1` reproduces 676 keys in 46 classes, byte-identical across runs, and its TRX join was exercised against a real run of the v1 suite (676 rows, 782 results, all Passed), so plans 01-04 and 01-05 can rely on it.

## Task Commits

1. **Task 1: Tracer, BHV-PATHS-001 through contract, V1Driver and v1** - `90136cc` (test)
2. **Task 2: Repository hygiene and the v1 test extractor** - `baf771c` (chore)

**Plan metadata:** committed separately (docs: complete plan)

## Files Created/Modified

- `tests/SavegameBunker.Acceptance/Driver/IPathsDriver.cs` - neutral `PathResolution`, `PathFailureKind` and the paths driver slice
- `tests/SavegameBunker.Acceptance/Driver/IEngineDriver.cs` - `DriverKind`, `Slice`, `IEngineDriver`
- `tests/SavegameBunker.Acceptance/Contracts/AcceptanceContract.cs` - base with `CreateDriver`, `IsLegacy`, trait-driven decision skip
- `tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs` - BHV-PATHS-001
- `tests/SavegameBunker.Acceptance.V1/V1Driver*.cs`, `PathsContract_V1.cs` - v1 adapter and the concrete subclass
- `scripts/inventory-v1-tests.ps1` - extractor with `-Tag`, `-TrxFile`, `-Format Keys|Markdown`
- `.gitattributes`, `.gitignore`, `SavegameBunker.sln`, `src/SavegameBunker/SavegameBunker.csproj` - hygiene, solution wiring, the single IVT line

## Decisions Made

- New lines in `.gitattributes` and `.gitignore` were appended with LF endings. The working copy is CRLF, and the plan's `grep -c '^\.obsidian/$' .gitignore` would not match a CRLF line; git normalises endings on commit, so the index is unaffected.
- `-Format Markdown` fails with a clear message without `-TrxFile`, since the row format needs recorded results.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Stale plan commit ledger from the previous milestone**
- **Found during:** Task 1 (commit protocol 0c)
- **Issue:** `.git/gsd-plan-head-before-01-01` already existed from the v1.x milestone's plan 01-01 (base `9d96b18`), so `rev-list ..HEAD` would have counted unrelated commits.
- **Fix:** Overwrote the ledger with the real base `852a23c` before the first commit; `commits: 2` is measured from it.
- **Files modified:** `.git/gsd-plan-head-before-01-01` (untracked git metadata)
- **Verification:** `git rev-list --count 852a23c..HEAD` prints 2.

---

**Total deviations:** 1 auto-fixed (1 blocking)
**Impact on plan:** None on deliverables; only the measurement base of `commits:` was corrected.

## Issues Encountered

- A PreToolUse hook blocks `rm -rf`; the plan's verify command begins with `rm -rf TestResults/tracer`. The directory did not exist on this run, so the step was unnecessary. Later plans that rerun the verify on an existing `TestResults/tracer` must delete it another way.
- Plan interfaces note `V1Driver.Resolve` throws `NotImplementedException` on failure; this is intentional until plan 01-08 adds the failure mapping.

## Known Stubs

- `tests/SavegameBunker.Acceptance.V1/V1Driver.Paths.cs` `Resolve`: failure path throws `NotImplementedException` by design (plan 01-08 adds the mapping; the tracer exercises only success). Not recorded in WINDOWS.md; it is a planned hand-off, not a defect.

## Threat Flags

None. The IVT grant (T-01-03) and pinned test-only packages (T-01-SC) are the plan's accepted/mitigated items; no new surface.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Plan 01-22 (wave 2) can read `TestResults/tracer/tracer.trx` for the skip gate; the file is gitignored, so it must be regenerated with the command in this plan's verify.
- Plan 01-02 extends `IEngineDriver` with the remaining slice interfaces.

## Self-Check: PASSED

- All 10 created files exist; commits `90136cc` and `baf771c` are ancestors of HEAD.
- Acceptance criteria re-run: IVT line present (1), numstat is the single expected line, Acceptance csproj has 0 ProjectReference, v1 csproj has 2 PackageReference, trx holds 1 Passed `PathsContract_V1` result, fixture attributes set, `.obsidian/` present, extractor 676/46 with no `SynchronousProgress.` key and identical across two runs.

---
*Phase: 01-knowledge-capture*
*Completed: 2026-12-08*
