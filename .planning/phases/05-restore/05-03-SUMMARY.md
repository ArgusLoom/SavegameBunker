---
phase: 05-restore
plan: 03
subsystem: file-seam
tags: [retry-classifier, delete-tree, bounded-extraction, fault-injection, wiki]

requires:
  - phase: 05-restore
    provides: "05-01 recorded HResults of six swap failures, pinned on windows-latest"
provides:
  - PhysicalFileOperations.FolderMoveLockCodes and IsTransientFolderMoveLock, used by MoveDirectoryAsync alone (RST-12, D-03)
  - RetryOnLockAsync with a classifier parameter; every other operation keeps the two sharing codes
  - DeleteTree that removes a reparse point as a link only when ReparseRules says so (IN-04)
  - ExtractionEntry(EntryPath, DateTime? LastWriteUtc, long Length) with a per-entry length bound, flushed files and a lock-tolerant archive open (RST-03)
  - FaultPlan.RunAfter and FaultPlan.OnRead for 05-04, 05-06 and 05-10
  - wiki BHV-RESTORE-060 to 064
affects: [05-04 engine, 05-05 inspector, 05-06 cancel rows, 05-09 recovery, 05-10 drill, 05-11 UAT rows]

actuals:
  tokens: 10800
  tasks: 3
  commits: 3
plan_head_before: 2f33ba8adb39aeec46991c4e8cb30620ef79481f
plan_head_after: 4a7c937aaff5d5db8c58e77541b7efbbb85d7100

tech-stack:
  added: []
  patterns:
    - "One retry loop, one classifier per operation: the folder-move set compares HResult & 0xFFFF, every other set compares whole values"
    - "The extraction bound lives in the extractor's own read loop; the copy shared with the backup packer stays unbounded"
    - "Fault hooks on uncounted reads (OnRead) so read-only steps can be cancelled or disturbed in a test"

key-files:
  created: []
  modified:
    - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
    - src/SavegameBunker.Core/IO/ArchiveContracts.cs
    - src/SavegameBunker.Core/IO/IFileOperations.cs
    - tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs
    - tests/SavegameBunker.Core.Tests/Restore/RestoreSwapHResultProbeTests.cs
    - tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs
    - tests/SavegameBunker.Core.Tests/Faults/FaultInjectionTests.cs
    - docs/wiki/behaviors/restore-swap.md

key-decisions:
  - "FolderMoveLockCodes is {0x0005, 0x0020, 0x0021} on the low 16 bits, exactly the default; the 05-01 windows-latest values matched the spike, so no pin changed"
  - "A lasting ACL denial and a held file share 0x80070005, so a denial is retried like a held file and is reported after about 0.8 s (T-05-09, accepted)"
  - "The extractor writes at most Length + 1 bytes of an entry; the overflow byte is written, not discarded, to keep the loop one read and one write"
  - "A null LastWriteUtc reads the ZIP entry's DOS time as local wall-clock digits and converts to UTC, the inverse of ToZipTime"

patterns-established:
  - "Probe rows assert the classifier on the recorded exception (folderMoveRetried), so the retry set and the recorded values cannot drift apart"

requirements-completed: [RST-12, RST-03]

coverage:
  - id: D1
    description: "MoveDirectoryAsync retries on the low 16 bits 0x0005, 0x0020, 0x0021 with five attempts and four delays; other operations keep their set"
    requirement: "RST-12"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs#MoveDirectory_on_a_folder_with_a_held_file_waits_one_retry_delay_then_moves"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs#A_folder_hold_that_is_never_released_propagates_the_original_IOException_and_leaves_the_folder_at_its_source"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs#The_folder_move_classifier_compares_the_low_16_bits_of_the_HResult_and_nothing_else"
        status: pass
    human_judgment: false
  - id: D2
    description: "DeleteTree removes links as links, treats a non-link reparse folder as content, clears read-only, is idempotent"
    requirement: "RST-12"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs#DeleteDirectory_on_a_missing_path_succeeds_and_a_second_delete_finishes_a_half_deleted_tree"
        status: pass
      - kind: manual
        ref: "OneDrive placeholder folder and volume mount point inside a tree (plan 05-11 UAT rows)"
        status: pending
    human_judgment: true
  - id: D3
    description: "Extraction writes each entry only up to its planned length, flushes it and opens the archive shared and retried"
    requirement: "RST-03"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs#ExtractArchive_stops_a_highly_compressed_entry_at_its_planned_length"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs#ExtractArchive_reads_an_archive_that_another_process_holds_open_for_writing"
        status: pass
    human_judgment: false
  - id: D4
    description: "FaultPlan.RunAfter and FaultPlan.OnRead; a move onto an existing folder is recorded on both legs"
    requirement: "RST-12"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/Faults/FaultInjectionTests.cs#OnRead_runs_its_side_effect_once_before_the_first_matching_open_and_that_open_still_returns_the_bytes"
        status: pass
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs#MoveDirectory_onto_an_existing_non_empty_folder_fails_on_every_host_and_the_empty_case_is_recorded"
        status: pass
    human_judgment: false

