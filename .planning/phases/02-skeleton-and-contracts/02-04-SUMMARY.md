---
phase: 02-skeleton-and-contracts
plan: 04
subsystem: api-ban-guards
tags: [banned-api-analyzers, default-deny, p-invoke, editorconfig, wiki, od3, od22]

requires:
  - phase: 02-skeleton-and-contracts
    provides: plan 02-03 ban lists, ReadOnlyApis.txt, DocIdUniverse, fixture harness; plan 02-16 StartupErrorBox and KnownFolders
provides:
  - BanEntry parser/resolver and BanListGuardTests (resolve guard, default-deny completeness, disjointness, stale check)
  - UiBanListGuardTests (Ui list resolved where WPF loads)
  - BanExemptionTests, PInvokeInventoryTests, AppExemptFolderScanTests (allowlist-pinned exemptions, native calls and exempt folders)
  - BHV-BUILD-001 (wiki page behaviors/build-enforcement.md) linked both ways to the no-registry invariant
  - CLAUDE.md, DECISIONS.md and README.md carrying OD3 (exactly two shipped packages)
affects: [02-06, 02-08, phase-3, phase-4, phase-5, phase-7, phase-8]

actuals:
  tokens: 15000
  tasks: 3
  commits: 3
plan_head_before: 3db88573a48a939d9fbcf42eaaf90f8c2e362f30
plan_head_after: ac2071c2f2ac49ecb6ed773648f070a801e0781e

tech-stack:
  added: []
  patterns:
    - "Guards parse repository files as data and compare sets, so entry order never changes a verdict"
    - "The ban-list parser is linked as source into App.Tests, where WPF types load, instead of shared through a package"
    - "Every allowlist row in a guard carries a comment saying why it exists"

key-files:
  created:
    - tests/SavegameBunker.Core.Tests/Guards/BanEntry.cs
    - tests/SavegameBunker.Core.Tests/Guards/BanListGuardTests.cs
    - tests/SavegameBunker.Core.Tests/Guards/BanExemptionTests.cs
    - tests/SavegameBunker.Core.Tests/Guards/PInvokeInventoryTests.cs
    - tests/SavegameBunker.Core.Tests/Guards/AppExemptFolderScanTests.cs
    - tests/SavegameBunker.Core.Tests/Guards/SourceScan.cs
    - tests/SavegameBunker.App.Tests/UiBanListGuardTests.cs
    - docs/wiki/behaviors/build-enforcement.md
  modified:
    - tests/SavegameBunker.App.Tests/SavegameBunker.App.Tests.csproj
    - tests/SavegameBunker.Core.Tests/Guards/ApiBanFixtureTests.cs
    - CLAUDE.md
    - docs/DECISIONS.md
    - README.md
    - docs/wiki/invariants/no-registry.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "The guards read `//` as the only comment marker; a `#` line is parsed as an entry because the analyzer reads it as one, so it fails the resolve guard"
  - "The RS0030 source scan exempts the whole tests/SavegameBunker.Core.Tests/Guards folder, since the guards name the id as data; fixtures and every other .cs are scanned"
  - "A pragma without ids (`#pragma warning disable`) counts as silencing RS0030, because it disables every rule"
  - "Default-deny treats a read-only entry whose declaring type is T:-banned as an overlap, not only a direct ID clash"
  - "App.Tests links BanEntry, DocIdUniverse and RepoPaths from Core.Tests and adds System.IO to its usings (WPF projects drop it)"

requirements-completed: [ARCH-04, ARCH-05, ARCH-08]

