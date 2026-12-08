---
type: pitfall
description: "Why Progress<T> reports and row writes from background work arrive late or on the wrong thread without a UI synchronization context, and how tests and view models cope"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L45-L56@v1.0.2
  - src/SavegameBunker/ViewModels/StatusSweepCoordinator.cs#L11-L27@v1.0.2
  - src/SavegameBunker/ViewModels/StatusSweepCoordinator.cs#L86-L107@v1.0.2
  - tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L96-L110@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L1172-L1190@v1.0.2
  - tests/SavegameBunker.Tests/MainViewModelTestBase.cs#L50-L66@v1.0.2
  - tests/SavegameBunker.Tests/StatusSweepCoordinatorTests.cs#L63-L90@v1.0.2
  - d742409
verified_by:
  - BHV-UI-019
  - BHV-UI-020
  - BHV-UI-026
---

# Progress on the thread pool

## Trap

Assuming that a progress report, or the write that applies a background result to a row, lands on the UI thread and before the operation's own completion.

## Symptom

- In a test host there is no `SynchronizationContext`, so `Progress<T>` posts each report to the thread pool; a snapshot assertion right after a command settles sees the old value, and the test passes or fails by timing (`tests/SavegameBunker.Tests/MainViewModelBusyTests.cs#L96-L110@v1.0.2`).
- Applying a scan result to a row from a worker thread threw "The calling thread cannot access this object because a different thread owns it" on a plain Refresh, because the row's change notifications reach WPF-bound objects (`src/SavegameBunker/ViewModels/StatusSweepCoordinator.cs#L86-L107@v1.0.2`).
- One loop write that skipped the UI-thread hop (`d742409`) was the only one of its kind in the loop and a race in waiting.
- A `CollectionView` over rows changed from a pool thread crashes the process unless collection synchronization is enabled (`src/SavegameBunker/ViewModels/MainViewModel.cs#L45-L56@v1.0.2`).

## Why it happens

`Progress<T>` captures the `SynchronizationContext` current at its construction. With none, it uses the pool, and reports are unordered with respect to the awaiting code. A coordinator that scans off the UI thread may only schedule its result onto the UI thread; whether the callback has run when the coordinator returns is not guaranteed.

## What works

- Do the scan off the UI thread and apply every row write through one UI-thread callback, with the "is this result still current" token check made inside that callback, not before it (`src/SavegameBunker/ViewModels/StatusSweepCoordinator.cs#L11-L27@v1.0.2`).
- In tests that assert on `Progress<T>` effects, wait for the settled state (`WaitForAsync(() => state is final)`), never snapshot after the command returns; for service tests use a synchronous `IProgress<T>` that records on the calling thread (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L1172-L1190@v1.0.2`).
- Keep a view-model test free of `await` between creating a WPF `ICollectionView` and reading it, since the view is bound to its creating thread (`tests/SavegameBunker.Tests/MainViewModelTestBase.cs#L50-L66@v1.0.2`).

## Rebuild checklist

- [ ] Every property write that raises a change notification for a bound object goes through the one UI-thread hop; a test with a recording hop asserts the count of hops for a bulk run.
- [ ] Tests assert settled state with a wait, and service tests use a synchronous progress sink.

## Distilled from

- [UI behaviour of the main window](../behaviors/ui-main-window.md) (BHV-UI-019, BHV-UI-020, BHV-UI-026)
- Commit `d742409`
