---
phase: 02-skeleton-and-contracts
plan: 08
subsystem: file-operations-seam
tags: [file-operations, fault-injection, zip, retry, reparse-points, cont-08]

requires:
  - phase: 02-skeleton-and-contracts
    provides: "ArchiveEntryPath and WindowsPathComparer (02-07), the RS0030 exemption section for PhysicalFileOperations (02-03) and its allowlist test (02-04), FakeTimeProvider and RecordingProgress (02-05)"
provides:
  - "IFileOperations: 12 counted members plus the uncounted OpenSharedReadAsync, all async, each marked [Mutating] or [NonMutating]"
  - "ArchivePayload, ArchivePayloadEntry, PackedEntry, ExtractionPlan, ExtractionEntry and ArchivePayload.ManifestEntryName"
  - "PhysicalFileOperations: the one RS0030-exempt Core file; bounded lock retry on TimeProvider; link-safe DeleteDirectory; mechanical CreateArchive and ExtractArchive"
  - "FaultInjectingFileOperations with FaultPlan (None, FailBefore, CrashAfter, Tear, CancelAfter), a dead state, CallLog, SimulatedCrashException and FaultHarness.ForEachCallIndexAsync"
  - "02-MUTATION-INVENTORY.md: the reviewed inventory of phases 3-8, copied verbatim from the plan"
affects: [02-09, 02-10, 02-11, 02-12, phase-3, phase-4, phase-5, phase-7, phase-8]

plan_head_before: 676634fdb79f3782d07f663f92dfb3c5d2926358
plan_head_after: a73bb400ee13eb33fc148cd4564198eb2a10f94d

actuals:
  tokens: 26000
  tasks: 3
  commits: 4

tech-stack:
  added: []
  patterns:
    - "One counted call per seam member: retries and per-entry archive writes stay inside the call, so a crash index never shifts"
    - "A crashed fault wrapper throws SimulatedCrashException on every later call, reads included, so rollback code cannot reach the disk"
    - "Reflection guard ties the interface markers to the wrapper's counting"
    - "Async wrappers around synchronous BCL calls use Task.Run; the lock retry waits with Task.Delay on the injected TimeProvider"

key-files:
  created:
    - src/SavegameBunker.Core/IO/IFileOperations.cs
    - src/SavegameBunker.Core/IO/ArchiveContracts.cs
    - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
    - tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs
    - tests/SavegameBunker.Core.Tests/Faults/FaultHarness.cs
    - tests/SavegameBunker.Core.Tests/Faults/FaultInjectionTests.cs
    - tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs
    - tests/SavegameBunker.Core.Tests/IO/FileOperationsSeamTests.cs
    - tests/SavegameBunker.Core.Tests/IO/TempFolder.cs
    - .planning/phases/02-skeleton-and-contracts/02-MUTATION-INVENTORY.md
  modified: []

key-decisions:
  - "Dead calls take no index and are not logged; with parallel callers an in-flight call whose index is past the crash index counts as made after the crash and throws too"
  - "CreateArchive and ExtractArchive refuse (ArgumentException) any entry below .savegamebunker and any pair equal under WindowsPathComparer before writing anything"
  - "ExtractArchive checks the plan, the destination and every planned name in the archive before it creates the destination, so a refused plan leaves no folder"
  - "Archive entry and directory times come from the payload (directories and the manifest from ManifestLastWriteUtc), converted to local digits and clamped to 1980-01-01..2107-12-31 23:59:58; the BCL's default of the current time is always overwritten"
  - "IProgress<long> reports cumulative bytes (packed or written so far, across entries)"

patterns-established:
  - "Seam members that wrap a synchronous call: Task.Run(action, token); members with a retry: RetryOnLockAsync"

requirements-completed: [CONT-08]

coverage:
  - id: D1
    description: "IFileOperations declares every mutation of phases 3-8, async, each member marked once, OpenSharedRead the only uncounted member"
    requirement: CONT-08
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/FileOperationsSeamTests.cs (markers, 13 members, async shape, wrapper counts and forwards each mutating member once)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The fault wrapper applies FailBefore, CrashAfter, Tear and CancelAfter at call N, is dead after a crash, and the harness terminates and reports the call count"
    requirement: CONT-08
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Faults/FaultInjectionTests.cs (adjacency, empty, ordering, concurrency, dead-state rollback, all four modes)"
        status: pass
    human_judgment: false
  - id: D3
    description: "Bounded lock retry on the injected clock for sharing and lock violations only; link-safe DeleteDirectory; mechanical CreateArchive and ExtractArchive"
    requirement: CONT-08
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs on Windows (25 passed, 1 skipped: symlink without privilege) and on Linux (symlink and archive cases live; Windows lock and junction cases skip with platform: file-lock / platform: junction)"
        status: pass
    human_judgment: false
  - id: D4
    description: "The reviewed mutation inventory is recorded next to the plans"
    requirement: CONT-08
    verification:
      - kind: command
        ref: "grep -c '^| ' 02-MUTATION-INVENTORY.md prints 20 (acceptance: at least 17)"
        status: pass
    human_judgment: false