coverage:
  - id: D1
    description: "Every non-comment entry of every ban list resolves to a real symbol (Mutations, Time, Registry, CoreEnvironment in Core.Tests; Ui in App.Tests), and an empty list file or a comment line is never an entry"
    requirement: ARCH-05
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Guards/BanListGuardTests.cs#Every_entry_of_the_Core_lists_resolves"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/UiBanListGuardTests.cs#Every_entry_of_the_Ui_list_resolves"
        status: pass
      - kind: other
        ref: "mutation check: a typo entry appended to the Time list failed the resolve guard with BannedSymbols.Time.txt:34 named; list restored"
        status: pass
    human_judgment: false
  - id: D2
    description: "Default-deny: all 443 members of the 12 universe types are banned (directly or by T: ban) or reviewed read-only exactly once, the two sets are disjoint and the allowlist holds no stale ID; StreamWriter and Path are inside the universe"
    requirement: ARCH-05
    verification:
      - kind: unit
        ref: "BanListGuardTests#Every_default_deny_member_is_banned_or_reviewed_read_only, ReadOnlyApis_and_the_bans_do_not_overlap, Every_ReadOnlyApis_entry_exists_in_the_universe, No_id_is_listed_twice_across_the_ban_lists_and_ReadOnlyApis, The_verdict_does_not_depend_on_the_order_of_the_inputs"
        status: pass
      - kind: other
        ref: "mutation check: deleting Path.GetExtension from ReadOnlyApis.txt failed the default-deny guard naming the ID; list restored"
        status: pass
    human_judgment: false
  - id: D3
    description: "RS0030 exemption sections equal a three-row allowlist; no pragma, SuppressMessage, NoWarn or props mention silences RS0030; exclude_generated_code is set nowhere; StartupErrorBox.cs is the only file naming MessageBoxW and nothing in src names System.Windows.MessageBox (OD22)"
    requirement: ARCH-05
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Guards/BanExemptionTests.cs (7 facts)"
        status: pass
      - kind: other
        ref: "mutation check: an extra RS0030 = none section in tests/.editorconfig failed Exemption_sections_equal_the_allowlist naming the section; file restored"
        status: pass
    human_judgment: false
  - id: D4
    description: "The (file, entry point) P/Invoke inventory of src equals the allowlist; Core declares none and uses no NativeLibrary or unmanaged function pointer; the App Views and Infrastructure folders name no mutation, time, registry or MessageBox token"
    requirement: ARCH-05
    verification:
      - kind: unit
        ref: "PInvokeInventoryTests (4 facts), AppExemptFolderScanTests (3 facts)"
        status: pass
      - kind: other
        ref: "mutation check: a DeleteFileW P/Invoke in Core and a File.Delete in Views/ failed three guards with file and line named; probes removed"
        status: pass
    human_judgment: false
  - id: D5
    description: "CLAUDE.md states 'Exactly two shipped packages' with build-only analyzers and test-only packages as the exceptions and no longer carries the ZIP sentence; DECISIONS.md and README.md say the same; the no-registry invariant is verified by BHV-BUILD-001 and the lint reports 0 errors and 0 warnings"
    requirement: ARCH-08
    verification:
      - kind: other
        ref: "grep gates of Task 3 (7 acceptance criteria) and pwsh scripts/lint-wiki.ps1: 0 error(s), 0 warning(s)"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Guards/ApiBanFixtureTests.cs#A_registry_call_fails_the_build (Trait Behavior BHV-BUILD-001)"
        status: pass
    human_judgment: false

duration: 16min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 04: Ban-list guards and OD3 documentation Summary

**Five guard classes now fail a build when a ban entry stops resolving, when a mutator of the twelve default-deny types is neither banned nor reviewed, when an RS0030 exemption or P/Invoke appears outside a three-row and a three-row allowlist, or when the App's exempt folders name a forbidden API; CLAUDE.md, DECISIONS and README state OD3, and BHV-BUILD-001 gives the no-registry invariant its verifying test.**

## Performance

- **Duration:** about 16 min of wall clock by `date` (05:39 to 05:55 UTC); a blocked shell added idle time not counted here
- **Tasks:** 3 (one tracer, two auto)
- **Commits:** 3 task commits
- **Files:** 16 paths in the three commits (8 new, 8 modified)

## Accomplishments

