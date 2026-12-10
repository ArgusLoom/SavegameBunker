---
phase: 02-skeleton-and-contracts
verified: 2026-12-10T15:53:09Z
status: passed
score: 5/5 must-haves verified
covered_files:
  - ".github/workflows/test.yml"
  - ".planning/phases/02-skeleton-and-contracts/02-01-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-01-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-02-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-02-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-03-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-03-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-04-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-04-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-05-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-05-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-06-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-06-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-07-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-07-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-08-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-08-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-09-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-09-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-10-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-10-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-11-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-11-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-12-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-12-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-13-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-13-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-14-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-14-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-15-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-15-SUMMARY.md"
  - ".planning/phases/02-skeleton-and-contracts/02-16-PLAN.md"
  - ".planning/phases/02-skeleton-and-contracts/02-16-SUMMARY.md"
  - "build/BannedSymbols.CoreEnvironment.txt"
  - "build/BannedSymbols.Mutations.txt"
  - "build/BannedSymbols.Time.txt"
  - "scripts/check-test-skips.ps1"
  - "scripts/test-linux-leg.ps1"
  - "src/.editorconfig"
  - "src/SavegameBunker.App/Formatting/SizeFormat.cs"
  - "src/SavegameBunker.App/Infrastructure/KnownFolders.cs"
  - "src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs"
  - "src/SavegameBunker.App/StartupErrorBox.cs"
  - "src/SavegameBunker.App/Views/Converters/RelativeTimeConverter.cs"
  - "src/SavegameBunker.Core/Domain/GameId.cs"
  - "src/SavegameBunker.Core/EngineServices.cs"
  - "src/SavegameBunker.Core/IO/ArchiveContracts.cs"
  - "src/SavegameBunker.Core/IO/PhysicalFileOperations.cs"
  - "src/SavegameBunker.Core/Operations/OperationQueue.cs"
  - "src/SavegameBunker.Core/Paths/ArchiveEntryPath.cs"
  - "src/SavegameBunker.Core/Paths/PathResolver.cs"
  - "tests/SavegameBunker.App.Tests/KnownFoldersTests.cs"
  - "tests/SavegameBunker.App.Tests/RelativeTimeConverterTests.cs"
  - "tests/SavegameBunker.App.Tests/SizeFormatTests.cs"
  - "tests/SavegameBunker.App.Tests/WindowsPathCanonicalizerContractTests.cs"
  - "tests/SavegameBunker.Core.Tests/Architecture/ShippedPackageTests.cs"
  - "tests/SavegameBunker.Core.Tests/Guards/ApiBanFixtureTests.cs"
  - "tests/SavegameBunker.Core.Tests/Guards/BanExemptionTests.cs"
  - "tests/SavegameBunker.Core.Tests/Guards/SourceScan.cs"
  - "tests/SavegameBunker.Core.Tests/Guards/SourceScanTests.cs"
  - "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs"
  - "tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs"
  - "tests/SavegameBunker.Core.Tests/Paths/ArchiveEntryPathTests.cs"
  - "tests/SavegameBunker.Core.Tests/Paths/PathResolverTests.cs"
covered_digest: "v4:sha256:d97c690d337f8764e3c2092155d0e9b5dc4a1a99f1aa2908ae78434842688865"
behavior_unverified: 0
overrides_applied: 0
re_verification:
  previous_status: passed
  previous_score: 5/5
  reason: "Report went stale: covered source files changed by the fixes for 02-REVIEW.md and 02-REVIEW-2.md (27d8b15..4636e72)"
  gaps_closed: []
  gaps_remaining: []
  regressions: []
deferred:
  - truth: "Visual check of merged v1 styles and icons"
    addressed_in: "Phase 7"
    evidence: "Phase 7 success criterion 1: 'The user sees the main window per UI-SPEC.md'. Themes/Styles.xaml and Icons/SavegameBunkerIcons.xaml are copied in Phase 2 but nothing renders them before the Phase 7 shell."
