---
phase: 02-skeleton-and-contracts
plan: 03
subsystem: api-bans
tags: [banned-api-analyzers, rs0030, editorconfig, fixtures, nested-build, doc-comment-ids]

requires:
  - phase: 02-skeleton-and-contracts
    provides: plan 02-02 strict src/tests props, RepoPaths and MsBuildProbe; plan 02-16 App project with Views/Infrastructure and StartupErrorBox
provides:
  - build/BannedSymbols.{Mutations,Time,Registry,CoreEnvironment,Ui}.txt (generated, one full ID per overload)
  - build/ReadOnlyApis.txt (212 reviewed read-only IDs, never read by the analyzer)
  - BannedApiAnalyzers 5.6.0 build-only in every v2 project, RS0030 an explicit error
  - exactly two RS0030 exemption sections in src/.editorconfig
  - tests/fixtures/api-bans (16 projects, own props/targets/editorconfig) and the nested-build harness
affects: [02-04, 02-08, phase-3, phase-4, phase-5, phase-7, phase-8]

actuals:
  tokens: 22000
  tasks: 3
  commits: 3
plan_head_before: 5f3acf9893f0e11bacb08d89d0685b873c29317f
plan_head_after: d08e0c56d34546dbdb76aa65569171e2e2dc576a

tech-stack:
  added:
    - "Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0 (build-only, PrivateAssets=all, src and tests props)"
  patterns:
    - "Ban lists are generated from reflected documentation-comment IDs (DocIdUniverse), never typed by hand"
    - "List comments start with //, never #: the analyzer reads a # line as an entry"
    - "Fixture projects build with their own props (root props only) and a Directory.Build.targets that picks the lists from ApiBanProfile (Core|App)"
    - "Every nested fixture build runs in one non-parallel xUnit collection after a single restore"

key-files:
  created:
    - build/BannedSymbols.Mutations.txt
    - build/BannedSymbols.Time.txt
    - build/BannedSymbols.Registry.txt
    - build/BannedSymbols.CoreEnvironment.txt
    - build/BannedSymbols.Ui.txt
    - build/ReadOnlyApis.txt
    - tests/SavegameBunker.Core.Tests/Guards/DocIdUniverse.cs
    - tests/SavegameBunker.Core.Tests/Guards/FixtureBuild.cs
    - tests/SavegameBunker.Core.Tests/Guards/ApiBanFixtureTests.cs
    - tests/fixtures/api-bans/Directory.Build.props
    - tests/fixtures/api-bans/Directory.Build.targets
    - tests/fixtures/api-bans/.editorconfig
    - "tests/fixtures/api-bans/<16 projects>/<name>.csproj and .cs (13 violating, Compliant, CompliantApp, ExemptControl with two files)"
  modified:
    - src/Directory.Build.props
    - tests/Directory.Build.props
    - src/.editorconfig
    - tests/.editorconfig
    - src/SavegameBunker.Core/SavegameBunker.Core.csproj
    - src/SavegameBunker.App/SavegameBunker.App.csproj

key-decisions:
  - "Ban-list and allowlist comments use //: a # line is parsed as an entry and two bare # lines raise RS0031 (measured; the plan and RESEARCH said #)"
  - "A T: ban flags typeof and construction but not locals, fields, parameters, generic arguments, casts or static member access, so the TypeBan fixture uses typeof and type bans only back up the member bans"
  - "Every FileStream member is listed in the Mutations list next to T:System.IO.FileStream, so the type needs no per-member read/write review"
  - "ZipArchive and ZipArchiveEntry write into a stream the seam handed out, so only CreateEntry, Delete and the Comment, ExternalAttributes and LastWriteTime properties are banned; entry Open stays read-only"
  - "Task.WaitAsync(CancellationToken) is not banned (no clock); only the TimeSpan overloads of Task and Task<T> are"
  - "The Mutations, Time, CoreEnvironment and ReadOnlyApis sets are disjoint, and Path.GetTempPath and Directory.GetCurrentDirectory live only in CoreEnvironment"

requirements-completed: [ARCH-04, ARCH-05]