- **Tracer (Task 1):** `BanEntry` parses the `build/` lists (blank lines and `//` lines skipped, `;message` split off, file and line kept) and resolves each entry: `T:` by type name over the runtime assemblies, `N:` by at least one public type in the namespace, `M:`/`P:` by membership in `DocIdUniverse.IdsOf(type)` (nested types tried with `+`). `BanListGuardTests` runs the resolve guard over the Core lists, the default-deny classification of the 443 universe IDs, the disjointness and stale-ID checks, a duplicate-ID check, and set-order independence on a synthetic universe. `UiBanListGuardTests` resolves the Ui list in App.Tests, where PresentationFramework and WindowsBase load. The tracer `<verify>` was re-run end to end and passed before the expansion tasks.
- **Exemption and suppression guards (Task 2):** the `.editorconfig` and `.globalconfig` sections that set RS0030 to anything but `error` equal `{src Core PhysicalFileOperations, src App Views/Infrastructure, fixture ExemptControl}`; no `.cs` outside the guard folder names RS0030 or carries a blanket `#pragma warning disable`; no csproj, props or targets file (root `Directory.Build.*` included) names RS0030 or `exclude_generated_code`; `StartupErrorBox.cs` is the only file naming `MessageBoxW` and no source names `System.Windows.MessageBox` (OD22).
- **P/Invoke and exempt-folder guards (Task 2):** the inventory finds exactly `SHGetKnownFolderPath`, `CoTaskMemFree` (KnownFolders.cs) and `MessageBoxW` (StartupErrorBox.cs); Core declares none. The App Views/Infrastructure scan carries 14 fixed tokens plus one `File.<Member>(` / `Directory.<Member>(` token per banned static member, derived from the Mutations list.
- **Documentation (Task 3):** CLAUDE.md first hard-constraint bullet is now "Exactly two shipped packages" with the two exceptions, and the Threading paragraph lost the stale `ZipFile.CreateFromDirectory` sentence; DECISIONS.md and README.md match. New wiki page `behaviors/build-enforcement.md` defines BHV-BUILD-001; the Registry row left the fixture theory and became `A_registry_call_fails_the_build`.
- **Regression:** solution build 0 warnings, 0 errors; Core.Tests 62 passed (was 38 plus 24 new), App.Tests 6 passed; lint 0 errors, 0 warnings (the empty-`verified_by` warning is gone).

## Task Commits

1. **Task 1: resolve guard and default-deny completeness (tracer)** - `8b89844` (test)
2. **Task 2: exemption, suppression, P/Invoke and exempt-folder guards** - `82422a4` (test)
3. **Task 3: OD3 documentation and BHV-BUILD-001** - `ac2071c` (docs)

## Decisions Made