deferred_uat:
  - item: "MessageBoxW startup error box (OD22)"
    reason: "Pre-window native dialog; needs a real desktop session. Wiring and P/Invoke pin are proven by test."
  - item: "Visual check of merged v1 styles and icons"
    reason: "Styles.xaml and icons are copied, but no v2 shell uses them until Phase 7. Review there."
  - item: "Open a backup root on a live UNC share (\\\\server\\share\\...)"
    reason: "This machine reaches no SMB share. The extended-length UNC and share-root forms are unit-tested on the string (2cba466); a failed open is Attempt.Failed, which refuses the path (fail closed). Re-review IN-03."
---

# Phase 2: Skeleton and contracts - Verification Report

**Phase Goal:** The solution has its final shape and every cross-cutting contract is fixed once and enforced by the build, so no later phase retrofits cancellation, the clock, typed outcomes, the filesystem seam, the operation queue or string ownership.
**Verified:** 2026-12-10T15:53:09Z
**Status:** passed
**Re-verification:** Yes. The earlier `passed` report went stale when the fixes for `02-REVIEW.md` and `02-REVIEW-2.md` changed covered files. All five success criteria were verified again against the code at HEAD 4636e72.
**HEAD:** 4636e72

## Goal Achievement

### Observable Truths (ROADMAP success criteria)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | v1 builds and runs unchanged from `legacy/` with its own props; old Tests project deleted; Core (net10.0, no Windows API) and App build; architecture tests exist; CLAUDE.md says "exactly two shipped packages" | VERIFIED | `git log -- legacy` still shows only the move commit 72dd423. No review fix touched `legacy/`. `git ls-files tests/SavegameBunker.Tests` is empty; the folder on disk holds untracked build output only. The Core csproj targets `net10.0` and has no PackageReference. The App csproj has exactly WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2. CLAUDE.md line 78 says "Exactly two shipped packages". There is no "no async ZIP" text in CLAUDE.md, README or DECISIONS. `ShippedPackageTests` now exempts only BannedApiAnalyzers, by name (review WR-09, 900ca36). The Architecture tests pass (see spot-checks). |
| 2 | Every v2 project is strict (`TreatWarningsAsErrors`, `10.0-all`); every ban is proven (resolves, default-deny, exemptions = allowlist, one failing fixture per syntax category plus compliant controls) | VERIFIED | `src/` and `tests/` `Directory.Build.props` set both values. `src/.editorconfig` still has exactly two RS0030 `none` sections (`PhysicalFileOperations.cs`, App `Views`/`Infrastructure`). The review fixes add bans: Core gets `Process`; all projects get `MemoryMappedFile`, `FileSystemAclExtensions` and the 14 timed `Wait`/`WaitAsync`/`PeriodicTimer(TimeSpan)` overloads (7888c15). `BanListGuardTests` resolves every entry. `BanExemptionTests` now also catches category-wide or global severities, `RunAnalyzers` off and removed AdditionalFiles, and scans the root configs with positive controls (1ada8f3, 82490b5). `SourceScan` drops only lines that are wholly comment and skips string and char literals (e836664, be68979). I re-ran Guards and Architecture: 106 passed, 0 failed (81 before the fixes; the new tests are the guard self-tests). The Release build of the whole solution has 0 warnings. |
| 3 | CI on push/PR with Core and V2Driver on ubuntu and windows, V1 and App tests on windows; path tests pass on V2Driver; every other slice pending, none failed; V1 passes all | VERIFIED | `.github/workflows/test.yml` is unchanged by the fixes. It has a `test` job on windows-latest (whole sln) and a `test-linux` job on ubuntu-latest (Core.Tests plus Acceptance). Triggers: push to `dev/refactoring`/`main`, PR to `main`, `workflow_call`. I re-ran `PathsContract_V2`: 81 passed, 0 failed. Orchestrator full run at HEAD: Acceptance 148 passed, 267 skipped (pending), 0 failed. Acceptance.V1 348 passed, 25 skipped, 0 failed. Linux leg green. The skip gate now collapses newlines in echoed test names (3d92bce). `test-linux-leg.ps1` deletes only `*.trx` files and defaults its results folder (e8524bf). |
| 4 | Unsafe names/ids cannot get through: `GameId`, `ArchiveName` comparer, one `ArchiveEntryPath` validator, one `WindowsPathComparer`, typed outcomes with resx coverage | VERIFIED | `GameId`, `ArchiveName`/`ArchiveNameComparer`, `WindowsPathComparer` and `ResxCoverageTests` are unchanged. `ArchiveEntryPath.Validate` is unchanged. It gained `ZipName` (segments joined with `/`, plus a trailing `/` for a directory) (1492b57). `PhysicalFileOperations` now writes and looks up every ZIP entry by `ZipName` (lines 165, 223, 444-445, 460), so `dir\b.bin` cannot reach an archive as a literal backslash. `PackedEntry` documents that manifest keys use `ZipName`. My full Core.Tests run (Domain, Paths, Outcomes included) and App.Tests run are green. |
| 5 | Seams fixed and testable: `TimeProvider` everywhere, `Cancelled` first-class with cleanup under `None`, throttled progress with op id, `IFileOperations` with mutation inventory and fault wrapper (dead state), `IPathCanonicalizer`, `Snapshot`/`Diff`/`EnsureBackup` incl. `Failed(AllUnreadable)`, single-slot `OperationQueue`, one `EngineServices.Create` | VERIFIED | `OperationQueue.CancelCurrent` decides and signals the cancel inside `lock (_gate)`. `EnterFinishing` goes through `ChangeState`, which takes the same `_gate`. The token is cancelled only when the phase is not `Finishing` (608e758, closes CR-01 and re-review WR-01). `Slot.Cancel` uses `CancelAsync`, so body callbacks run off the caller's thread and outside the slot lock, and a callback's exception is observed and dropped (82bedbd). Named tests: `A_cancel_after_EnterFinishing_leaves_the_body_token_uncancelled`, `A_cancel_racing_EnterFinishing_cancels_the_token_only_when_it_was_recorded_before_Finishing`, `A_throwing_cancel_callback_neither_escapes_CancelCurrent_nor_hides_the_cancel_state` and `A_cancel_callback_runs_after_CancelCurrent_returns_and_not_inside_it`. I ran OperationQueueTests 3 times: 31 of 31 passed each time. `WindowsPathCanonicalizer` opens paths in extended-length form, and `ToExtendedLength` is unit-tested for local, UNC and share-root inputs (fd0eddc, 2cba466). The Time ban list grew. `EngineServices.Create` is still the one wiring function, called by `AppComposition.CreateEngine` and `V2Driver`. The other seams are unchanged and their tests pass in the full Core.Tests run. |

