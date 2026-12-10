---
phase: 02-skeleton-and-contracts
plan: 16
subsystem: app-composition-root
tags: [wpf, composition-root, known-folders, p-invoke, architecture-tests, strict-analyzers]

requires:
  - phase: 02-skeleton-and-contracts
    provides: plan 02-01 EngineServices.Create and KnownFolderValues, plan 02-02 strict src/tests props and ShippedPackageTests, plan 02-14 legacy/ layout
provides:
  - src/SavegameBunker.App (WinExe, net10.0-windows) as the only composition root
  - KnownFolders.Read() resolving the five Known Folders and handing them to Core as data
  - AppComposition.CreateEngine() as the App side of the one wiring function
  - StartupErrorBox, the only pre-window message path (OD22)
  - tests/SavegameBunker.App.Tests and the App row of ShippedPackageTests
affects: [02-03, 02-04, 02-05, 02-12, phase-7, phase-8]

actuals:
  tokens: 7300
  tasks: 2
  commits: 2
plan_head_before: 0360275fe4c4e32a6ed55e4d2d1b357526d67f4c
plan_head_after: ac6af44fd59c18ea97a60484855a7e3accbbb8ce

tech-stack:
  added:
    - "WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2 (the two shipped packages, same versions as v1; App only)"
  patterns:
    - "Known Folders are resolved in App and passed to Core as KnownFolderValues; an unresolvable folder is null, never an empty string"
    - "Every DllImport carries DefaultDllImportSearchPaths(System32) inside a nested NativeMethods class"
    - "Pre-window failures go through the MessageBoxW wrapper, never the WPF message box"
    - "App-scoped analyzer suppressions live in src/.editorconfig sections with a reason line above each"

key-files:
  created:
    - src/SavegameBunker.App/SavegameBunker.App.csproj
    - src/SavegameBunker.App/App.xaml
    - src/SavegameBunker.App/App.xaml.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - src/SavegameBunker.App/StartupErrorBox.cs
    - src/SavegameBunker.App/Infrastructure/KnownFolders.cs
    - src/SavegameBunker.App/Infrastructure/AppComposition.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/SavegameBunker.App.Tests.csproj
    - tests/SavegameBunker.App.Tests/AppCompositionTests.cs
    - tests/SavegameBunker.App.Tests/KnownFoldersTests.cs
    - tests/SavegameBunker.App.Tests/AppArchitectureTests.cs
  modified:
    - SavegameBunker.sln
    - src/.editorconfig
    - tests/SavegameBunker.Core.Tests/Architecture/ShippedPackageTests.cs

key-decisions:
  - "CA1724 (type App vs namespace SavegameBunker.App) is suppressed for App.xaml.cs only, instead of renaming the WPF application class"
  - "CA1031 is suppressed for App.xaml.cs only: OnStartup's last-resort catch must catch every exception type"
  - "The startup message uses string.Format with CompositeFormat.Parse(Strings.StartupFailedText), which satisfies CA1863 without a suppression"
  - "MainWindow takes the engine in its constructor and exposes it as an internal property, so the composition result has a consumer and phase 7 builds on it"

requirements-completed: [ARCH-02, ARCH-03, ARCH-07]

