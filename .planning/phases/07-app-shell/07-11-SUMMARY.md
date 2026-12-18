---
phase: 07-app-shell
plan: 11
subsystem: ui
tags: [wpf, backup-folder, relocation, copy, dialogs, notices, command-gate]
status: complete

requires:
  - phase: 07-app-shell
    provides: 07-10 band buttons and Choose backup folder command, 07-03 queue bridge and command gate, 07-09 CloseFlow with CloseFacts
  - phase: 04-relocation
    provides: Relocator (CompareRootsAsync, RelocateAsync), used as is, no Core change
provides:
  - one notice per blocked game in the detail pane (overlap, path error, cannot check) with Change save folder, Check again and a link to Choose another backup folder
  - the Change save folder dialog (current folder and problem, new folder field with a live check, Use this folder) and the one write that stores it
  - changing the backup folder of a list that has one: compare as a queued Relocation operation, the copy offer (Copy backups, Start empty, Cancel), the switch only through the one catalog writer
  - the copy of the backups as one queued Relocation operation with a progress dialog and Cancel, a problems dialog (Use new folder, Keep current folder) and the close question that names both folders
  - BHV-UI-200 to 212 in ui-shell.md; BHV-UI-007, 027 and 047 point at them
affects: [07-13 spec texts (draft list below), 07-14, Phase 8 Remove from list]

requirements: [APP-07, APP-08, APP-05]
plan_head_before: 0d375232823381712d59d622b6a29f4271e69495
plan_head_after: 312ee7a6ed2e7de651fd7c1aa50c2b7d3604929c
commits: 6
actuals:
  tokens: 53000
  tasks: 3
  commits: 6

tech-stack:
  added: []
  patterns:
    - "A flow that needs a dialog open for the whole of a queued operation shows it through a loop that ends when the operation ends and distinguishes the player's Cancel from a step-aside"
    - "A second question of the window (the close question) goes through YieldingDialogs, so it is never queued behind a dialog that waits for the work the question would stop"
    - "The compare and the copy are queue operations of kind Relocation whose result is handed out through a TaskCompletionSource; the writer starts only after the queue has drained"
    - "A folder is probed after it is resolved the way the games list resolves it, never as typed"

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/BlockedNotice.cs
    - src/SavegameBunker.App/ViewModels/ChangeSaveFolderViewModel.cs
    - src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs
    - src/SavegameBunker.App/ViewModels/CopyOfferViewModel.cs
    - src/SavegameBunker.App/ViewModels/RootChangeFlow.cs
    - src/SavegameBunker.App/ViewModels/CopyProgressViewModel.cs
    - src/SavegameBunker.App/ViewModels/CopyDialogYield.cs
    - tests/SavegameBunker.App.Tests/Harness/WorldRig.cs
    - tests/SavegameBunker.App.Tests/Harness/EngineRig.cs
    - tests/SavegameBunker.App.Tests/ViewModels/CopyBackupsTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/RootChangeFlowTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/ChangeSaveFolderFlowTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/OverlapNoticeTests.cs
    - tests/SavegameBunker.App.Tests/Views/BlockedNoticeWindowTests.cs
    - tests/SavegameBunker.App.Tests/Views/CopyDialogWindowTests.cs
  modified:
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/IShellEngine.cs
    - src/SavegameBunker.App/ViewModels/DetailViewModel.cs
    - src/SavegameBunker.App/ViewModels/VerdictBandViewModel.cs
    - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
    - src/SavegameBunker.App/Views/ShellDialog.xaml
    - src/SavegameBunker.App/Views/DetailView.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/log.md

key-decisions:
  - "The copy is switched to the new folder only after the copy dialog is gone and the report has no problem; with problems the player chooses, and Keep current folder is the default"
  - "Nothing in the old folder is ever written, renamed or deleted by this plan; a cancelled copy keeps what it copied and the same copy can be run again"
  - "The close question goes through a wrapper that makes the copy dialog step aside, so the one-dialog-at-a-time host cannot deadlock"
  - "A save folder that does not exist yet is refused in the Change save folder dialog with its own line, an unreadable one says it cannot be checked"