**Score:** 5/5 truths verified (0 behavior-unverified). Named passing tests cover each behavior-dependent invariant: queue cancel and Finishing, the cancel-callback isolation, the fault wrapper's dead state and cleanup under `CancellationToken.None`.

### Deferred Items

| # | Item | Addressed In | Evidence |
|---|------|-------------|----------|
| 1 | Visual check of merged v1 styles and icons | Phase 7 | SC1: "The user sees the main window per `UI-SPEC.md`". Phase 2 copies the styles and icons, but nothing renders them before the Phase 7 shell. |

### Advisory (New Scope, Unevidenced)

None.

### Required Artifacts

| Artifact | Status | Details |
|----------|--------|---------|
| `legacy/` (SavegameBunker, FixtureGen, props, editorconfig) | VERIFIED | One move commit; untouched since |
| `src/SavegameBunker.Core` (net10.0) | VERIFIED | Substantive. No Windows reference (the portability test passes). |
| `src/SavegameBunker.App` (net10.0-windows) | VERIFIED | Two packages. `StartupErrorBox`, `KnownFolders`, `WindowsPathCanonicalizer` and `AppComposition` are wired. |
| `tests/SavegameBunker.Core.Tests`, `App.Tests`, `Acceptance` (V2), `Acceptance.V1` | VERIFIED | All in the solution; counts below |
| `build/BannedSymbols.*.txt` | VERIFIED | Five lists, wired through the csproj and props files. The new entries resolve (`BanListGuardTests`). |
| `src/.editorconfig` exemptions | VERIFIED | Exactly two, matching the allowlist test |
| `.github/workflows/test.yml` | VERIFIED | Two OS jobs plus the skip gate |
| `Diff.Compare` | Contract only | Throws `NotImplementedException` by design (BAK-09, Phase 4). The roadmap requires only that the contract exist. |