coverage:
  - id: D1
    description: "BannedApiAnalyzers 5.6.0 is referenced build-only by every v2 project through src/ and tests/ props, RS0030 is an explicit error, and the shipped package set is unchanged"
    requirement: ARCH-04
    verification:
      - kind: integration
        ref: "dotnet build SavegameBunker.sln -c Release: 0 Warning(s), 0 Error(s); ShippedPackageTests (Core.Tests, 38 passed)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Five generated ban lists (Mutations 229 IDs plus the FileStream type ban, Time 27, Registry 2, CoreEnvironment 11, Ui 3) wired per project: Core gets Mutations, Time, CoreEnvironment; App gets Mutations, Time, Ui; every v2 project gets Registry"
    requirement: ARCH-04
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.Core.Tests/Guards/ApiBanFixtureTests.cs#Violating_fixture_fails_with_RS0030_at_its_line (13 rows)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Each of the 13 syntax categories fails its nested build with error RS0030 at the documented line naming the symbol; Compliant and CompliantApp build clean"
    requirement: ARCH-05
    verification:
      - kind: integration
        ref: "ApiBanFixtureTests: 16 passed on Windows; scripts/test-linux-leg.ps1 -Filter ApiBanFixtureTests: 16 passed, 0 failed (TestResults/02-03-linux/SavegameBunker.Core.Tests.trx)"
        status: pass
      - kind: other
        ref: "mutation check: deleting M:System.Threading.Tasks.Task.Delay(System.TimeSpan) from the Time list failed the TimeDelay row; list restored"
        status: pass
    human_judgment: false
  - id: D4
    description: "The exemption is per file: in ExemptControl File.Delete compiles in PhysicalFileOperations.cs and fails with exactly one RS0030 in Sibling.cs"
    requirement: ARCH-04
    verification:
      - kind: integration
        ref: "ApiBanFixtureTests#Exemption_covers_one_file_and_not_its_sibling_in_the_same_folder"
        status: pass
    human_judgment: false
  - id: D5
    description: "The default-deny classification: every public ctor, method and property of the 12 types in DocIdUniverse is in a ban list or ReadOnlyApis exactly once (443 = 229 + 212 + 2 CoreEnvironment members)"
    requirement: ARCH-04
    verification: []
    human_judgment: true
    rationale: "The classification is a reviewed judgement (which members count as mutating); plan 02-04's default-deny test checks completeness and disjointness, not the correctness of each choice, so the review items below need a person."

duration: 17min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 03: API bans and failing-fixture proofs Summary

**BannedApiAnalyzers 5.6.0 now enforces generated ban lists (229 mutating filesystem/ZIP IDs, 27 time IDs, registry, Core environment, App UI) in every v2 project with RS0030 as an explicit error and exactly two reviewed exemption sections, and 16 fixture projects built in nested `dotnet build` runs prove each of 13 syntax categories fails at its line while three controls stay clean.**

## Performance

- **Duration:** about 17 min (05:20 to 05:37 UTC, 2026-12-10)
- **Tasks:** 3 (tracer, then two expansions)
- **Commits:** 3 task commits
- **Files:** 51 paths in the three commits (all new except the 7 modified wiring files)

## Accomplishments

- **Tracer (Task 1):** one list entry, `src/Directory.Build.props` package reference, Core wiring, `tests/fixtures/api-bans` with its own props and a root editorconfig, `FixtureBuild` and a violating plus a compliant fixture. The nested build fails at `MemberWithParameters.cs(9,9): error RS0030` and the control builds. The tracer gate was an automated verify, re-run and green before expansion.
- **Generated lists (Task 2):** `DocIdUniverse` reflects 443 IDs over File, Directory, FileInfo, DirectoryInfo, FileSystemInfo, FileStream, StreamWriter, Path, ZipFile, ZipFileExtensions, ZipArchive and ZipArchiveEntry (the research spike counted 399 without StreamWriter and the newer .NET 10 members). A one-off generator in the session scratchpad classified each ID: 229 mutating into `BannedSymbols.Mutations.txt` (61 of them `*Async`, `CreateFromDirectoryAsync` included), 212 read-only into `ReadOnlyApis.txt`, 2 left to CoreEnvironment. The scratch generator is not committed; the lists are the artifact and `DocIdUniverse` regenerates the universe.
- **Wiring:** Registry list through `src/` and `tests/` props (one line each); Core gets Mutations, Time, CoreEnvironment; App gets Mutations, Time, Ui. Two `RS0030 = none` sections in `src/.editorconfig` (`SavegameBunker.Core/IO/PhysicalFileOperations.cs`, `SavegameBunker.App/{Views,Infrastructure}/**.cs`), each with its reason line; the existing 02-02 awk rule (a comment above every `none`) still prints 0.
- **Fixtures (Task 3):** 12 more violating projects, `CompliantApp` and `ExemptControl`. `ApiBanFixtureTests` is a 13-row theory plus the controls and the sibling-exemption fact, all in one `DisableParallelization` collection.
- **Regression:** solution build 0 warnings, 0 errors; Core.Tests 38 passed (22 architecture + 16 fixture), App.Tests 5 passed, Linux leg 16 passed.