patterns-established:
  - "Probe a folder the way the list resolves it, then compare, then offer, then write through the one writer"
  - "Nested helper classes of a test file go at the end of the file, because the wiki lint tracks the class of a test by the last class declared"

requirements-completed: [APP-07, APP-08, APP-05]

coverage:
  - id: D1
    description: "A blocked game shows one notice with the action that fixes it"
    requirement: "APP-07"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/ViewModels/OverlapNoticeTests.cs"
        status: pass
      - kind: automated_ui
        ref: "tests/SavegameBunker.App.Tests/Views/BlockedNoticeWindowTests.cs"
        status: pass
  - id: D2
    description: "Change save folder dialog with live check and the one write"
    requirement: "APP-05"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.App.Tests/ViewModels/ChangeSaveFolderFlowTests.cs"
        status: pass
  - id: D3
    description: "Changing the backup folder compares, offers a copy or an empty start, and never touches the old folder"
    requirement: "APP-08"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/RootChangeFlowTests.cs"
        status: pass
  - id: D4
    description: "The copy with progress, Cancel, problems dialog, resume and a safe close"
    requirement: "APP-08"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/CopyBackupsTests.cs"
        status: pass
      - kind: automated_ui
        ref: "tests/SavegameBunker.App.Tests/Views/CopyDialogWindowTests.cs"
        status: pass
---

# Phase 7 Plan 11: Blocked-game notice, Change save folder and the copy to a new backup folder Summary

A game that cannot be backed up says why in one notice with the button that fixes it, the save folder can be changed from the window, and changing the backup folder compares the two folders and offers to copy the missing backups as a cancellable operation, without ever deleting or rewriting an archive in the old place.

## What was built

1. **Notices and Change save folder (task 1).** `BlockedNotice.For(state, name)` gives one notice per game from the state the verdict already carries (overlap: Error with Change save folder and a link to Choose another backup folder; path error: Error; cannot check: Warning with Check again). The Change save folder dialog shows the current folder and its problem, a field with a live check ("Folder found, n files, size"), and stores the new folder as a template through the one writer. A folder that is missing or cannot be read is refused with its own line.
2. **Changing the backup folder (task 2).** `RootChangeFlow` chooses a folder, resolves both folders the way the list does, compares them in a queued Relocation operation, and then switches at once (nothing missing, the old drive is offline, or the same folder), or offers Copy backups / Start empty / Cancel. Start empty only changes the list.
3. **The copy (task 3).** Copy backups starts one Relocation operation over every game. The dialog shows backups and bytes done, rate and time left with a determinate bar, and the caption that nothing is removed. Cancel stops the operation and leaves the list as it was. A clean report switches after the dialog is gone; a report with problems opens "Some backups weren't copied" with one line per backup and the reason, with Keep current folder as the default and Use new folder as the deliberate choice. The close question during a copy names both folders; the copy dialog steps aside for it and comes back.

## Verification as printed

- `dotnet build SavegameBunker.sln -c Release`: 0 Warning(s), 0 Error(s)
- `dotnet test tests/SavegameBunker.App.Tests -c Release`: `Passed!  - Failed: 0, Passed: 925, Skipped: 8, Total: 933`
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: `Wiki lint: 0 error(s), 0 warning(s).`
- Red runs before each feat commit failed on assertions: task 1 (Failed 24, Passed 10 of 34), task 2 (Failed 14, Passed 65 of 79), task 3 (Failed 14, Passed 14 of 28).
- Core tests and the V2 acceptance suite were not run: no Core or acceptance file changed. The orchestrator runs the full solution.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] The one-dialog-at-a-time host would deadlock the close question**
- **Found during:** Task 3 design
- **Issue:** the close question of a running copy is queued behind the copy dialog, which waits for the copy, which waits for the answer
- **Fix:** `CopyDialogYield` and `YieldingDialogs` wrap the dialogs of the close coordinator; the copy dialog steps aside and comes back
- **Files modified:** CopyDialogYield.cs, RootChangeFlow.cs, ShellViewModel.cs
- **Commit:** 312ee7a

**2. [Rule 1 - Bug] The switch could race the end of the copy operation**
- **Found during:** Task 3 design
- **Issue:** the writer is its own queue operation and would have been refused as busy while the copy was finishing
- **Fix:** the flow waits for `Queue.Drained` before it switches
- **Commit:** 312ee7a

