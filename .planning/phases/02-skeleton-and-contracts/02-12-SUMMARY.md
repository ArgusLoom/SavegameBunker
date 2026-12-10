---
phase: 02-skeleton-and-contracts
plan: 12
subsystem: core-operations
tags: [operation-queue, observer, engine-services, composition, concurrency]

requires:
  - phase: 02-skeleton-and-contracts
    provides: "OperationId, OperationProgress (02-05); IPathCanonicalizer, PortablePathCanonicalizer, WindowsPathCanonicalizer (02-06); IFileOperations, PhysicalFileOperations, FaultInjectingFileOperations (02-08); GameOutcome, GameId, IRestoreEngine (02-11); AppComposition, KnownFolders (02-16)"
provides:
  - "OperationQueue: single slot, Busy rejection, cooperative sweep pre-emption, one-time AttachObserver, Current, TryStart, CancelCurrent, Drained"
  - "OperationState (Version, Id, Kind, Phase, CurrentGame, CancelRequested, StartedAtUtc), OperationKind, QueuePhase, OperationRequest, StartResult, IOperationObserver (StateChanged, GameCompleted, OperationFaulted)"
  - "OperationContext: SetCurrentGame, AwaitConfirmationAsync, EnterFinishing, ReportGameCompleted"
  - "EngineServices.Create(KnownFolderValues, AppLocations, IFileOperations, IPathCanonicalizer, TimeProvider) as the one wiring function, with Paths and Queue public and Locations, FileOperations, Canonicalizer, Clock internal"
  - "AppLocations record; AppComposition.CreateEngine() and V2Driver on the final signature"
  - "Composition guards: one public Create, source scan of who builds the engine and PhysicalFileOperations"
affects: [02-13, phase-3, phase-4, phase-5, phase-7]

plan_head_before: 1b38de81cf0eec74fe158af5c446ced89f756348
plan_head_after: dee4ee122c1bd106ebed450b762daba34ac681c3

actuals:
  tokens: 21000
  tasks: 3
  commits: 4

tech-stack:
  added: []
  patterns:
    - "Observer delivery through an outbox: state changes get their Version under one lock, one deliverer at a time drains the outbox outside the lock, a call from inside the observer only appends"
    - "A pre-empted background operation is held in two fields (pending user request, sweep to re-run), never a list; the successor starts inside the same lock hold that ends the predecessor, so the queue never shows Idle in between"
    - "Drained completes only when the queue is idle AND the outbox is empty, so an awaiting caller has heard every notification"
    - "A context handed to an operation body acts only while its operation is the running one, so a body that outlives its operation cannot change a later operation's state"

key-files:
  created:
    - src/SavegameBunker.Core/Operations/OperationContracts.cs
    - src/SavegameBunker.Core/Operations/OperationQueue.cs
    - tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs
    - tests/SavegameBunker.Core.Tests/Operations/EngineServicesTests.cs
    - tests/SavegameBunker.Core.Tests/Operations/RecordingObserver.cs
    - tests/SavegameBunker.Core.Tests/TestEngine.cs
    - tests/SavegameBunker.Core.Tests/Architecture/CompositionTests.cs
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
    - src/SavegameBunker.Core/SavegameBunker.Core.csproj
    - src/SavegameBunker.App/Infrastructure/AppComposition.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.cs
    - tests/SavegameBunker.App.Tests/AppCompositionTests.cs
    - tests/SavegameBunker.App.Tests/MessagesTests.cs
    - tests/SavegameBunker.Core.Tests/KnownGames/KnownGamesCatalogTests.cs

key-decisions:
  - "An exception an observer throws is swallowed by the queue (documented on IOperationObserver); the recording test observer records contract breaches in a list instead of throwing, so tests still see them"
  - "Drained completes after the final Idle state has been delivered, not when the queue merely becomes idle, so awaiting it means the observer has heard everything"
  - "The queue's initial Idle state (Version 0) is not delivered; the observer first hears Running with Version 1"
  - "The pre-empted sweep is re-run after the user operation even if the user cancelled the sweep explicitly before, because the sweep never finished"
  - "A cancel requested during a pre-emption is shown as CancelRequested on the still-running sweep; the user operation then starts with a fresh state"

