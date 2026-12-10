---
phase: 02-skeleton-and-contracts
plan: 06
subsystem: path-canonicalization
tags: [path-canonicalizer, final-path-name, p-invoke, contract-tests, fail-closed, junction, symlink]

requires:
  - phase: 02-skeleton-and-contracts
    provides: plan 02-04 PInvokeInventoryTests allowlist and the App exempt-folder scan; plan 02-16 App project, InternalsVisibleTo for App.Tests and the tests/Shared compile link; plan 02-02 tests/Shared link in Core.Tests
provides:
  - IPathCanonicalizer (Core), string? Canonicalize(string path), null means refuse
  - PortablePathCanonicalizer (Core, public sealed), link walk bounded to 40 hops
  - WindowsPathCanonicalizer (App, internal sealed) over CreateFileW and GetFinalPathNameByHandleW
  - tests/Shared/PathCanonicalizerContract, one abstract contract run against both implementations
affects: [02-07, 02-12, phase-3, phase-4, phase-5]

actuals:
  tokens: 7500
  tasks: 2
  commits: 2
plan_head_before: c94f6c256e1173e60be77a47b601d78f8d3d6a99
plan_head_after: 9200666c311c150ec3e58d3e9a6fd04d386b38f2

tech-stack:
  added: []
  patterns:
    - "One abstract contract class in tests/Shared, compiled into two test projects by linked source, with a subclass that only overrides Create()"
    - "Fail closed: every failure path of a canonicalizer returns null, never the input or a partly resolved guess"
    - "Link detection runs before the existence check, because a dangling or cyclic link does not exist"

key-files:
  created:
    - src/SavegameBunker.Core/Paths/IPathCanonicalizer.cs
    - src/SavegameBunker.Core/Paths/PortablePathCanonicalizer.cs
    - src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs
    - tests/Shared/PathCanonicalizerContract.cs
    - tests/SavegameBunker.Core.Tests/Paths/PortablePathCanonicalizerContractTests.cs
    - tests/SavegameBunker.App.Tests/WindowsPathCanonicalizerContractTests.cs
  modified:
    - tests/SavegameBunker.Core.Tests/Guards/PInvokeInventoryTests.cs

key-decisions:
  - "A path whose open fails with anything other than file-not-found or path-not-found returns null in the Windows implementation; only those two codes mean 'missing, walk up'"
  - "A missing path that is itself a dangling link is followed to its target, in both implementations, so a link cannot hide an overlap behind a target that does not exist yet"
  - "The Windows implementation reads links through the static Directory/File.ResolveLinkTarget, not DirectoryInfo, because the App exempt-folder scan forbids naming DirectoryInfo in Infrastructure"
  - "The contract namespace is SavegameBunker.Tests.SharedContracts, since CA1716 rejects a namespace segment named Shared"

requirements-completed: [CONT-09]

coverage:
  - id: D1
    description: "IPathCanonicalizer fixes the contract: an existing path resolves, a missing path resolves its nearest existing ancestor and appends the rest, every failure returns null"
    requirement: CONT-09
    verification:
      - kind: unit
        ref: "tests/Shared/PathCanonicalizerContract.cs run through PortablePathCanonicalizerContractTests: Windows 13 passed, 5 skipped (symlink privilege, drive letters); Linux leg 17 passed, 1 skipped (drive letters)"
        status: pass
    human_judgment: false
  - id: D2
    description: "One contract runs unchanged against the portable implementation (Windows and Linux) and the Windows implementation"
    requirement: CONT-09
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/WindowsPathCanonicalizerContractTests.cs: 18 passed, 6 skipped (5 symlink privilege, 1 8.3 names disabled)"
        status: pass
      - kind: other
        ref: "scripts/test-linux-leg.ps1 Core.Tests filter PathCanonicalizerContract: skip gate 18 results, 17 passed, 1 skipped, 0 failed; 17 outcome=Passed in the TRX"
        status: pass
    human_judgment: false
  - id: D3
    description: "WindowsPathCanonicalizer resolves junctions, on-disk case and subst drives through the final-path API with an access-0, full-share handle, and strips the \\\\?\\ prefix"
    requirement: CONT-09
    verification:
      - kind: unit
        ref: "WindowsPathCanonicalizerContractTests#A_junction_resolves_to_its_target, A_path_typed_with_different_case_resolves_to_the_on_disk_case, A_subst_drive_resolves_to_the_mapped_folder"
        status: pass
    human_judgment: false
  - id: D4
    description: "Relative, empty, cyclic and unresolvable-root input returns null from both implementations"
    requirement: CONT-09
    verification:
      - kind: unit
        ref: "contract facts A_relative_path_returns_null, An_empty_path_returns_null, A_path_on_a_drive_letter_that_does_not_exist_returns_null, A_link_cycle_returns_null; Windows-only A_junction_cycle_returns_null"
        status: pass
    human_judgment: false
  - id: D5
    description: "The P/Invoke inventory allowlist names CreateFileW and GetFinalPathNameByHandleW in WindowsPathCanonicalizer.cs and nothing else new"
    requirement: CONT-09
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Guards/PInvokeInventoryTests.cs (4 facts), dotnet test Core.Tests: 106 passed, 5 skipped"
        status: pass
    human_judgment: false
  - id: D6
    description: "8.3 short-name resolution and symlink (as opposed to junction) resolution in the Windows implementation"
    verification: []
    human_judgment: true
    rationale: "This machine has 8.3 names disabled on its volume and no symlink privilege, so both facts skip here; a person or CI runner with Developer Mode and 8.3 enabled must see them pass once. Junction facts exercise the same link code."