coverage:
  - id: D1
    description: "App resolves Documents, Saved Games, AppData, LocalAppData and UserProfile and hands them to Core as KnownFolderValues; empty or failed values reach Core as null"
    requirement: ARCH-07
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/KnownFoldersTests.cs (3 facts), dotnet test tests/SavegameBunker.App.Tests -c Release: 5 passed"
        status: pass
    human_judgment: false
  - id: D2
    description: "The engine built by AppComposition.CreateEngine() resolves %DOCUMENTS%/x to the machine's Documents folder plus x"
    requirement: ARCH-02
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/AppCompositionTests.cs#Engine_resolves_documents_template_to_the_machines_documents_folder"
        status: pass
    human_judgment: false
  - id: D3
    description: "App ships exactly WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2; App and App.Tests evaluate TreatWarningsAsErrors and AnalysisLevel 10.0-all and build with zero diagnostics"
    requirement: ARCH-03
    verification:
      - kind: integration
        ref: "ShippedPackageTests (App row) and StrictnessTests via dotnet test tests/SavegameBunker.Core.Tests --filter FullyQualifiedName~Architecture: 22 passed; dotnet build SavegameBunker.sln -c Release: 0 Warning(s), 0 Error(s)"
        status: pass
    human_judgment: false
  - id: D4
    description: "The only pre-window message path is the MessageBoxW wrapper and the startup catch uses it; the App never references the registry"
    requirement: ARCH-02
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/AppArchitectureTests.cs#App_assembly_references_no_registry_assembly; grep -rl System.Windows.MessageBox src/SavegameBunker.App prints 0"
        status: pass
    human_judgment: false
  - id: D5
    description: "StartupErrorBox actually shows the box and App.OnStartup's catch exits with code 1 when startup fails"
    verification: []
    human_judgment: true
    rationale: "The box is a modal Win32 dialog and the catch path needs a forced startup failure; no test drives either, so a person must trigger a failure once to see it."

duration: 4min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 16: App skeleton and composition root Summary

**`SavegameBunker.App` now exists as the only composition root: it reads the five Known Folders itself (`SHGetKnownFolderPath` for Saved Games), hands them to Core as `KnownFolderValues` through `EngineServices.Create`, ships exactly WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2 under strict analyzers, and reports pre-window failures through a `MessageBoxW` P/Invoke.**

## Performance

- **Duration:** about 4 min (05:15 to 05:19 UTC, 2026-12-10)
- **Started:** 2026-12-10T05:15:41Z
- **Completed:** 2026-12-10T05:18:47Z (last commit; SUMMARY follows)
- **Tasks:** 2 (tracer, then expansion)
- **Files modified:** 17 in the two commits (14 created under App and App.Tests, 3 modified)

## Accomplishments

- App project (`WinExe`, `net10.0-windows`, `UseWPF`, `NeutralLanguage en`) with exactly the two shipped `PackageReference`s and a reference to Core; it is in the solution under `src`.
- `KnownFolders.Read()` builds Core's `KnownFolderValues`: Documents from `MyDocuments` (null when empty), Saved Games from `SHGetKnownFolderPath` (null on failure or an empty path), AppData, LocalAppData and UserProfile from `Environment.GetFolderPath`. Both imports pin `DllImportSearchPath.System32` (T-02-04).
- `AppComposition.CreateEngine()` is `EngineServices.Create(KnownFolders.Read())`; `App.OnStartup` calls it and hands the engine to `Views/MainWindow`.
- `StartupErrorBox.Show` (OD22) wraps `MessageBoxW`; `OnStartup`'s catch calls it and shuts down with exit code 1.
- `Properties/Strings.resx` plus a checked-in `Strings.Designer.cs` in the generator's shape carry the three user-visible strings.
- `App.Tests` (net10.0-windows, 5 tests) proves the folder values, the wiring (`%DOCUMENTS%/x`) and the no-registry rule. `ShippedPackageTests` has the App row, so the package theory sees App as mapped.
- Verification: `dotnet build SavegameBunker.sln -c Release` gives 0 Warning(s), 0 Error(s); App.Tests 5 passed; Core.Tests architecture filter 22 passed (StrictnessTests, ShippedPackageTests and ProjectReferenceTests pick up App and App.Tests).

## Task Commits

1. **Task 1: App project, Known Folders, composition and package row (tracer)** - `d2ad71a` (feat)
2. **Task 2: pre-window error path, Known Folder tests and registry guard** - `ac6af44` (feat)

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] CA1724 on the application class**
- **Found during:** Task 1 first build
- **Issue:** type `App` conflicts with the root namespace `SavegameBunker.App` (error under `10.0-all` and TreatWarningsAsErrors). The plan's note lists CA1060 only.
- **Fix:** CA1724 set to none in a `[SavegameBunker.App/App.xaml.cs]` section of `src/.editorconfig`, with a reason line above it. Renaming the WPF application class was rejected: the class name is the WPF convention and the namespace is fixed by the plan.
- **Files modified:** `src/.editorconfig`
- **Committed in:** `d2ad71a`