- `#` is not a comment in the guards, matching the analyzer (plan 02-03 deviation 1). A `#` line therefore fails resolution instead of being skipped silently.
- The Guards folder of Core.Tests is the only place a `.cs` file may name RS0030, because the guards use the id as data; everything else, fixtures included, is scanned.
- A blanket `#pragma warning disable` counts as silencing RS0030. The plan named only pragma and SuppressMessage that mention the id; a pragma without ids is the obvious way around that text search.
- A `ReadOnlyApis.txt` member whose declaring type has a `T:` ban counts as an overlap, because the type ban already bans it.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] App.Tests needs the parser, so it links three source files and a `System.IO` using**
- **Found during:** Task 1 (`UiBanListGuardTests` could not see `BanEntry`)
- **Issue:** the plan lists `UiBanListGuardTests.cs` as App.Tests' only file, but "resolved the same way" needs the shared parser. A WPF project also drops `System.IO` from its implicit usings, so the linked sources failed with CS0103.
- **Fix:** `tests/SavegameBunker.App.Tests/SavegameBunker.App.Tests.csproj` links `BanEntry.cs`, `DocIdUniverse.cs` and `RepoPaths.cs` from Core.Tests and adds `<Using Include="System.IO" />`.
- **Files modified:** `tests/SavegameBunker.App.Tests/SavegameBunker.App.Tests.csproj` (not in the plan's file list)
- **Committed in:** `8b89844`

**2. [Rule 3 - Blocking] A shared source-scanning helper, `SourceScan.cs`**
- **Found during:** Task 2
- **Issue:** three guards need the same comment-line filter and bin/obj-free file enumeration; writing it three times would drift.
- **Fix:** `tests/SavegameBunker.Core.Tests/Guards/SourceScan.cs` (not in the plan's file list) holds `Files`, `CodeLines`, `ContainsToken` and `Relative`.
- **Committed in:** `82422a4`

**3. [Rule 1 - Bug] Comment marker `//`, not `#`**
- **Found during:** Task 1 design (from 02-03's summary)
- **Issue:** the plan's `BanEntry` text says to skip lines starting with `#`; the lists use `//` and the analyzer reads `#` as an entry.
- **Fix:** `BanEntry.Parse` skips blank and `//` lines only.
- **Committed in:** `8b89844`

### Plan interpretations and additions

- **Extra facts beyond the plan's list:** parser behaviour (`Comment_lines_are_never_entries_and_the_message_is_split_off`, `A_list_file_with_only_comments_counts_as_empty`), `No_id_is_listed_twice_across_the_ban_lists_and_ReadOnlyApis`, `A_pragma_without_ids_counts_as_silencing`, `The_config_parser_reads_sections_keys_and_ignores_comments`, scanner self-tests for P/Invoke and the token scan. They make the ARCH-05 "empty", "ordering" and "adjacency" truths non-vacuous.
- **Props scan covers the root `Directory.Build.*`** as well as `src/` and `tests/`, because the root props feed both.
- **`extern` anywhere in Core** (not only `static extern`) fails the Core native-code fact, together with `DllImport`, `LibraryImport`, `NativeLibrary` and `delegate*`.
- **Resolution assemblies:** `T:`/`N:` entries resolve against every `System*.dll` and `Microsoft*.dll` of the runtime folder (loaded once), plus the three WPF anchor assemblies in App.Tests.

---

**Total deviations:** 3 auto-fixed (1 Rule 1, 2 Rule 3) plus 4 interpretations. **Impact:** no production code touched; two files outside the plan's list, both test infrastructure.

## Issues Encountered

- A shell call began with a bare `python -` (the Windows Store stub waits on stdin) and hung two background shells for about 40 minutes. The `sed` queued behind it ran late and added a duplicate `Using` line to the App.Tests csproj, which I removed before any commit. The two stray `python.exe` processes were killed.
- Mutation checks were run and every probe reverted: a typo ID in the Time list, a deleted read-only entry, an extra RS0030 section, a `DeleteFileW` P/Invoke in Core and a `File.Delete` in `Views/`. Each failed exactly the guard meant to catch it (`git status` clean of probes afterwards).
- The A2 residual risk stands as planned: an alias such as `using F = System.IO.File;` evades the token scan in the two exempt folders; the assembly-reference tests are the other layer. Left to review.
- Out of scope, not touched: `.planning/phases/06-design/*` untracked files belong to another workstream.

## Known Stubs

None.

## Threat Flags

None. T-02-11 to T-02-14 are implemented as planned; T-02-SC holds (no package added; the only `PackageReference` change is none).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Plan 02-06 adds `CreateFileW` and `GetFinalPathNameByHandleW` P/Invokes: it must add the two `(file, entry point)` rows to `PInvokeInventoryTests.Allowed` in the same commit, and the declarations need CA2101 and CA5392 attributes (`CharSet.Unicode`, `DefaultDllImportSearchPaths`).
- Plan 02-08 creates `SavegameBunker.Core/IO/PhysicalFileOperations.cs`; the exemption section and its allowlist row already exist.
- A new SDK overload of any universe type now fails `Every_default_deny_member_is_banned_or_reviewed_read_only` with its ID named; classify it in a ban list or `build/ReadOnlyApis.txt`.
- ARCH-04, ARCH-05 and ARCH-08 are marked complete if no later plan declares them (REQUIREMENTS.md shared-ID gate).

## Self-Check: PASSED

- Files: the 8 created paths and the modified paths exist on disk.
- Commits: `8b89844`, `82422a4` and `ac2071c` are ancestors of HEAD; `git rev-list --count 3db8857..HEAD` printed 3 before this SUMMARY.
- Acceptance criteria re-run: Task 1 (`ReadOnlyApis.txt` 5, `BannedSymbols.Ui.txt` 2); Task 2 (`StartupErrorBox.cs` 1, `MessageBoxW` 1); Task 3 (`Exactly two NuGet` 0, `has no async overload` 0, `TimeProvider.Testing` 1, DECISIONS `Exactly two shipped packages` 1, `verified_by: []` 0, `BHV-BUILD-001` 2, `build-enforcement.md` in index 1, CLAUDE.md wording exactly once).
- Plan verification re-run: solution build 0 warnings and 0 errors; Core.Tests 62 passed; App.Tests 6 passed; lint 0 errors and 0 warnings.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