requirements-completed: [CONT-11]

coverage:
  - id: D1
    description: "EngineServices.Create(KnownFolderValues, AppLocations, IFileOperations, IPathCanonicalizer, TimeProvider) is the one public way to build the engine; App, V2Driver and Core tests all call it, and a source scan fails on any other host"
    requirement: CONT-11
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Architecture/CompositionTests.cs (4 tests); tests/SavegameBunker.Core.Tests/Operations/EngineServicesTests.cs (3 tests); dotnet test tests/SavegameBunker.Acceptance --filter PathsContract_V2: 81 passed"
        status: pass
    human_judgment: false
  - id: D2
    description: "App composes the Windows canonicalizer, PhysicalFileOperations, TimeProvider.System and its own locations"
    requirement: CONT-11
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/AppCompositionTests.cs (2 tests)"
        status: pass
    human_judgment: false
  - id: D3
    description: "OperationQueue runs at most one operation: a user operation while another runs, a sweep while anything runs, and the same request again all get Busy; 32 racing TryStart calls start exactly one"
    requirement: CONT-11
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs (27 tests; 25 consecutive runs without a failure); Linux leg: 30 passed, 0 failed in TestResults/02-12-linux"
        status: pass
    human_judgment: false
  - id: D4
    description: "A user operation during a sweep cancels it cooperatively, starts after the sweep body returned and the sweep runs again after it; Drained stays pending until the sweep has run again"
    requirement: CONT-11
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Operations/OperationQueueTests.cs::A_user_operation_during_a_sweep_cancels_it_waits_for_its_body_and_the_sweep_runs_again_afterwards"
        status: pass
    human_judgment: false
  - id: D5
    description: "Observer delivery is serialised, in strictly increasing Version order, and never under the queue lock; an observer that reads Current, cancels or calls TryStart from inside StateChanged neither deadlocks nor is re-entered"
    requirement: CONT-11
    verification:
      - kind: unit
        ref: "OperationQueueTests::Observer_calling_back_into_the_queue_is_not_reentered, ::Observer_is_called_without_the_queue_lock_held, ::Concurrent_state_changes_reach_the_observer_in_Version_order_and_never_overlap"
        status: pass
    human_judgment: false
  - id: D6
    description: "A bulk run is one operation: SetCurrentGame, AwaitConfirmationAsync (AwaitingConfirmation while pending), EnterFinishing (stays Finishing under a later cancel) and ReportGameCompleted drive the state and the per-game notification; a body fault reaches OperationFaulted and returns the queue to Idle"
    requirement: CONT-11
    verification:
      - kind: unit
        ref: "OperationQueueTests::AwaitConfirmationAsync_*, ::EnterFinishing_*, ::SetCurrentGame_*, ::ReportGameCompleted_*, ::A_body_that_throws_is_reported_as_faulted_and_the_queue_is_idle_and_usable_again"
        status: pass
    human_judgment: false
  - id: D7
    description: "The single-slot design (Busy instead of a FIFO, a dropped Busy sweep, an outbox that lets TryStart return before the observer has seen the state) is the right contract for the phase 7 UI"
    verification: []
    human_judgment: true
    rationale: "No test can say whether the pre-emption and delivery trade-offs suit the UI; this plan carries the ROADMAP's queue-contract review scope and the owner's review decides."

duration: 13min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 12: Operation queue and final composition Summary

**A single-slot OperationQueue with cooperative sweep pre-emption and an observer that is serialised, versioned and never called under the lock, plus the final five-parameter EngineServices.Create used by App, V2Driver and Core tests and pinned by composition guards.**

## Performance

- **Duration:** about 13 min (start 10:41 UTC, end 10:54 UTC, 2026-12-10)
- **Tasks:** 3 (tracer, TDD task, guard task)
- **Files:** 15 changed in the four task commits (7 created, 8 modified)

## Accomplishments