**2. [Rule 3 - Blocking] CA1031 on the last-resort catch**
- **Found during:** Task 2 build
- **Issue:** the plan-mandated catch of every exception in `OnStartup` trips CA1031. `src/.editorconfig` is not in Task 2's file list.
- **Fix:** CA1031 set to none in the same `[SavegameBunker.App/App.xaml.cs]` section, with a reason line.
- **Files modified:** `src/.editorconfig`
- **Committed in:** `ac6af44`

**3. [Rule 3 - Blocking] CA1863 on the startup message format**
- **Found during:** Task 2 build
- **Issue:** `string.Format` over a resource string is flagged.
- **Fix:** `CompositeFormat.Parse(Strings.StartupFailedText)` inside the call (the failure path runs at most once). No suppression added.
- **Files modified:** `src/SavegameBunker.App/App.xaml.cs`
- **Committed in:** `ac6af44`

**4. [Rule 3 - Blocking] System.IO is not an implicit using under UseWPF**
- **Found during:** Task 1 build (`Path` in `AppCompositionTests`); the same applies to `KnownFoldersTests`
- **Fix:** explicit `using System.IO;` in the two test files.
- **Committed in:** `d2ad71a`, `ac6af44`

**5. [Plan wording] No `tests/.editorconfig` change**
- Task 2's step 5 allows an App.Tests-scoped section only if a rule trips. None did, so the file is untouched; the existing `[*.cs]` test section covers App.Tests.

**6. [Plan wording] Engine consumer**
- The plan's `MainWindow` is "plain, no content yet". It takes the engine as a constructor argument and exposes it as an internal property so the `CreateEngine()` result has a consumer instead of an unused local. Phase 7 builds on it.

---

**Total deviations:** 4 auto-fixed (all Rule 3) plus 2 plan-wording interpretations. **Impact:** no change to scope or behaviour; the two new suppressions are file-scoped and reasoned, and the plan's acceptance checks (`severity = none` lines each have a comment above) still print 0.

## Issues Encountered

- `dotnet build` of the whole solution never opens the window, so D5 (the message box and exit code 1) is not covered by a test; it is listed as a human-judgment deliverable above.
- Git prints LF-to-CRLF warnings for the new files; they follow the repository's `.gitattributes` and are not content changes.
- Untracked `.planning/phases/06-design/*` belongs to another workstream and was left alone.

## Known Stubs

None. `MainWindow` is intentionally empty until phase 7; it is the plan's stated shape, not a stub that hides data.

## Threat Flags

None. The P/Invoke surface (shell32, ole32, user32) is exactly what T-02-04 covers, and every import carries `DefaultDllImportSearchPaths(System32)`. The package surface is the two packages of T-02-SC, pinned by the App row of `ShippedPackageTests`.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Plan 02-03 can wire the ban lists into App: `StartupErrorBox.cs` sits at the App root outside `Views/` and `Infrastructure/`, and `KnownFolders` and `StartupErrorBox` are the only two files with P/Invoke (plan 02-04's allowlist names both).
- Plan 02-12 widens `AppComposition.CreateEngine()` with the final `EngineServices.Create` arguments.
- ARCH-07 stays open in REQUIREMENTS.md: plans 02-07, 02-09 and 02-10 still declare it.

## Self-Check: PASSED

- Files: all 14 created paths exist on disk; the three modified files are in the commits.
- Commits: `d2ad71a` and `ac6af44` are ancestors of HEAD; `git rev-list --count 0360275..HEAD` printed 2 before this SUMMARY.
- Acceptance criteria re-run: App has 2 `PackageReference`s; `WPF-UI` appears in ShippedPackageTests; `DefaultDllImportSearchPaths` appears twice in KnownFolders.cs; `MessageBoxW` 3 hits and `StartupErrorBox.Show` 1 hit; 0 files reference `System.Windows.MessageBox`; the severity-comment awk check prints 0.
- Plan verification re-run: solution build 0 warnings and 0 errors, App.Tests 5 passed, Core.Tests architecture 22 passed.

---
*Phase: 02-skeleton-and-contracts*
*Completed: 2026-12-10*
