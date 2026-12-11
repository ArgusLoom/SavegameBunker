---
type: invariant
description: "Every failed action gives visible feedback; services return results instead of throwing and an unexpected exception is reported, never swallowed"
last_verified: 2026-12-11
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Models/OperationResult.cs#L3-L23@v1.0.2
  - src/SavegameBunker/ViewModels/MainViewModel.cs#L1802-L1829@v1.0.2
  - src/SavegameBunker/App.xaml.cs#L258-L289@v1.0.2
  - tests/SavegameBunker.Tests/ServiceContractTests.cs#L8-L26@v1.0.2
  - SPEC.md#error-handling
  - SPEC.md#3-backup
verified_by:
  - BHV-BACKUP-104
  - BHV-BACKUP-107
  - BHV-BACKUP-108
  - BHV-BACKUP-114
  - BHV-BACKUP-117
  - BHV-BACKUP-119
  - BHV-BACKUP-120
  - BHV-BACKUP-268
  - BHV-BACKUP-271
  - BHV-BACKUP-286
  - BHV-BACKUP-292
  - BHV-BACKUP-294
  - BHV-BACKUP-296
  - BHV-CATALOG-007
  - BHV-CATALOG-008
  - BHV-CATALOG-011
  - BHV-CATALOG-025
  - BHV-RESTORE-022
  - BHV-ROBUST-001
  - BHV-ROBUST-002
  - BHV-ROBUST-005
  - BHV-ROBUST-007
  - BHV-ROBUST-008
  - BHV-ROBUST-010
  - BHV-ROBUST-011
  - BHV-ROBUST-012
  - BHV-ROBUST-013
  - BHV-ROBUST-014
  - BHV-ROBUST-015
  - BHV-ROBUST-016
  - BHV-STATUS-012
  - BHV-STATUS-024
  - BHV-STATUS-028
  - BHV-STATUS-029
  - BHV-STATUS-030
  - BHV-STATUS-031
  - BHV-STATUS-035
  - BHV-STATUS-036
  - BHV-STATUS-037
  - BHV-STATUS-039
---

# No silent failure

## Promise

Every action that fails tells the user, with a message that names the path or game involved, and the app
does not crash because of it. Services never let an exception cross their boundary; they return an
outcome the caller must show.

## Why

[SPEC, error handling](../../../SPEC.md#error-handling) says all filesystem operations are guarded, errors
appear as a message or the status line, the app must never crash, and "every failed action must give
visible feedback". For a backup tool a failure nobody sees is the worst case: the user believes a copy
exists. This is the same reason a backup is only reported as a success after the archive was reopened and
checked ([SPEC section 3](../../../SPEC.md#3-backup)).

## Failure modes it guards against

- A backup or restore that fails inside a background task and shows nothing.
- An exception escaping a service into a command handler and surfacing as a crash, or as an unhandled
  task fault nobody observes.
- A bulk run closing with "backed up all N games" while one game was only partly captured: the warning
  must reach the closing message (see [partial-archive-is-named](partial-archive-is-named.md)).
- A cancel, a decline and a failure looking alike, so that a declined confirmation raises an error dialog.

## v1 behaviour

- `OperationResult` carries `Success`, `Message`, `Cancelled` and `HasWarning`, with `Ok`, `OkWithWarning`,
  `Fail` and `Cancel` constructors (`src/SavegameBunker/Models/OperationResult.cs#L3-L23@v1.0.2`). Its own remarks tie it to
  "no silent failures per SPEC".
- `MainViewModel.Report` always sets the status message, then routes a success to an info message and a
  failure to a blocking error dialog; a cancellation shows only the status line
  (`src/SavegameBunker/ViewModels/MainViewModel.cs#L1802-L1829@v1.0.2`).
- `App` marks a dispatcher exception handled first and reports it, and observes an unobserved task
  exception first and reports it on the UI thread, so neither ends the process or goes unseen
  (`src/SavegameBunker/App.xaml.cs#L258-L289@v1.0.2`).
- `ServiceContractTests` enumerates the public service surface by reflection and calls each method with
  hostile input; each must return its declared failure shape (`tests/SavegameBunker.Tests/ServiceContractTests.cs#L8-L26@v1.0.2`).
  The only exemption is an unknown string key, a programmer error that must fail loudly.
- SPEC also requires every filesystem operation to run off the UI thread with a visible busy state; that
  mechanic is described on the threading concept page once it exists.

## v2 change

The promise is carried into the rebuild as a requirement and the contract test is ported as an acceptance
test. Phase 4 shows it in the backup engine: services return typed results with error codes and never sentences
(a write failure is a result, BHV-BACKUP-268; a damaged archive is an outcome, BHV-BACKUP-271), unreadable is never
"nothing to protect" (BHV-BACKUP-286), an archive that fails verification is deleted and never published
(BHV-BACKUP-292), a crash, an I/O error or a cancel at any counted call leaves no unverified archive
(BHV-BACKUP-294), and an unusable backup root is a result that names it (BHV-BACKUP-296).