- `OperationQueue` takes every state change under one private lock, which gives it its Version and appends it to an outbox. A thread that finds no delivery running drains the outbox outside the lock; a thread that finds one, including a call from inside the observer, only appends. The observer is therefore never entered twice and never called under the lock (T-02-35, T-02-40).
- A user operation during a `StatusSweep` is accepted: the sweep token is cancelled, the user body starts only after the sweep body has returned, and the sweep request runs again when the user operation ends. The state goes Running(sweep), Running(sweep, CancelRequested), Running(user), Running(sweep), Idle, with no Idle in between. Pending user request and sweep request are two fields, not a list (T-02-34).
- `OperationContext` drives bulk runs: `SetCurrentGame`, `AwaitConfirmationAsync<T>` (phase AwaitingConfirmation while the callback is pending, back to Running even if it throws), `EnterFinishing` (a later cancel is recorded and the phase stays Finishing) and `ReportGameCompleted`. A context whose operation has ended is inert.
- A body exception reaches `IOperationObserver.OperationFaulted`, then the queue is Idle and usable; a cancellation the user asked for ends quietly; `TryStart` never throws for a body's failure.
- `EngineServices.Create(KnownFolderValues, AppLocations, IFileOperations, IPathCanonicalizer, TimeProvider)` replaces the one-argument overload. `AppLocations` is new. `AppComposition.CreateEngine()` passes `AppContext.BaseDirectory`, `%LOCALAPPDATA%\SavegameBunker`, `PhysicalFileOperations(TimeProvider.System)`, `WindowsPathCanonicalizer` and `TimeProvider.System`; `V2Driver` passes mapped synthetic folders, temp locations, `PhysicalFileOperations`, `PortablePathCanonicalizer` and the system clock.
- Every `EngineServices.Create(` call site found by `git grep` was moved: `AppComposition`, `V2Driver`, `KnownGamesCatalogTests` (through the new `TestEngine` helper) and App.Tests `MessagesTests` (through `AppComposition.CreateEngine()`, so App.Tests keeps no private factory; review 02-12 MEDIUM).
- `CompositionTests` pins no public constructor, exactly one public static `Create` with the five parameters, and a source scan (comments ignored, `tests/fixtures` excluded) of who calls `EngineServices.Create(` and `new PhysicalFileOperations(`, with positive controls so the scan cannot pass by matching nothing. `AppCompositionTests` pins the Windows implementations.
- Verification: full solution build 0 warnings, 0 errors; Core.Tests 472 passed (9 skipped, pre-existing platform skips), App.Tests 111 passed, Acceptance 148 passed; Linux leg (Docker) 30 passed, 0 failed; `lint-wiki.ps1` 0 errors, 0 warnings.

## Task Commits