duration: ~60 min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 08: IFileOperations seam, physical implementation and fault wrapper Summary

**One async mutation seam with 12 counted members and an uncounted shared-read open, a physical implementation with a bounded lock retry on the fake-able clock, link-safe deletes and mechanical ZIP create and extract, and a call-index fault wrapper (FailBefore, CrashAfter, Tear, CancelAfter) whose dead state stops rollback from reaching the disk**

## Performance

- **Duration:** about 60 min
- **Completed:** 2026-12-10
- **Tasks:** 3 (Task 2 as RED and GREEN)
- **Files:** 10 created, none modified; 2300 insertions

## Accomplishments

- `IFileOperations` carries exactly the member list the plan names, every member `Task`/`ValueTask`, every one marked `[Mutating]` or `[NonMutating]`. The XML doc states the counting rule: one call is one index, retries and per-entry archive writes stay inside it, the file logger gets the unwrapped instance.
- `PhysicalFileOperations` is the only Core file that calls the banned mutation APIs. `DeleteDirectory` walks the tree itself, deletes a reparse point as a link (`Directory.Delete(path, false)` for a directory link on Windows, `File.Delete` on Unix), clears read-only attributes and never calls the recursive delete. `MoveDirectory`, `DeleteFile` and `DeleteDirectory` retry up to 5 attempts with a 200 ms `Task.Delay` on the `TimeProvider`, only for HResult `0x80070020` and `0x80070021`.
- `CreateArchive` hashes while packing, hands the `PackedEntry` list to `BuildManifest`, sets every entry time from the payload, and `ExtractArchive` writes only planned entries by exact ordinal name, never `.savegamebunker/`, and checks every target lies strictly inside the destination.
- The wrapper's dead state is proven: with `CrashAfter(2)` on the trivial operation the rollback `DeleteFile` throws `SimulatedCrashException`, takes no index and the staging file is still on disk. The harness reports 3 calls for that operation and 0 for an operation with no mutating call. Adjacency, ordering and 16-way concurrency cases pass repeatedly.
- `FileOperationsSeamTests` takes the member list by reflection: a new member without a marker, or one the wrapper forwards without counting, fails.

## Task Commits

1. **Task 1: tracer, interface, simple physical members, wrapper with FailBefore/CrashAfter, harness self-test** - `a6fafd2` (feat)
2. **Task 2 RED: physical directory, retry and archive behaviours** - `01bab77` (test; 21 of 26 fail on the NotSupportedException stubs)
3. **Task 2 GREEN: directory moves, link-safe deletes, archive create and extract** - `c863233` (feat; 26 of 26, 1 skipped for a missing symlink privilege)
4. **Task 3: Tear and CancelAfter, seam reflection guard, mutation inventory** - `a73bb40` (feat)

**Plan metadata:** the docs commit that carries this file.

Tracer gate (Task 1): auto mode is off, `<verify>` is automated-only, so the verify chain (solution build in Release and `FaultInjectionTests`) was re-run end to end before Task 2; tracer verified end-to-end, expanding.

## TDD Gate Compliance

Task 2 (`tdd="true"`, plan type `execute`) has a real RED commit (`01bab77`, failing on assertions through the `NotSupportedException` stubs, with the two retry constants declared so the test project compiles) followed by the GREEN commit (`c863233`). No REFACTOR commit: nothing needed restructuring.

## Decisions Made