duration: 25min
completed: 2026-12-15
status: complete
---

# Phase 5 Plan 03: File seam retry set, link-safe delete and bounded extraction Summary

`MoveDirectoryAsync` now retries on the HResults 05-01 recorded (low word 0x0005, 0x0020, 0x0021), `DeleteTree` no longer treats every reparse flag as a link, extraction stops each entry at its planned length and flushes it, and the fault wrapper gained `RunAfter` and `OnRead`.

## What was built

- `PhysicalFileOperations`: `RetryOnLockAsync(action, isTransient, ct)`; `FolderMoveLockCodes` and `IsTransientFolderMoveLock` (`HResult & 0xFFFF`) used by `MoveDirectoryAsync` only; `TransientLockHResults` unchanged for PublishNew, the copy-open, DeleteFile and DeleteDirectory.
- `DeleteTree`: `IsLink` asks `ReparseRules.IsDirectoryLink` / `IsFileLink`; a reparse-flagged folder that is not a link is recursed into, a reparse-flagged file that is not a link is deleted as a file. The XML doc names IN-04, the manual UAT item for a cloud placeholder and the volume mount point check (T-05-36).
- `ExtractionEntry(EntryPath, DateTime? LastWriteUtc, long Length)`; `ValidatePlan` refuses a negative length; `ExtractOneAsync` has its own bounded loop, throws `InvalidDataException` unless exactly `Length` bytes arrive and flushes before close. `CopyAsync` is unchanged. The archive is opened through `RetryOnLockAsync` with the shared-read helper.
- `FaultPlan.RunAfter(callIndex, sideEffect)` and `FaultPlan.OnRead(pathPrefix, sideEffect)` with their `FaultMode` members.
- Tests: four move-retry rows (held and released, never released, delete-file unchanged, classifier theory), two delete rows, seven extraction rows (more, bomb, fewer, negative, null time, held for writing, exclusive hold released and never released), two fault-hook rows, one move-onto-existing record; probe rows now assert the classifier per recorded value.
- Wiki: BHV-RESTORE-060 to 064 in `restore-swap.md`.

## Execution record

Task 1 (tracer): `f6288c8`. No `blocking-human` gate; `<verify>` was re-run end to end (build 0 warnings, 51 tests green, the phrase "windows-latest not reached" count 0) and execution expanded.
Task 2: `d89f087` (Core 90 of 91 with one platform skip; Linux leg 62 passed, 13 platform skips, 0 failed).
Task 3: `4a7c937` (Core 93 of 94; Linux leg 65 passed, 13 skipped, 0 failed; lint-wiki 0 errors).
Whole solution `dotnet test -c Release`: 0 failed (Core 1035 passed, App 131, Acceptance 369, V1 348).

## windows-latest confirmation (05-01 fallback)

05-01 never wrote the phrase "windows-latest not reached": its six pins ran green on windows-latest (run `49610465768`, commit `f5cce9d`), so no push or rerun was needed here and `FolderMoveLockCodes` is the default set. The new Windows-only rows of this plan ran locally only; the next push to `dev/refactoring` runs them on windows-latest.

## Parent ACL denial (T-05-09, A3)

Scenario (c) surfaced as `IOException` 0x80070005, the same as a held file. A lasting ACL denial is therefore retried like a held file (four delays of 200 ms) and is reported after about 0.8 s, later as `SaveFolderInUse` by the engine. Accepted; plan 05-11 lists it as an owner assumption with its alternative (a distinct code once windows-latest proves the overlap).