**3. [Rule 3 - Blocking] Test harness gaps**
- **Issue:** the real-engine tests needed a rig over `AppWorld`, a tap on the copy's progress, and a shared rig for the fake engine
- **Fix:** `WorldRig`, `EngineRig`, `HoldingEngine.RelocationTap`, `FakeEngine.BeforeSave`
- **Commits:** ed2f633 and earlier

No Core change. No Rule 4 stop.

## Assumptions

- A save folder that does not exist yet is refused in the Change save folder dialog (`SaveFolder_Missing`) and not stored.
- Cancel in the folder dialogs says nothing.
- "Copied" counts the archives copied now plus those already in the new folder.
- A copy that ends with an exception is shown like any faulted operation of the shell; no extra dialog.
- All new texts are Phase 7 draft wording.

## Known Stubs

None. No placeholder text and no unwired data in the files of this plan.

## UNOWNED / left out

- Settings menu caption "Backups go to (path)": cosmetic, suggested for 07-13.
- PCGamingWiki link in the Change save folder dialog (APP-13): owned by a later plan of the phase (not named in 07-11).
- Remove from list: Phase 8.
- A real-window test of Close during a copy (the close flow is tested over the view models with a serial dialog fake that behaves like the host); not UNOWNED for the logic, but the real host path is covered only by the existing MainWindow close tests.

## Draft texts for owner acceptance and plan 07-13

`Notice_Overlap_Contains`, `Notice_Overlap_Inside`, `Notice_PathError`, `Notice_ChooseOtherBackupFolder`, `Menu_ChangeSaveFolder`, `ChangeSave_*`, `SaveFolder_*`, `Menu_ChangeBackupFolder`, `RootChange_*` (Switched, StartedEmpty, Offline, Same, Busy, Refused_Title, Offer_*, Copying_*, Copied, CopyCancelled, Problems_*), all in `Strings.resx` with a `<comment>` each.

## New window states and dialogs

- Detail pane notices of a blocked game (overlap Error with Change save folder button and Choose another backup folder link, path error, cannot check with Check again).
- Change save folder dialog (current folder and problem, new folder field with live check, Use this folder / Cancel).
- Copy offer dialog (New folder and Current folder rows with facts, Copy backups / Start empty / Cancel).
- Copying dialog (progress line, determinate bar, caption, Cancel).
- Problems dialog "Some backups weren't copied" (counts, scrolling list of reasons, Use new folder / Keep current folder).
- Refusal dialog "Backup folder not changed".
- Close question during a copy with both folders named.
- Snackbars: Switched, Started empty, Offline, Same folder, Busy, Saved save folder, Copied, Copy cancelled, Backups still go to the old folder.
- Menu items: row and pane menu "Change save folder...", Settings menu "Change backup folder...".

## Threat Flags

None. The copy reads and writes only through the relocator behind `IFileOperations`; no new endpoint, auth path or schema.

## Self-Check: PASSED

- Commits found: 7ee5dd9, 7ad6c68, 4f78d98, 551a493, ed2f633, 312ee7a (all ancestors of HEAD).
- Created files found on disk (CopyProgressViewModel.cs, CopyDialogYield.cs, CopyBackupsTests.cs, CopyDialogWindowTests.cs, EngineRig.cs).

## After the plan

07-13 confirms the draft texts; the Settings caption "Backups go to (path)" can ride along there.

## After the plan

The orchestrator ran the whole suite (0 failed) and rendered the new dialogs and notices in both themes, the backup-folder change also
at 1000 x 500. The change ran end to end in a real window: folder chosen, offer, Copy backups, the copy dialog with its progress, the
window closed during the copy (the copy dialog stepped aside for "Stop copying and close?"), Keep waiting (the copy dialog came back),
the copy finished and the list switched. No defect was found.

Open for owner acceptance (07-14):

- Changing a backup folder that is already set shows the first-run chooser ("Where should backups go? … You can change it later in
  Settings") and does not name the current folder.
- Sizes follow the Windows culture ("2,2 GB" on a German Windows) beside English texts, as the dates do (07-10).