1. **Task 1: final EngineServices.Create and a single-slot queue (tracer)** - `0e09f29` (feat)
2. **Task 2 RED: queue semantics cases** - `b1c96a8` (test; 1 of 20 failed, the sweep pre-emption case, because the other cases were already covered by the tracer's queue)
3. **Task 2 GREEN: sweep pre-emption and OperationContext members** - `271b316` (feat)
4. **Task 3: composition guards** - `dee4ee1` (test)

Tracer gate (Task 1): auto mode is off and `<verify>` is automated-only, so the build, the `EngineServicesTests` run and the `PathsContract_V2` slice (81 passed) were re-run end to end before Task 2; tracer verified end-to-end, expanding.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Core needed to expose its internals to App.Tests**
- **Found during:** Task 3
- **Issue:** `AppCompositionTests` asserts the internal `Canonicalizer`, `FileOperations`, `Clock` and `Locations` of the engine, but Core's `InternalsVisibleTo` named only Core.Tests; `SavegameBunker.Core.csproj` is not in `files_modified`.
- **Fix:** one `InternalsVisibleTo Include="SavegameBunker.App.Tests"` line with a comment; no test pinned the old list.
- **Files modified:** `src/SavegameBunker.Core/SavegameBunker.Core.csproj`
- **Committed in:** `dee4ee1`

**2. [Rule 1 - Bug] `Drained` could complete before the observer had heard the final Idle**
- **Found during:** Task 1 (writing `EngineServicesTests`)
- **Issue:** Completing `Drained` in the same lock hold that publishes Idle let a test (and phase 7's shutdown) await it and then read an observer that had not yet been told, a race that only a sleep or an extra wait would hide.
- **Fix:** `Drained` completes where delivery finds the outbox empty while no operation is running, so awaiting it means every notification was delivered. Documented on the property.
- **Files modified:** `src/SavegameBunker.Core/Operations/OperationQueue.cs`
- **Committed in:** `0e09f29`

**3. [Rule 3 - Blocking] CA2000 on the per-operation cancellation source**
- **Found during:** Task 1 build
- **Issue:** A `CancellationTokenSource` stored on the running slot was reported as undisposed.
- **Fix:** `Slot` owns the source and is `IDisposable`; `Cancel` and `Dispose` exclude each other under a private lock, so a `CancelCurrent` that races the end of an operation never meets a disposed source. One CA2000 `SuppressMessage` with justification sits on `RunAsync`, whose slot is disposed by `Complete`. The plan's "linked cancellation source" is a plain per-operation source: there is nothing to link it to.
- **Files modified:** `src/SavegameBunker.Core/Operations/OperationQueue.cs`
- **Committed in:** `0e09f29`

### Plan wording interpreted

**4. Observer Versions in `EngineServicesTests`:** the plan expects "Idle, Running, Idle with Versions 1, 2, 3 (or the queue's documented start value)". The queue's initial Idle state has Version 0 and is read through `Current`, never delivered, so the observer sees Running (1) and Idle (2); the test asserts that and the documented start value is on `OperationState.Version`.

**5. RED commit scope:** the red commit holds the cases that compile against the tracer's API. Only the sweep pre-emption case failed; the `OperationContext` cases were added with the green commit because their members did not exist yet and a red commit that does not build would break the tree.

**6. `AppCompositionTests` asserts equality** of `LocalDataRoot` with `Path.Combine(LocalApplicationData, "SavegameBunker")`, stricter than the plan's "ends with".

**7. Extra files:** `TestEngine.cs` (the shared Core.Tests helper the plan asks for) and `RecordingObserver.cs` (the recording observer both queue test files use) are new files not named in `files_modified`; `KnownGamesCatalogTests.cs` was a third `Create` call site found by the sweep.

**Total deviations:** 3 auto-fixed (1 bug, 2 blocking), 4 plan-wording notes. **Impact:** none on the contract; Drained is slightly stronger than specified.

## Issues Encountered

None. The sweep pre-emption design question (re-run a sweep the user had cancelled explicitly before the pre-emption) was decided in favour of re-running; see key-decisions.

## Known Stubs

None.

## Threat Flags

None. T-02-34, T-02-35 and T-02-40 are mitigated and covered by the tests named above; no new network, auth or file surface.

## Next Phase Readiness

Ready for 02-13 (CONT-12). Phase 7 attaches its queue bridge with `Queue.AttachObserver` before the first operation, reads `Current` or waits for the next Version after `TryStart` (Started does not mean the observer has seen Running), and re-issues a sweep that got Busy; a restore body must route its confirmation through `OperationContext.AwaitConfirmationAsync`. CONT-11 closes with this plan: no later plan declares it.

## Self-Check: PASSED

- Created files exist: OperationContracts.cs, OperationQueue.cs, OperationQueueTests.cs, EngineServicesTests.cs, RecordingObserver.cs, TestEngine.cs, CompositionTests.cs (checked on disk).
- Commits `0e09f29`, `b1c96a8`, `271b316`, `dee4ee1` are ancestors of HEAD.
- Acceptance greps: `EngineServices.Create(` count check prints 0, `IPathCanonicalizer canonicalizer` prints 1, `TaskCompletionSource` 34, the two observer test names 2, `outcome="Failed"` in the Linux TRX 0, `WindowsPathCanonicalizer` in AppCompositionTests 1, `PhysicalFileOperations` in CompositionTests 4.