### Key Link Verification

| From | To | Status | Details |
|------|----|--------|---------|
| `App.xaml.cs` | `AppComposition.CreateEngine` -> `EngineServices.Create` | WIRED | `AppComposition.cs:20` |
| `V2Driver` | `EngineServices.Create` | WIRED | `V2Driver.cs:26`. Real Core `Paths` backs the Paths slice. |
| `ErrorCode` | App `Strings.resx` | WIRED | Enforced by `ResxCoverageTests` |
| `PhysicalFileOperations` | `ArchiveEntryPath.ZipName` | WIRED | Used for both writing and lookup of ZIP entries |
| `WindowsPathCanonicalizer.CreateFileW` | `ToExtendedLength` | WIRED | `WindowsPathCanonicalizer.cs:127` |
| `OperationContext.EnterFinishing` | `OperationQueue._gate` | WIRED | `ChangeState` takes `_gate`, the same lock as `CancelCurrent` |
| Ban lists | projects | WIRED | AdditionalFiles in the Core and App csproj files and in the `src`/`tests` props |

### Data-Flow Trace (Level 4)

Not applicable. The phase renders no dynamic data, and no v2 shell exists before Phase 7.

### Behavioral Spot-Checks (run by this verifier at HEAD 4636e72)

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Release build | `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors | PASS |
| Core tests, all | `dotnet test tests/SavegameBunker.Core.Tests -c Release --no-build` | 530 passed, 9 skipped, 0 failed | PASS |
| App tests | `dotnet test tests/SavegameBunker.App.Tests -c Release --no-build` | 122 passed, 6 skipped, 0 failed | PASS |
| Paths slice on V2Driver | `dotnet test tests/SavegameBunker.Acceptance -c Release --no-build --filter FullyQualifiedName~PathsContract_V2` | 81 passed, 0 failed | PASS |
| Ban guards and architecture | `--filter "FullyQualifiedName~Guards\|FullyQualifiedName~Architecture"` | 106 passed, 0 failed | PASS |
| Queue cancel invariants, repeated | `--filter FullyQualifiedName~OperationQueueTests`, run 3 times | 31 of 31 passed in each run | PASS |
| Script self-tests | `pwsh -NoProfile -File scripts/test-scripts.ps1` | 67 passed, 0 failed | PASS |
| Wiki lint | `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings | PASS |

The skips are symlink-privilege and platform skips, as before.

### Probe Execution

This phase declares no `probe-*.sh` scripts. The script self-tests and the wiki lint above are the runnable checks.

### Requirements Coverage

Every ID in the phase header appears in at least one PLAN `requirements:` field. REQUIREMENTS.md maps no further ID to Phase 2, so there are no orphans.