## Task Commits

1. **Task 1: tracer, one ban fires end to end with a compliant control** - `cc30cc3` (feat)
2. **Task 2: generated ban lists, allowlist, wiring and exemptions** - `7ce895d` (feat)
3. **Task 3: one failing fixture per category, controls and the exemption control** - `d08e0c5` (test)

## Decisions Made

- Comments in the lists are `//`. See deviation 1; plan 02-04's parser must skip `//` lines.
- `ReadOnlyApis.txt` and the ban lists are disjoint, and `Path.GetTempPath` and `Directory.GetCurrentDirectory` are classified only through CoreEnvironment, so the default-deny union has no overlap.
- Fixtures import the repository root props directly, not `tests/Directory.Build.props`, so a fixture result never depends on test-project wiring.
- `Directory.SetCurrentDirectory` is in the Mutations list (process-wide state that makes every relative path depend on it); its message still reads "Use IFileOperations".

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Comment syntax is `//`, not `#`**
- **Found during:** Task 2 first solution build (three RS0031 errors at lines of bare `#`)
- **Issue:** the plan and RESEARCH say `#` starts a comment line. Measured: the analyzer treats a `#` line as an entry, so two bare `#` lines are RS0031 "listed multiple times"; `//` lines are real comments.
- **Fix:** all headers and group labels use `//`; each list header says so. Verified in a scratch project (two `#` lines fail, two `//` lines pass).
- **Files modified:** all six `build/*.txt`
- **Committed in:** `7ce895d`

**2. [Rule 1 - Bug] A `T:` ban does not fire on a local, so the TypeBan fixture uses `typeof`**
- **Found during:** Task 3 fixture build (a `FileStream?` local compiled clean)
- **Issue:** the plan says "TypeBan (Core: a local of type `FileStream`)". Measured in a scratch project: `T:System.IO.FileStream` flags `typeof(FileStream)` and `new FileStream(...)`, and does not flag a local, field, parameter, generic argument, `as`/`is` or `FileStream.Null`.
- **Fix:** the fixture is `return typeof(FileStream);` and carries a comment with the measurement. Type bans therefore back up the member bans and never replace them, which is why every `FileStream` member and constructor is also listed.
- **Files modified:** `tests/fixtures/api-bans/TypeBan/TypeBan.cs`
- **Committed in:** `d08e0c5`

