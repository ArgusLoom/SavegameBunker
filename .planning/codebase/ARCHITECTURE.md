---
last_mapped_commit: a901839af973db327fd11d7a880b048a02631b8a
last_mapped_at: 2026-12-21
---
# Architecture

**Analysis Date:** 2026-12-21. This page describes v2 (`src/`). The binding summary is `CLAUDE.md`
("Architecture (v2, `src/`)"); v1 is described in `legacy/CLAUDE.md`.

## Overview

```text
App (WPF, net10.0-windows)
  Views ──bind──> ShellViewModel ──> ShellStartup, ShellActions, one class per flow
                     │   CommandGate (every command)   QueueBridge (queue state to rows, band, gate)
                     └─> IShellEngine (ShellEngine) ─────────────┐
Core (net10.0)                                                   v
  EngineServices.Create(...) ─> OperationQueue · CatalogService/Session · LayoutChecker
                                BackupEngine · StatusEngine · ArchiveStore · ArchiveRelocator
                                RestoreEngine · RestoreRecovery · JournalStore · KnownGamesScanner
                                SettingsStore · FileLog
                     all disk writes ─> IFileOperations ─> PhysicalFileOperations
```

## Boundaries

- **Core knows no Windows or WPF API.** Machine values (known folders, local data root, exe folder) come
  in as data through `AppLocations` and `KnownFolderValues`; `IPathCanonicalizer` has a Windows
  implementation in App and a portable one in Core. Architecture tests in
  `tests/SavegameBunker.Core.Tests/Architecture/` check the references, the shipped packages and the strictness.
- **Ban lists, compile time.** `build/BannedSymbols.*.txt`: disk mutations outside `PhysicalFileOperations`,
  wall-clock reads (use `TimeProvider`), the registry, `Process` and environment reads in Core, `MessageBox`
  outside `StartupErrorBox`.
- **No sentences in Core.** Engines return typed results and `ErrorCode`s with parameters; `Messages.cs`
  and `Strings.resx` turn them into words.

## State: the operation queue

`OperationQueue` runs one operation at a time; its `Current` state is what the window shows and what
`CommandGate` enables. A user operation that arrives during the background `StatusSweep` pre-empts it,
and the sweep starts again afterwards. A busy queue refuses (`StartResult.Busy()`), it never queues.
`Drained` completes when the queue is idle and the observer has heard everything; `UserWorkEnded`
completes when no user operation runs or waits, without waiting for a re-run sweep. Phases (`QueuePhase`):
`Idle`, `Running`, `AwaitingConfirmation` (a question is open), `Finishing` (past the point of no return, cancel is
recorded but not signalled).

## Main flows

- **Start** (`ShellStartup`, `StartupFlow`): read the catalog off the UI thread, show rows as Checking,
  recovery of interrupted restores, damaged-list report, start the sweep, scan for leftover folders beside
  it, then the reminder. A step that throws is reported and the next one still runs.
- **Backup** (`BackupActions`, `BackupEngine.EnsureBackupAsync`): overlap check, walk, reuse the newest
  archive only when its content is proven equal (SHA-256 and a full re-read), else write to a hidden
  staging file, verify, publish under a name that never replaces another. Then the same operation checks
  the game's status again.
- **Restore** (`RestoreActions`, `RestoreEngine`): the order in `CLAUDE.md` is load-bearing and pinned by
  call-log tests: ask, safety copy, write-once journal, extract to a staging sibling, verify, move the live
  folder aside, move the new one in, delete the aside folder only when the safety copy provably holds it.
  A failure in the swap is decided by `RestoreRecoveryTable`, the same table recovery uses at the next start.
- **Catalog change** (`CatalogChanges`): one queued `CatalogWrite` through `CatalogSession`, which refuses
  an outside change, damaged entries, a read-only file and an overlap, and never writes a malformed file.
- **Backup folder change** (`RootChangeFlow`): compare in a queued operation, offer a copy, copy with
  `ArchiveRelocator` (verify and hash-compare each archive, never overwrite), then switch through the writer.
- **Close** (`CloseFlow`, `CloseCoordinator`): one pure decision per queue kind and phase; the wait after
  "Cancel and close" is bounded to ten seconds except in the final step.

## Threading

Engine work runs on the thread pool inside queue operations. View models post to the UI thread through
`IUiDispatcher`; tests use `ManualDispatcher`. Progress uses synchronous sinks, not `Progress<T>`, so reports
arrive in order. Every task nobody awaits goes through `ObserveAsync`, so a failure becomes the
unexpected-error dialog and the log line instead of vanishing.

---

*Architecture analysis: 2026-12-21*
