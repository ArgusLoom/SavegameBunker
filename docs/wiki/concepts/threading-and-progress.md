---
type: concept
description: "How v1 keeps filesystem work off the UI thread: Task.Run around synchronous services, AsyncRelayCommand, Progress<T> built on the UI thread, dialogs marshalled by DialogService, and what a test host without a SynchronizationContext changes"
last_verified: 2026-12-11
status: stable
applies_to: both
sources:
  - CLAUDE.md#L66-L70@v1.0.2
  - CLAUDE.md#L127-L144@v1.0.2
  - src/SavegameBunker/ViewModels/GameActions.cs#L40-L55@v1.0.2
  - src/SavegameBunker/ViewModels/GameActions.cs#L168-L180@v1.0.2
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L45-L56@v1.0.2
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L176-L195@v1.0.2
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L1569-L1590@v1.0.2
  - src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs#L8-L30@v1.0.2
  - src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs#L100-L150@v1.0.2
  - src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs#L168-L180@v1.0.2
  - src/SavegameBunker/Services/DialogService.cs#L44-L66@v1.0.2
  - src/SavegameBunker/Services/DialogService.cs#L118-L144@v1.0.2
  - src/SavegameBunker/Services/DialogService.cs#L325-L326@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L808-L814@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L52-L66@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L72-L76@v1.0.2
  - .planning/MILESTONE-CONTEXT.md
---

# Threading and progress

v1's services are synchronous and never touch WPF; the view models decide which thread a call runs on. This
page is the map of that arrangement: who owns which thread, how progress gets back to the window, and why a
test host behaves differently from the running app. The traps that come out of it are separate pitfall pages,
linked where they apply.

## The rule

Work that touches the filesystem runs off the UI thread. The project states it in `CLAUDE.md` (the Threading
section) and the code follows it:

- **`Task.Run` around a synchronous service.** `BackupService.Backup`, `RestoreService.Restore`, the status
  scan, listing and the size figure have no asynchronous form. `ZipFile.CreateFromDirectory` has no async overload,
  and an `async` signature over work with no asynchrony in it would be a fake, so the view-model layer wraps each
  call in `Task.Run` (`src/SavegameBunker/ViewModels/GameActions.cs#L40-L55@v1.0.2`, `#L168-L180@v1.0.2`). The
  catalog load does the same inside `GameCatalog.LoadAsync` (`src/SavegameBunker/Services/GameCatalog.cs#L72-L76@v1.0.2`).
- **`AsyncRelayCommand` for commands.** CommunityToolkit.Mvvm's command tracks its own in-flight state
  (`IsRunning`) and raises `CanExecuteChanged` itself, so a busy guard bound to it really disables the button.
  `MainViewModel` re-queries its operation gates when one of the catalog commands starts or stops
  (`src/SavegameBunker/ViewModels/MainViewModel.cs#L176-L195@v1.0.2`; see
  [UI busy gating](../pitfalls/ui-busy-gating.md)).
- **Handlers do not throw.** An exception that escapes a command's task surfaces on the UI thread, so services
  return `OperationResult` and the view model reports it, as the error contract in `CLAUDE.md` says. That is why
  every service catches at its boundary (the "never throws across its boundary" remarks in `BackupService`,
  `DirectoryWalk` and `SaveStatusScanner`).

## Progress

Services take an optional `IProgress<long>` (bytes archived) or `IProgress<int>` (restore step) and report from the
worker thread.

- **Backup reports bytes.** Reports arrive at most once per 1 MiB inside a file and once more at every file
  boundary, so a save held in one large file still moves the bar and the final report equals the size figure
  (`src/SavegameBunker/Services/BackupService.cs#L808-L814@v1.0.2`; BHV-BACKUP-110 and BHV-BACKUP-111 in
  [Backup size and progress](../behaviors/backup-size-and-progress.md)). The throttle exists to keep the number of
  dispatcher posts down, not to smooth the display.
- **Restore reports three steps.** The step number is reported from inside `Restore`, immediately before the safety
  backup, the extraction and the swap, because the boundary between extraction and swap is not observable from
  outside the method (`src/SavegameBunker/Services/RestoreService.cs#L52-L66@v1.0.2`).