**3. [Rule 3 - Blocking] Fixture list selection needs a `Directory.Build.targets`**
- **Found during:** Task 1 design
- **Issue:** the plan selects lists through a per-project `ApiBanProfile` property, but a property set in the csproj body is not visible while `Directory.Build.props` evaluates.
- **Fix:** `tests/fixtures/api-bans/Directory.Build.targets` (not in the plan's file list) adds the lists after the project body. It has no `Exists` condition on purpose, so a renamed list fails the build instead of turning a fixture into a no-op.
- **Committed in:** `cc30cc3`, extended in `d08e0c5`

**4. [Rule 3 - Blocking] CA1711 on the collection definition class and a missing using**
- **Found during:** Task 1 build
- **Fix:** the class is `ApiBanFixtureGroup` (a type name ending in `Collection` trips CA1711); `FixtureBuild` imports `SavegameBunker.Core.Tests.Architecture` for `RepoPaths`.
- **Committed in:** `cc30cc3`

**5. [Rule 3 - Blocking] CA1416 on the Registry fixture**
- **Found during:** Task 3
- **Fix:** `[SupportedOSPlatform("windows")]` on the fixture class, on the class line so the violation stays on line 9.
- **Committed in:** `d08e0c5`

### Plan interpretations

- **Task.WaitAsync:** the plan says every `Task.WaitAsync` overload without a `TimeProvider`. `WaitAsync(CancellationToken)` reads no clock and is left alone; the `TimeSpan` overloads of `Task` and `Task<TResult>` are banned (4 IDs).
- **Additions beyond the plan's list, all in the Time list or Mutations:** `Stopwatch.GetElapsedTime(Int64)` (reads the clock itself) and `Directory.SetCurrentDirectory`. Every `FileStream` member is banned directly, not only its constructors.
- **ZipArchive and ZipArchiveEntry:** only archive-changing members are banned (see key decisions); `ZipArchiveEntry.Open`/`OpenAsync` stay read-only because verification code reads entries from a stream the seam hands out.
- **Fixture count:** the plan's scope note says "14 of them in Task 3"; Task 3 adds 12 violating projects, `CompliantApp` and `ExemptControl`, which is 14, plus Task 1's two makes the plan's 16.

---

**Total deviations:** 5 auto-fixed (2 Rule 1, 3 Rule 3) plus 4 interpretations. **Impact:** deviation 1 changes the file format plan 02-04 must parse; deviation 2 narrows what type bans prove. Scope otherwise unchanged and all acceptance checks hold.

## Issues Encountered

- An early shell call mixed a `python3` heredoc (the Windows Store stub, which blocks) with `node` edits. The node edits ran later in the background and duplicated two edits I had already made by hand; I removed the duplicates before the first build and committed nothing from the intermediate state.
- Review items for the owner (plan "Review items"): banning setter-bearing properties by `P:` ID also bans their getters: `FileSystemInfo.Attributes`, `CreationTime(Utc)`, `LastAccessTime(Utc)`, `LastWriteTime(Utc)`, `UnixFileMode`, `FileInfo.IsReadOnly`, `ZipArchive.Comment`, `ZipArchiveEntry.Comment`, `ExternalAttributes` and `LastWriteTime`. Reads go through `File.Get*` or enumeration. `Task.WaitAsync(CancellationToken)` and the `ZipArchiveEntry.Open` choice above are the other two judgement calls.
- The A2 gap is as planned: the `{Views,Infrastructure}` section turns off every RS0030 list in those two folders. Plan 02-04's source scan and the assembly-reference tests close it.
- The first nested restore of the fixtures needs network access to nuget.org for BannedApiAnalyzers (and the WindowsDesktop targeting pack on Linux); it worked in the Docker leg.

## Known Stubs

None.

## Threat Flags

None. T-02-07 to T-02-09 and T-02-SC are implemented as planned (generated IDs, per-category line assertions, two exemption sections with a per-file control, registry list in every v2 project, package pinned to 5.6.0 with `PrivateAssets=all`).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Plan 02-04 reads `build/ReadOnlyApis.txt` and `build/BannedSymbols.*.txt` with `//` comments and `ID;message` lines, and can use `DocIdUniverse.Universe()` and `DocIdUniverse.TypeId`. `Universe()` is members only; the `T:` and `N:` entries need its own resolution (type name lookup, public type in the namespace). The sets are disjoint by construction: 443 universe IDs = 229 Mutations + 212 ReadOnlyApis + 2 in CoreEnvironment.
- Plan 02-04's exemption allowlist: `src/.editorconfig` holds exactly the two sections above; the fixture editorconfig holds the `ExemptControl/PhysicalFileOperations.cs` section.
- Plan 02-08 creates `SavegameBunker.Core/IO/PhysicalFileOperations.cs`; the exemption is already in place for that exact path (folder name `IO`).
- ARCH-04 and ARCH-05 stay open in REQUIREMENTS.md because plan 02-04 also declares them.

## Self-Check: PASSED

- Files: 13 key paths checked on disk, all found (the 16 fixture projects counted by `ls tests/fixtures/api-bans/*/*.csproj`: 16).
- Commits: `cc30cc3`, `7ce895d` and `d08e0c5` are ancestors of HEAD; `git rev-list --count 5f3acf9..HEAD` printed 3 before this SUMMARY.
- Acceptance criteria re-run: Task 1 (`Microsoft.CodeAnalysis.BannedApiAnalyzers` 1 line in `src/Directory.Build.props`, `PrivateAssets="all"` 1, `api-bans` in the sln 0); Task 2 (5 list files, 243 non-comment lines in Mutations, `CreateFromDirectoryAsync` 6, 2 `RS0030 = none` lines in `src/.editorconfig`, Registry line count 1 in each props file); Task 3 (16 fixture csproj, 1 `none` line in the fixture editorconfig, 0 Failed outcomes in the Linux TRX).
- Plan verification re-run: solution build 0 warnings and 0 errors; Core.Tests 38 passed; App.Tests 5 passed; Linux leg 16 passed.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