duration: 12min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 06: IPathCanonicalizer Summary

**`IPathCanonicalizer.Canonicalize` returns the real location of a path or null (fail closed); a portable Core implementation walks links bounded to 40 hops, a Windows implementation asks `GetFinalPathNameByHandleW` on an access-0, full-share handle, and one abstract contract in `tests/Shared` runs against both.**

## Performance

- **Duration:** about 12 min (06:06 to 06:17 UTC, 2026-12-10)
- **Tasks:** 2 (one tracer, one auto)
- **Commits:** 2 task commits
- **Files:** 7 paths (6 created, 1 modified)

## Accomplishments

- **Tracer (Task 1):** `IPathCanonicalizer`, `PortablePathCanonicalizer` and `PathCanonicalizerContract` with 18 test cases (13 facts and theory rows plus link facts). The walk starts at the root and goes one segment at a time: a link is replaced by its immediate target and the walk restarts on the new path (so links inside link targets resolve), the first missing segment ends the walk and the rest is appended unchanged, and more than 40 hops returns null. The tracer `<verify>` was re-run end to end: Windows 13 passed and 5 skipped; the Linux leg in Docker 17 passed and 1 skipped, so the symlink, dangling-link and cycle facts ran for real there.
- **Windows implementation (Task 2):** `WindowsPathCanonicalizer` opens the object with desired access 0, `FILE_SHARE_READ|WRITE|DELETE`, `OPEN_EXISTING` and `FILE_FLAG_BACKUP_SEMANTICS`, asks for `FILE_NAME_NORMALIZED | VOLUME_NAME_DOS` with a growing buffer, and strips `\\?\UNC\` to `\\` and `\\?\` to nothing. For a missing path it canonicalises the nearest existing ancestor through that ancestor's own handle and appends the rest.
- **Same contract on Windows:** `WindowsPathCanonicalizerContractTests` inherits all 18 shared cases and adds junction, dangling junction, junction cycle, 8.3, case and `subst` facts. Result: 18 passed, 6 skipped (5 symlink privilege, 1 8.3 names disabled on this volume).
- **Guard:** `PInvokeInventoryTests.Allowed` gained the two rows; the whole Core.Tests suite passes (106 passed, 5 skipped) and the solution builds with 0 warnings and 0 errors under the strict analyzers.

## Task Commits

1. **Task 1: interface, portable implementation and shared contract (tracer)** - `3bfd0dc` (feat)
2. **Task 2: WindowsPathCanonicalizer, App.Tests subclass and allowlist rows** - `9200666` (feat)

## Decisions Made

- The Windows implementation treats only `ERROR_FILE_NOT_FOUND` (2) and `ERROR_PATH_NOT_FOUND` (3) as "missing, walk up". Access denied, a link cycle error or a bad network name returns null. Walking up on any failure would let an unreadable or cyclic link look like a missing leaf and yield a partly resolved guess.
- A missing path that is a dangling link is followed to its target in both implementations (review 02-06 asked for target-plus-leaf under a symlinked parent; a dangling link is the same hazard one level down). It is a contract fact, `A_dangling_link_resolves_to_its_missing_target_plus_the_rest`, with a Windows junction twin.
- The contract lives in namespace `SavegameBunker.Tests.SharedContracts`; `SavegameBunker.Tests.Shared` is rejected by CA1716.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Link detection by `LinkTarget`, because `ResolveLinkTarget` throws on a missing path**
- **Found during:** Task 1 first test run (two facts returned null)
- **Issue:** calling `ResolveLinkTarget` on each segment throws for a segment that does not exist, which the catch turned into null, so a missing leaf failed closed instead of being appended.
- **Fix:** read `DirectoryInfo.LinkTarget` first (null for a non-link or a missing path) and call `ResolveLinkTarget` only when it is non-null.
- **Files modified:** `src/SavegameBunker.Core/Paths/PortablePathCanonicalizer.cs`
- **Committed in:** `3bfd0dc`

**2. [Rule 1 - Bug] A contract assertion that held for any result**
- **Found during:** Task 1 Linux leg (`A_directory_link_resolves_to_the_targets_canonical_path`)
- **Issue:** `NotEqual(canonical(scratch root), GetDirectoryName(result))` compared siblings, so it failed on a correct result.
- **Fix:** assert `GetFileName(result) == "target"`, which fails when the link name survives.
- **Files modified:** `tests/Shared/PathCanonicalizerContract.cs`
- **Committed in:** `3bfd0dc`

**3. [Rule 3 - Blocking] The App exempt-folder scan forbids `DirectoryInfo` in `Infrastructure/`**
- **Found during:** Task 2 full Core.Tests run (`AppExemptFolderScanTests`)
- **Issue:** the first Windows implementation read links through `new DirectoryInfo(...)`, which the plan-02-04 scan bans by token in the folders where RS0030 is off.
- **Fix:** an `ImmediateLinkTarget` helper over the static `Directory.ResolveLinkTarget` and `File.ResolveLinkTarget` (both in `build/ReadOnlyApis.txt`), mapping only `FileNotFoundException` and `DirectoryNotFoundException` to "not a link".
- **Files modified:** `src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs`
- **Committed in:** `9200666`

**4. [Rule 3 - Blocking] Namespace and usings**
- **Found during:** Task 1 and Task 2 builds
- **Issue:** CA1716 on a `...Shared` namespace; WPF projects drop `System.IO` from implicit usings, so the App file needed `using System.IO;`.
- **Fix:** namespace `SavegameBunker.Tests.SharedContracts`; explicit using in the App file.
- **Committed in:** `3bfd0dc`, `9200666`

### Plan interpretations and additions

- **Extra contract facts beyond the plan's list:** existing file, trailing separator, several missing segments, dangling link, plus Windows-only dangling junction and junction cycle. They cover the dangling-link branch and make the cycle fact run on a Windows machine without symlink privilege.
- **`InternalsVisibleTo` step 0:** already present from plan 02-16 (`SavegameBunker.App.csproj`), so nothing was added.
- **Scratch helper:** each contract and Windows test uses a nested sealed `Scratch` class in a `using`, not `IDisposable` on the abstract contract (CA1063 would force a `Dispose(bool)` pattern).

---

**Total deviations:** 4 auto-fixed (1 Rule 1, 3 Rule 3) plus 3 interpretations. **Impact:** no scope change; one stricter failure rule (only codes 2 and 3 walk up) and one extra branch (dangling links) than the plan text states, both in the direction of its fail-closed prohibition.

## Issues Encountered

- Symlink creation needs a privilege this machine does not hold, so the 5 symlink facts skip on Windows (reason `platform: symlink could not be created (...)`); the Linux leg runs them. The Windows link code is exercised by the junction facts instead. This is the plan's skip path, not a failure.
- 8.3 names are disabled on this volume, so `An_8_3_short_path_resolves_to_the_long_path` skips (`platform: windows-paths 8.3 names disabled on this volume`). The 8.3 behaviour of `GetFinalPathNameByHandleW` is therefore unproven here (listed as human-judgment deliverable D6).
- Git prints LF-to-CRLF warnings for new files; they follow `.gitattributes`.
- Untracked `.planning/phases/06-design/*` belongs to another workstream and was left alone.

## Known Stubs

None.

## Threat Flags

None. T-02-18 (null on every failure path, contract-proven for relative, empty, unresolvable root, cycle), T-02-19 (access 0, full share, `OPEN_EXISTING`) and T-02-20 (40-hop bound, contract-proven) are implemented as planned; T-02-SC holds (no package added). The two new P/Invokes carry `DefaultDllImportSearchPaths(System32)` and are in the allowlist.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Plan 02-07 compares canonical results with `WindowsPathComparer`; the canonicalizer never decides equality, so it can pass its results straight in.
- Plan 02-12 wires `WindowsPathCanonicalizer` into `AppComposition.CreateEngine()` (it is `internal sealed`; `EngineServices.Create` takes the `IPathCanonicalizer`).
- Phases 3 to 5 must treat a null result as "refuse" at every call site.
- The same contract can be reused by a future implementation by subclassing `PathCanonicalizerContract` and overriding `Create()`.

## Self-Check: PASSED

- Files: the 6 created paths and `PInvokeInventoryTests.cs` exist on disk.
- Commits: `3bfd0dc` and `9200666` are ancestors of HEAD; `git rev-list --count c94f6c2..HEAD` printed 2 before this SUMMARY.
- Acceptance criteria re-run: `string? Canonicalize(string path)` 1; `outcome="Passed"` in `TestResults/02-06-linux/SavegameBunker.Core.Tests.trx` 17 (needs 4 or more); `GetFinalPathNameByHandleW` in the inventory test 2; `FILE_FLAG_BACKUP_SEMANTICS|0x02000000` in the Windows implementation 2.
- Plan verification re-run: `dotnet build SavegameBunker.sln -c Release` 0 warnings and 0 errors; App.Tests 39 passed and 6 skipped; Core.Tests 106 passed and 5 skipped; Linux leg skip gate 18 results, 0 failed; wiki lint 0 errors and 0 warnings.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