- **`Progress<T>` is built on the UI thread.** `Progress<T>` captures the `SynchronizationContext` current when it
  is constructed, so the row-level reporters are created on the UI thread and handed to the worker; their callbacks
  then run on the dispatcher, in the order reported (`src/SavegameBunker/ViewModels/MainViewModel.cs#L1569-L1590@v1.0.2`).
  `BulkBackupCoordinator` never builds one itself for that reason, and writes its own row state through an
  `onUi` callback (`src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs#L8-L30@v1.0.2`).

## Dialogs from a worker thread

View models never show a dialog; they call `IDialogService`, and `DialogService` is the one place that marshals
onto the UI thread (`src/SavegameBunker/Services/DialogService.cs#L325-L326@v1.0.2`).

- `Info` and `Error` are fire-and-forget: they run inline on the UI thread and are posted with `InvokeAsync` from
  any other (`#L44-L66`). See [Dialog thread marshalling](../pitfalls/ui-dialog-thread-marshalling.md).
- `Confirm` blocks its caller until the user answers, so it must be called from a worker thread. The dialog is
  started with `InvokeAsync` and the unwrapped task is awaited synchronously on the calling thread. Blocking the UI
  thread itself would deadlock, because the dialog needs that thread's message pump. If it is ever called on the UI
  thread it reports an internal error and returns "declined" instead of freezing the window
  (`src/SavegameBunker/Services/DialogService.cs#L118-L144@v1.0.2`).
- **The restore loop is the consequence.** A bulk backup is one `Task.Run` around the whole loop. A bulk restore is
  not: it runs sequentially on the caller's own context and calls `GameActions.RestoreAsync` per game, which runs
  that game's restore, its `Confirm` included, under its own `Task.Run`. One `Task.Run` around the whole loop is
  deliberately avoided; the code's stated reason is that the confirmation is a blocking wait for a dialog whose
  pump lives on the UI thread (`src/SavegameBunker/ViewModels/BulkBackupCoordinator.cs#L100-L150@v1.0.2`,
  `#L168-L180@v1.0.2`).

## A host without a SynchronizationContext

The running app has a WPF dispatcher context. The xUnit test host has none, so:

- `Progress<T>` reports land on the thread pool and can arrive after the command has finished; a test asserts the
  settled state with a wait, never a snapshot taken right after the command (`CLAUDE.md`;
  [Progress on the thread pool](../pitfalls/ui-progress-on-the-thread-pool.md)).
- A command's post-`await` mutation can run on a pool thread, which an unsynchronised `CollectionView` over the row
  list answers by crashing the process, so `MainViewModel` enables collection synchronisation with a lock object
  (`src/SavegameBunker/ViewModels/MainViewModel.cs#L45-L56@v1.0.2`).

The acceptance suite is outside this problem. It drives the engine through `IEngineDriver` slices, which return
results, and sees none of the view-model machinery above.

## Progress in v2: the throttle and its byte step

Decision D-P1 (plan 04-06, reversible; the owner may change the numbers). v2 reports `OperationProgress` through
`ProgressThrottle`, one per operation. A throttle that forwards at most once per interval drops nearly every report of
a fast pack, so a bar would jump from empty to done. A producer may therefore pass `stepsPerPhase`: a report is also
forwarded when `BytesDone` advanced by one step of `BytesTotal` since the last forwarded report, which bounds a phase to
about that many reports whatever the file count. The end of a phase is stated by the producer with `ReportPhaseEnd`
and is never inferred from `BytesDone == BytesTotal`, which can hold mid-phase. `BackupEngine` uses 100 ms and 16 steps.
Zero steps is the old behaviour, so the earlier throttle rows are unchanged (BHV-BACKUP-298, BHV-BACKUP-299 on
[Backup engine](../behaviors/backup-engine.md)). The alternative, an unthrottled side channel for byte counts, was
rejected because it would bypass the producer-side throttle (CONT-07).

## What v2 does differently

Only the decisions recorded in `.planning/MILESTONE-CONTEXT.md` apply, and the code does not exist yet, so none of
this is a requirement on v2's internals. The milestone fixes services that return typed outcomes instead of prose
(B2), a `TimeProvider` for every clock read and debounce (B4), and a `CancellationToken` through every service
(D4). A rebuild that follows them removes the reasons for the `Task.Run` wrappers' shape and for the late-report
tests; what stays is the user-visible rule that the window never blocks on filesystem work and that a confirmation
waits for an answer without freezing it.