| Requirement | Source Plan(s) | Status | Evidence |
|-------------|----------------|--------|----------|
| ARCH-01 | 02-14 | SATISFIED | See truth 1. REQUIREMENTS.md still shows its checkbox unticked (line 30) and its traceability row "Pending" (line 169). That is bookkeeping, see below. |
| ARCH-02 | 02-02, 02-16 | SATISFIED | Core and App exist; the reference and portability tests pass |
| ARCH-03 | 02-02, 02-16 | SATISFIED | Strict props, `StrictnessTests` |
| ARCH-04 | 02-03, 02-04 | SATISFIED | Five ban lists (extended by 7888c15), the registry list in every v2 project, the OD22 single exempt file |
| ARCH-05 | 02-03, 02-04 | SATISFIED | `BanListGuardTests`, `BanExemptionTests` (now with positive controls), `ApiBanFixtureTests` |
| ARCH-06 | 02-01, 02-13, 02-15 | SATISFIED | `test.yml`; the Linux leg is green |
| ARCH-07 | 02-01, 02-07, 02-09, 02-10, 02-16 | SATISFIED | The leaf copies are present, and Known Folders are handed to Core as data. `SizeFormat` and `RelativeTimeConverter` are corrected by the WR-06/WR-07/IN-02 fixes. |
| ARCH-08 | 02-04 | SATISFIED | CLAUDE.md wording confirmed |
| CONT-01 | 02-07 | SATISFIED | `GameId` |
| CONT-02 | 02-07 | SATISFIED | `ArchiveName`, `ArchiveNameComparer` |
| CONT-03 | 02-07 | SATISFIED | `ArchiveEntryPath` (plus `ZipName`), `WindowsPathComparer` |
| CONT-04 | 02-05 | SATISFIED | `Result`, `OperationError`, `ResxCoverageTests` |
| CONT-05 | 02-05 | SATISFIED | The Time ban list (now including timed waits), `TimeProviderTests`, and the throttle runs on `TimeProvider` |
| CONT-06 | 02-05 | SATISFIED | `Cancellable`, `CancellationTests` |
| CONT-07 | 02-05 | SATISFIED | `ProgressThrottle`, `ProgressTests` |
| CONT-08 | 02-08 | SATISFIED | `IFileOperations`, the fault wrapper, the inventory |
| CONT-09 | 02-06 | SATISFIED | Two canonicalizers share one contract; the extended-length form is unit-tested |
| CONT-10 | 02-11 | SATISFIED | `EnsureBackupResult`, `Snapshot`, `Diff`, the facades |
| CONT-11 | 02-12 | SATISFIED | `OperationQueue` (cancel/Finishing race closed), `EngineServices.Create` |
| CONT-12 | 02-01, 02-13, 02-15 | SATISFIED | `V2Driver`, `Pending.Op`, the skip gate |

### Anti-Patterns Found

| File | Pattern | Severity | Impact |
|------|---------|----------|--------|
| All 28 non-planning files changed in 27d8b15..HEAD; `src/`, `build/`, `scripts/`, `.github/` and the v2 test projects | No `TBD`, `FIXME`, `XXX`, `TODO`, `HACK` or placeholder text | None | The debt-marker gate is clear |
| `src/SavegameBunker.Core/Backup/Diff.cs:78` | `throw new NotImplementedException` | Info | An intended contract stub, scheduled as BAK-09 |
| `src/SavegameBunker.Core/Paths/PathResolver.cs` | Private `Normalize`/`IsSameOrInside` beside `WindowsPathComparer` | Info | Deliberate (review WR-04 skipped). NFC folding would template an NFD folder to a different NTFS folder. The test is BHV-PATHS-021. |
| 02-REVIEW.md (19 findings) and 02-REVIEW-2.md (10 findings) | Review findings | None open | 02-REVIEW.md: 17 fixed, WR-03 skipped by owner decision (recorded in SPEC.md), WR-04 skipped as not applicable. 02-REVIEW-2.md: all 10 fixed. The disposition ledger's frontmatter still reads `open: 19`; its table records every disposition. |

### Human Verification / Deferred UAT