## Deviations from Plan

**1. [Interpretation] The "DeleteFileAsync on a 0x80070005 condition" row uses File.Delete on a folder**
- **Found during:** Task 1.
- **Issue:** a parent deny ACE does not stop `File.Delete` of a child that grants DELETE itself, so the first version of the row did not fail. An `IOException` with 0x5 on a file delete cannot be produced portably.
- **Fix:** the row deletes a folder through `DeleteFileAsync` (access denied, `UnauthorizedAccessException`) with zero timers, and asserts the shared set is exactly `{0x80070020, 0x80070021}`. The classifier theory covers the whole-value versus low-word difference.
- **Commit:** f6288c8

**2. [Process] Task 2 was not committed RED then GREEN**
- The plan marks Task 2 `tdd="true"`; implementation and tests were written together and committed once, so there is no RED commit and no RED evidence. The new rows were run green on both legs; the bound is also pinned by the 20 MB zeros row (11 bytes written for a planned length of 10), which would fail against the unbounded copy.
- **Commit:** d89f087

**3. [Scope note] Probe class asserts the classifier**
- The plan asks one assertion per move scenario "(a), (b), (d) transient; (e) not". Scenario (c) is asserted transient too, because its recorded value is 0x80070005 and the plan text accepts retrying it. `RecordAndPin` got an optional `folderMoveRetried` parameter; the pins did not change.
- **Commit:** f6288c8

**4. [Scope note] The half-deleted-tree row skips off Windows**
- `DeleteDirectory_on_a_missing_path_succeeds_and_a_second_delete_finishes_a_half_deleted_tree` needs a held file, so it skips with `platform: file-lock` on the Linux leg; the existing `CreateDirectory_and_the_deletes_are_idempotent` row covers the missing path there.
- **Commit:** d89f087

**5. [Scope note] BHV-RESTORE-063 pins both legs to one value**
- The plan expected the Linux empty-folder outcome might differ. The Linux leg printed `System.IO.IOException` for both targets (.NET refuses an existing target before `rename(2)`), so one assertion covers both hosts.
- **Commit:** 4a7c937

**6. [Scope note] Fault-hook rows carry no BHV trait**
- The FaultInjection tests have no behavior entries in the wiki; the two new rows follow that and add no `BHV-RESTORE-065`.

**7. [Rule 1 - Bug] DeleteTree cleared a folder's read-only flag after its children (found by CI)**
- **Found during:** CI on `b0d0c97`, test-linux job: `DeleteDirectory_removes_a_tree_with_a_read_only_subfolder_and_a_read_only_file_inside_it` threw `UnauthorizedAccessException` on `tree/sub/ro.txt`.
- **Issue:** on POSIX a folder without its write bit refuses to unlink its children, and `DeleteTree` cleared the flag only after the children were gone. The Task 2 Linux check used filters and ran in the docker leg as root, which ignores permission bits, so it missed the failure; Windows ignores a folder's read-only flag for its children.
- **Fix:** the folder's read-only flag is cleared before its children are deleted. Verified as a non-root user in the SDK container (`--user 1001`, full Core suite, 0 failed), through the unfiltered `scripts/test-linux-leg.ps1` (0 failed) and the whole solution on Windows with `-warnaserror` (0 failed).
- **Commit:** see `git log` for the `fix(05-03)` commit.

## Known Stubs

None.

## Threat Flags

None. T-05-07 (per-entry bound), T-05-08 (links removed as links), T-05-35 (flush before close) and T-05-36 (mount point check, documented plus manual UAT) are implemented; the plan adds no network, auth or package surface.

## Notes for later plans

- 05-04 and later: `ExtractionEntry` needs the real length (manifest length for v2, central-directory length for legacy); pass `null` for `LastWriteUtc` only for a legacy archive.
- 05-06: `FaultPlan.OnRead(pathPrefix, sideEffect)` compares the path as the engine passed it, ordinal ignoring case, and fires once; it takes no call index and never changes `MutatingCalls`.
- 05-11: add UAT rows for a OneDrive placeholder folder and a volume mount point inside a save folder, and the 0.8 s ACL-denial owner assumption.
- The Windows-only held-file rows of this plan have not yet run on windows-latest.

## Self-Check: PASSED
