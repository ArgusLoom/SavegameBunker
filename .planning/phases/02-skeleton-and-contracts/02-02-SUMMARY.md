---
phase: 02-skeleton-and-contracts
plan: 02
subsystem: build-strictness
tags: [msbuild, analyzers, editorconfig, architecture-tests, xunit-v3]

requires:
  - phase: 02-skeleton-and-contracts
    provides: plan 02-01 Core project, plan 02-14 legacy/ layout and legacy/Directory.Build.props, plan 02-15 V2 contract classes
provides:
  - src/Directory.Build.props and tests/Directory.Build.props (strict, import the root first)
  - src/.editorconfig and tests/.editorconfig with a curated, reasoned suppression list
  - tests/SavegameBunker.Core.Tests with RepoPaths and MsBuildProbe helpers
  - StrictnessTests, CorePortabilityTests, ProjectReferenceTests, ShippedPackageTests, ConventionTests
affects: [02-03, 02-06, 02-07, 02-16, phase-3]

actuals:
  tokens: 11300
  tasks: 2
  commits: 2
plan_head_before: 0d07315703fdfc53c530a033e39ae13e95595076
plan_head_after: 30fb78def009c4766c9c7058c12d15138844aac5

tech-stack:
  added:
    - "Microsoft.Extensions.TimeProvider.Testing 10.11.1 (test-only, Core.Tests)"
  patterns:
    - "Strictness is layered in src/ and tests/ props, never in the root props, so legacy/ cannot inherit it"
    - "Architecture tests ask MSBuild what a project evaluates to (dotnet msbuild -getProperty / -getItem) instead of parsing props text"
    - "Every analyzer suppression is an editorconfig severity line with a reason comment directly above it, in a section scoped to a file or project folder"

key-files:
  created:
    - src/Directory.Build.props
    - src/.editorconfig
    - tests/Directory.Build.props
    - tests/.editorconfig
    - tests/SavegameBunker.Core.Tests/SavegameBunker.Core.Tests.csproj
    - tests/SavegameBunker.Core.Tests/Architecture/RepoPaths.cs
    - tests/SavegameBunker.Core.Tests/Architecture/MsBuildProbe.cs
    - tests/SavegameBunker.Core.Tests/Architecture/StrictnessTests.cs
    - tests/SavegameBunker.Core.Tests/Architecture/CorePortabilityTests.cs
    - tests/SavegameBunker.Core.Tests/Architecture/ProjectReferenceTests.cs
    - tests/SavegameBunker.Core.Tests/Architecture/ShippedPackageTests.cs
    - tests/SavegameBunker.Core.Tests/Architecture/ConventionTests.cs
  modified:
    - SavegameBunker.sln
    - tests/SavegameBunker.Acceptance/Contracts/ (AcceptanceContract, CatalogContract, PathsContract, RestoreContract, RobustnessContract)
    - tests/SavegameBunker.Acceptance/Driver/IPathsDriver.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Paths.cs
    - tests/SavegameBunker.Acceptance/LayoutSelfTests/ (LayoutGeneratorSelfTests, TempRootSelfTests)
    - tests/SavegameBunker.Acceptance.V1/ (ContractCompletenessTests, V1Driver, V1Driver.Paths)

key-decisions:
  - "CA1849 (sync File/Zip calls in async tests, 70 hits, all in Acceptance/Contracts) is suppressed for that folder only instead of rewriting frozen contract bodies to async"
  - "Single-file findings that are deliberate (CA1031 in the capability probe and in V1Driver.Restore, CA2000 around FileHold ownership, CA1034/CA1812 for reflection-fed sample classes, CA1032 for a two-argument exception) get a file-scoped editorconfig section, not a folder-wide one"
  - "Findings with a plain fix were fixed: CA1307 got StringComparison.Ordinal, CA1816 got GC.SuppressFinalize, CA1822 made V1Driver.LoadGameAsync static, CA1716 renamed the template parameter to pathTemplate"
  - "Core needed no code change: plan 02-01's code already passes 10.0-all with zero diagnostics, so the only Core suppression is CA1303 for SavegameBunker.Core/**"

requirements-completed: [ARCH-02, ARCH-03]