No must-have truth depends on these items. Each success criterion has automated evidence, so the human-verification list for the phase goal is empty and the status is `passed`. The three manual checks below are deferred UAT, recorded in `deferred_uat` in the frontmatter.

1. **MessageBoxW startup error box (OD22).**
   - Test: force `AppComposition.CreateEngine` to throw, then start the app.
   - Expected: a modal error box with a caption and text, then a clean exit.
   - Why human: a native dialog needs a desktop session.
   - Already proven: the import is pinned to System32 and sits outside the ban-exempt folders. `PInvokeInventoryTests` and `AppExemptFolderScanTests` pass.
2. **Visual check of the merged v1 styles and icons (Phase 7).**
   - Test: when the Phase 7 shell uses `Themes/Styles.xaml` and `Icons/SavegameBunkerIcons.xaml`, compare the light and dark themes against v1.
   - Why human: this is visual appearance, and nothing renders these files in Phase 2.
3. **Live UNC share open (re-review IN-03).**
   - Test: on a machine that reaches an SMB share, choose a backup root `\\server\share\...` and a bare share root `\\server\share`.
   - Expected: both canonicalize and open.
   - Why human: this machine reaches no share. `CreateFileW` returned error 67 for `\\localhost\C$`.
   - Already proven: the `\\?\UNC\...` string form is unit-tested. A failed open is `Attempt.Failed`, which refuses the path (fail closed), so the risk is usability, not safety.

### Gaps Summary

No gaps. All five success criteria hold against the code at HEAD 4636e72. The review fixes strengthened truths 2, 4 and 5 (more bans, stronger guards, a single ZIP spelling, the closed cancel/Finishing race) and regressed nothing. All 20 requirement IDs are accounted for.

Housekeeping, not a gap: in `.planning/REQUIREMENTS.md`, ARCH-01 is still `- [ ]` (line 30) and `Pending` in the traceability table (line 169), although plan 02-14 completed it. Tick it when closing the phase. In `02-REVIEW-DISPOSITION.md`, the frontmatter `open: 19` count disagrees with its table, which has no open row.

---

_Verified: 2026-12-10T15:53:09Z_
_Verifier: Claude (gsd-verifier)_

## Re-check after the code review fixes (2026-12-10)

The first verdict in this file predated the fixes for `02-REVIEW.md` (CR-01, WR-01..12, IN-01..06) and
`02-REVIEW-2.md` (WR-01..06, IN-01..04), commits 27d8b15..55c6caa. None of them touches a
success criterion's evidence. They tighten the queue's cancel rule, the path resolver's token
rule, ZIP entry spelling, the canonicalizer's long-path form, the guards' comment filter and
config scan, and they add bans. The verdict stands on a fresh full run:

| Check | Result |
|-------|--------|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| Core.Tests (Windows) | 530 passed, 9 skipped, 0 failed |
| App.Tests | 122 passed, 6 skipped, 0 failed |
| Acceptance (V2 driver) | 148 passed, 267 skipped, 0 failed |
| Acceptance.V1 | 348 passed, 25 skipped, 0 failed |
| Linux leg (Core.Tests + Acceptance) | 533 + 115 passed; skip gate 954 results, 0 failed |
| `scripts/test-scripts.ps1` | 67 of 67 |
| `scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| OperationQueueTests, 10 repeated runs | 10 of 10 green |

Added to the manual UAT list: open a backup root on a real UNC share (`\\server\share\...`), which
this machine cannot reach (re-review IN-03).

Re-run by the verifier at HEAD 4636e72 during this re-verification: the Release build (0 warnings), Core.Tests
(530/9/0), App.Tests (122/6/0), `PathsContract_V2` (81/0), Guards plus Architecture (106/0),
OperationQueueTests three more times (31/31 each), `test-scripts.ps1` (67/67) and `lint-wiki.ps1` (clean).
The counts match the table above. I did not re-run Acceptance (full), Acceptance.V1 and the Linux leg. Their
figures are the orchestrator's from the same HEAD.