- Calls made after a crash take no index and are not logged; `MutatingCalls` is the number of logged calls.
- Both archive members refuse manifest-area and comparer-duplicate names up front (see Deviations, additions).
- `ExtractArchive` fails closed with `InvalidDataException` when a planned name is missing or occurs twice in the archive, before the destination exists.
- Hand-off for phase 4: `CreateArchive` leaves a partial staging file on failure or cancellation; the backup engine removes it with its own counted `DeleteFile`. Progress is cumulative bytes.
- Hand-off for phase 5: the lookup is by exact ordinal name, so a crafted NFC/NFD pair fails closed; manifest membership remains the real guard (review 02-08).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] CA2000 on the returned FileStream in OpenSharedRead**
- **Found during:** Task 1 build
- **Issue:** `ValueTask.FromResult(stream)` hands over ownership in a way CA2000 cannot follow.
- **Fix:** `return new ValueTask<Stream>(stream)`, which the analyzer accepts without a suppression.
- **Files modified:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs`
- **Committed in:** `a6fafd2`

**2. [Rule 3 - Blocking] Analyzer findings in the first test drafts (CA1859, CA1031, CA1861, CA1849, xUnit1051)**
- **Found during:** Tasks 1 to 3 builds
- **Fix:** concrete wrapper type on the helper parameter, specific exception filters, a `static readonly` array, a synchronous helper for ZIP reads, test cancellation tokens. No analyzer rule was suppressed and `src/.editorconfig` is unchanged.
- **Committed in:** `a6fafd2`, `01bab77`, `a73bb40`

### Plan interpretations and additions

- **Additions beyond the plan text (Rule 2, correctness):** `CreateArchive` and `ExtractArchive` reject with `ArgumentException` a file entry that names a directory, any entry whose first segment is `.savegamebunker`, and two entries equal under `WindowsPathComparer`. Without them a payload could overwrite the manifest entry or produce an archive the restore side refuses. `ExtractArchive` also fails with `InvalidDataException` for a planned name that occurs twice in the archive.
- **Test helper `tests/SavegameBunker.Core.Tests/IO/TempFolder.cs`** is not in the plan's file list; Core.Tests cannot reference Acceptance's `TempRoot`.
- **The destination-outside-target refusal has no direct test:** a valid `ArchiveEntryPath` cannot leave the destination, so the containment check is a second line of defence behind the validator and is not reachable from the public API. The plan's hostile cases are covered at the validator (02-07) and by the manifest-area and duplicate refusals here.
- **Progress semantics:** the plan did not say whether `IProgress<long>` reports a total or an increment; it reports cumulative bytes, documented on the interface.
- **Tear on ExtractArchive** deletes the files at the 2nd, 4th, ... position in ordinal order (the plan said "every second file" without a starting side).
- **Stale ledger:** `.git/gsd-plan-head-before-02-08` was overwritten with the real pre-plan HEAD `676634f` before the first commit.
- **Linux leg for the symlink delete:** the symlink case skips on this Windows host (no privilege, reason `platform: symlink`) and runs live on the Linux leg; the junction case runs live on Windows and skips on Linux.

---

**Total deviations:** 2 auto-fixed (Rule 3) plus 6 interpretations and additions. **Impact on plan:** none to the contract shape; the member list, counting rule and 13-member count are exactly as planned, so no crash index shifts.

## Issues Encountered

None beyond the deviations. `dotnet test SavegameBunker.sln -c Release`: Acceptance 148 passed (267 skipped, pending slices), App.Tests 39 passed (6 skipped), Acceptance.V1 348 passed (25 skipped), Core.Tests 363 passed (6 skipped), 0 failures; build 0 warnings; `lint-wiki.ps1` 0 errors. Linux leg (`scripts/test-linux-leg.ps1`, Core.Tests filter for the three new classes): 56 passed, 4 skipped (Windows lock and junction cases, reasons in the vocabulary), skip gate clean.

## Known Stubs

None. No stub patterns in the created files; the earlier `NotSupportedException` placeholders of Task 1 were removed in Task 2 (`grep -c NotSupportedException` prints 0).

## Threat Flags

None. New surface is the seam the threat model covers (T-02-24 to T-02-27): the mutation APIs are used only in `PhysicalFileOperations`, the retry is bounded and code-limited, reparse points are never traversed, and extraction is plan-only with containment checks. No endpoint, auth path or schema was added.

## Next Phase Readiness

Ready for the next plan in wave order. The seam member list is now fixed: adding or removing a member shifts every crash-test index of phases 3-5, so any later need goes through a plan revision. `CONT-08` closes with this plan unless a later plan declares it. Phase 5 records the observed transient-lock HResults in RST-12 and adjusts `TransientLockHResults`.

## Self-Check: PASSED

All ten created files exist; commits a6fafd2, 01bab77, c863233 and a73bb40 are ancestors of HEAD; `plan_head_before..HEAD` counts 4 commits; `grep -c NotSupportedException` prints 0, `grep -c '^| '` on the inventory prints 20, no failed outcome in the Linux TRX.