coverage:
  - id: D1
    description: "Every v2 project evaluates TreatWarningsAsErrors=true and AnalysisLevel=10.0-all; legacy evaluates false and latest"
    requirement: ARCH-03
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Architecture/StrictnessTests.cs (4 theory rows + legacy fact + root-props fact), dotnet test --filter FullyQualifiedName~Architecture: 17 passed"
        status: pass
    human_judgment: false
  - id: D2
    description: "Core, Acceptance and Acceptance.V1 build with zero diagnostics under 10.0-all and TreatWarningsAsErrors, sequential, parallel (-m) and repeated"
    requirement: ARCH-03
    verification:
      - kind: other
        ref: "dotnet build SavegameBunker.sln -c Release --no-incremental, with and without -m, then once more incrementally: 0 Warning(s), 0 Error(s) each time"
        status: pass
    human_judgment: false
  - id: D3
    description: "Architecture tests fail on a Windows reference in Core, a legacy reference outside Acceptance.V1, a shipped package outside the expected-set map, an unsealed Core class or a registry reference"
    requirement: ARCH-02
    verification:
      - kind: unit
        ref: "CorePortabilityTests, ProjectReferenceTests, ShippedPackageTests, ConventionTests; mutation check: adding a fake PackageReference to Core made Shipped_packages_equal_the_expected_set fail with Expected [] Actual [Fake.Pkg 1.0.0]"
        status: pass
    human_judgment: false
---

# Phase 2 Plan 02: Strictness and architecture guards Summary

**Every v2 project now builds under `TreatWarningsAsErrors` and `AnalysisLevel=10.0-all` through props that live in `src/` and `tests/` only, legacy/ is proven non-strict from MSBuild's own evaluation, and a new `Core.Tests` project holds the architecture tests (strictness, Core portability, legacy references, shipped packages, sealing, registry).**

## Performance

- **Duration:** about 6 min (05:07 to 05:13 UTC, 2026-12-10)
- **Tasks:** 2 (tracer, then expansion)
- **Files:** 12 created, 14 modified (25 paths in the two commits including the solution file)

## Accomplishments

- `src/Directory.Build.props` and `tests/Directory.Build.props` import the root props with `GetPathOfFileAbove` first and set strict values after, so the strict values win. The root props are untouched and contain neither `TreatWarningsAsErrors` nor `AnalysisLevel`.
- `SavegameBunker.Core` already passed the strict level; the build produced 0 warnings with no code change.
- The two existing test projects went from 209 diagnostic lines (82 of them CS0246/CS0234 cascades from the Acceptance failure) to zero, with fixes where a fix was cheap and file-scoped or folder-scoped suppressions where the rule does not fit test code.
- `Core.Tests` exists (net10.0, four test packages, links `RecordingProgress` from Acceptance and a `..\Shared\**` glob that is empty until plan 02-06) and is in the solution under `tests`.
- 17 architecture tests pass: 4 strictness rows plus legacy and root-props facts, 2 portability facts, 4 reference rows, 2 package rows plus the test-package fact, 2 convention facts.
- Full regression after the change: Acceptance 87 passed / 328 skipped / 0 failed, Acceptance.V1 348 passed / 25 skipped / 0 failed (skips are the existing pending and platform skips the gate already accepts).

## Task Commits

1. **Task 1: strict props, Core.Tests and the strictness/portability tracer** - `ddcbf3a` (feat)
2. **Task 2: zero-diagnostic test projects and the reference/package/convention guards** - `30fb78d` (test)

## Suppression decisions (every rule from the Pitfall 9 census)

| Rule | Decision | Where |
|------|----------|-------|
| CA1707, CA1515, CA2007, CA1062 | suppressed (test naming and library-API rules) | `tests/.editorconfig` `[*.cs]` |
| CA1303 | suppressed, Core returns codes not user text | `src/.editorconfig` `[SavegameBunker.Core/**.cs]` |
| CA1849 | suppressed, 70 sync file calls in frozen contract bodies | `tests/.editorconfig` `[SavegameBunker.Acceptance/Contracts/**.cs]` |
| CA1307 | fixed (`StringComparison.Ordinal`, `StringComparer.OrdinalIgnoreCase.GetHashCode`) | 12 call sites |
| CA1816 | fixed (`GC.SuppressFinalize(this)` in `AcceptanceContract.DisposeAsync`) | 1 |
| CA1716 | fixed (parameter `template` renamed to `pathTemplate` on `IPathsDriver.Resolve`, `V1Driver`, `V2Driver`) | 3 |
| CA1822 | fixed (`V1Driver.LoadGameAsync` made `static`) | 1 |
| CA1031 | suppressed, two deliberate catch-alls | `Layouts/Capabilities.cs`, `V1Driver.Restore.cs` (file sections) |
| CA2000 | suppressed, ownership handed to the hold's worker | `Layouts/LayoutGenerator.cs`, `LayoutSelfTests/LayoutGeneratorSelfTests.cs` (file sections) |
| CA1034, CA1812 | suppressed, reflection-fed sample classes | `V1/ContractCompletenessTests.cs` (file section) |
| CA1032 | suppressed, exception only valid with message and count | `V1/V1MessageMap.cs` (file section) |

No `NoWarn` for a CA rule exists in any csproj or props file, and no `#pragma` was added. Core's csproj keeps its pre-existing `NoWarn` for `CS1591` (a compiler warning, not an analyzer rule, written by plan 02-01 with a comment).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Props comment reworded so the acceptance grep counts one line**
- **Found during:** Task 1 acceptance criteria
- **Issue:** `grep -c '10.0-all'` counted my explanatory comment as a second matching line, so `grep ... | grep -c ':1'` printed 0, not 2.
- **Fix:** the comment says "Pinning the level to the .NET 10 band" instead of repeating the value.
- **Files modified:** `src/Directory.Build.props`, `tests/Directory.Build.props` (before the first commit)

**2. [Rule 3 - Blocking] Reason comment moved directly above each severity line**
- **Found during:** Task 2 acceptance criteria
- **Issue:** the awk check requires a `#` line immediately above every `severity = none` line; a comment above the `[section]` header, or one comment over two severity lines, failed it (bad=8).
- **Fix:** each section header is followed by its own comment line per severity line. The check now prints 0.
- **Files modified:** `tests/.editorconfig`, `src/.editorconfig`
- **Commit:** `30fb78d`

**3. [Rule 2 - Missing critical] Scope of the test suppressions set in Task 1, not Task 2**
- **Issue:** `Core.Tests` uses underscore test names and public test classes from its first commit, so the four standard test suppressions (CA1707, CA1515, CA2007, CA1062) had to land with the tracer rather than with Task 2.
- **Fix:** `tests/.editorconfig` shipped with those four lines in `ddcbf3a`; Task 2 added the file-scoped sections.

**4. [Plan wording] Nested types counted in the sealing test**
- The plan says "every non-abstract, non-static class in Core"; `ConventionTests` includes nested classes and excludes only compiler-generated ones, so a private nested helper class must be sealed too.

**Total deviations:** 4 (2 Rule 3, 1 Rule 2, 1 interpretation). **Impact:** none on scope or behaviour; all four keep the plan's stated acceptance checks true.

## Issues Encountered

- `pwsh scripts/lint-wiki.ps1` prints one warning (`docs/wiki/invariants/no-registry.md` has an empty `verified_by` list) and 0 errors. It predates this plan; `ConventionTests.Core_assembly_references_no_registry_assembly` is a candidate for that page's `verified_by`, left to the owner because this plan does not edit wiki pages.
- The local Linux leg (`scripts/test-linux-leg.ps1`) was not run: the plan's verify commands do not include it. `Core.Tests` reads only csproj files, MSBuild output and assembly metadata, so nothing in it is Windows-specific, but it has not been proven in the container yet. The `dotnet msbuild` child process needs the `dotnet` host on PATH, which the SDK image has.

## Known Stubs

None.

## Threat Flags

None. `MsBuildProbe` starts `dotnet msbuild` on repository project files, which is the trust boundary the plan's threat model already names (T-02-05, T-02-06); both mitigations are implemented (evaluated items via `-getItem`, strictness theory over every v2 csproj).

## Next Phase Readiness

- Plan 02-16 adds the App project: it must add the `SavegameBunker.App` row (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2) to `ShippedPackageTests.Expected` together with the project, or that test fails by design, and add the App section to `src/.editorconfig`.
- Plan 02-06 can drop abstract contracts into `tests/Shared/`; `Core.Tests` already globs it.
- `tests/fixtures/**` is excluded from `V2ProjectFiles()` for the later failing-fixture projects.

## Self-Check: PASSED

- Files: every path under key-files.created exists on disk (checked below).
- Commits: `ddcbf3a` and `30fb78d` are ancestors of HEAD.
- Acceptance criteria re-run: Task 1 (`10.0-all` one line per props file, root props 0 `TreatWarningsAsErrors`, Core `AnalysisLevel` evaluates `10.0-all`) and Task 2 (12 `CA` severity-none lines in `tests/.editorconfig` against a minimum of 4, 0 `NoWarn` for a CA rule, 0 severity lines without a comment above) all pass.
- Plan verification re-run: solution build 0 warnings, Architecture filter 17 passed, Acceptance and Acceptance.V1 0 failed.
