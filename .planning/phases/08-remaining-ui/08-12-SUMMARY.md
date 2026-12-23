---
phase: 08-remaining-ui
plan: 12
subsystem: ui
tags: [delete, backup, restore-journal, operation-queue, backups-card]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: "OperationKind.Delete and IShellEngine.DeleteArchiveAsync (08-11); the Scaling helper (08-02); ShellContext (08-01)"
provides:
  - "DeleteBackupFlow and ShellViewModel.DeleteBackup"
  - "A delete button on every row of the Backups card"
  - "The D-02 refusal while a restore of the game is, or may be, unfinished"
affects: [08-13]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 32179071e863de489b4736678edbd5afdfc5476a
plan_head_after: b4f2ba8bdf7b20b71753460972f306ca95c12a18
commits: 4
actuals:
  tokens: 18600
  tasks: 2
  commits: 4

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/DeleteBackupFlow.cs
  modified:
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/ViewModels/DetailViewModel.cs
    - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
    - src/SavegameBunker.App/Views/DetailView.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/ViewModels/DeleteBackupFlowTests.cs
    - tests/SavegameBunker.App.Tests/Views/RestoreWindowTests.cs
    - tests/SavegameBunker.App.Tests/Views/ScalingTests.cs
    - tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/pitfalls/ui-dialog-thread-marshalling.md
    - docs/wiki/log.md

key-decisions:
  - "A journal the reader refuses (Invalid) refuses deleting like an unreadable one; a never-published journal (StagingOnly) does not"
  - "The cannot-check refusal has its own title, so it does not claim that a restore is unfinished"
  - "A delete has no band state: UI-SPEC section 4 names none, so the verdict stays"
  - "The delete button follows the last probe of the backup folder, not the game's state, so it stays enabled for a game with an open restore and can say why"

coverage:
  - id: D1
    description: "One backup is deleted after a question with Cancel as the default, as a Delete operation; the card and the game's status follow"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "DeleteBackupFlowTests (BHV-UI-288, 289)"
        status: pass
      - kind: integration
        ref: "RestoreWindowTests.A_click_on_delete_and_on_Delete_backup_removes_that_file_from_the_disk (real window, real engine)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Nothing is deleted while a restore of the game is, or may be, unfinished"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "DeleteBackupFlowTests (BHV-UI-290)"
        status: pass
    human_judgment: true
    rationale: "The plan marks the prohibition as verified by judgment; the tests script the journal scan, no real interrupted restore was used"
  - id: D3
    description: "Each backup row has a delete button that keeps the row's layout at 1000 x 500 and 150 percent"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "RestoreWindowTests and ScalingTests (BHV-UI-291, 258)"
        status: pass
    human_judgment: true
    rationale: "Looks were judged on renders; the owner has not seen them"
---

# Phase 8 Plan 12: Delete one backup from the Backups card

Each backup of the card has a delete button that asks, deletes that one archive as a queue operation, and refuses while a restore of the game is, or may be, unfinished.

## Performance

- Tasks: 2 of 2. Commits: 4. About 25 minutes.

## Commits

| Hash | Subject |
|------|---------|
| 6258341 | test(08-12): failing tests for deleting one backup and its refusal while a restore is unfinished |
| b68592b | feat(08-12): delete one backup as an operation, never while a restore of its game is unfinished |
| bf75454 | test(08-12): failing tests for the delete button of a backup row |
| b4f2ba8 | feat(08-12): a delete button on every backup of the card |

## TDD Gate Compliance

- Task 1 red (6258341): the build passed with a stub flow; 25 new tests failed, 16 tests of 08-11 passed.
- Task 2 red (bf75454): the build passed; 10 tests failed (4 window tests that found no button, 6 row layout cases that found one button instead of two). The six cases of the question in `ScalingTests` passed already, because the dialog came with task 1.
- The evidence was read from the test log. `gsd_run check tdd-red-evidence` was not run.
- Row layout check seen to fail for its own surface: with the text wrapping removed from the row, both 150 percent cases failed with "runs under the buttons".

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- Task 1 filter: Passed 67, Failed 0. Task 2 filter: Passed 121, Failed 0 (before the last change to the row's date and size text).
- Full App suite after that change, in two halves: views 215 passed; rest 1057 passed, 8 skipped, 0 failed.
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- `grep -c "BackupDeleteButton" DetailView.xaml`: 1. `grep -c "deferred (2026-12-16) to Phase 8"` in the pitfall page: 0.
- `git diff df61c49` of `ShellStartup.cs` and `ShellActions.cs`: empty.
- Not run: the Core tests and the two acceptance suites (no Core file changed).

### Real app check

The Release app on a temp games list and temp folders, driven by UI Automation, closed by its own process id. Two backups were made, the older one was deleted through the button and "Delete backup": the folder held two files while the question was open and only the newer one afterwards. A focus ring showed on the button after Shift+Tab, Tab. `settings.json` and `open-catalog.txt` were restored byte for byte.

The real app showed the dark theme only. The light theme was looked at on renders of the test window (row, button off, question), in both themes at 100 percent and in dark at 150 percent. The refusal dialog was looked at on renders only.

## Deviations from Plan

**1. [Rule 2] A refused journal also refuses deleting.** The plan names an unreadable folder, an unreadable journal and a journal of the game. A `.json` that the reader reads and refuses (`Invalid`) names no game either, so it may be a restore of this one. It refuses like an unreadable journal, for every game. The next start offers the recovery dialog for such a journal. A lone `.json.tmp` that was never published does not refuse.

**2. [Rule 1] Own title for "could not check".** The plan gave both refusals the title "A restore of ‹game› is unfinished". For the case where nothing could be read that title states something nobody knows. It reads "Backups of ‹game› can't be deleted right now".

**3. Failure dialog with one button.** The plan names `DialogRequest.Failure`, which needs a fix button. A failed delete has no fix to offer, so the dialog has the cause and Close, titled "The backup of ‹game› wasn't deleted".

**4. [Rule 1] The row's texts wrap.** At 1000 x 500 and 150 percent the date ran under the buttons. Age, date with size, and the note now wrap; date and size are one text.

**5. The click in the tests** goes through the automation invoke of the button, not through a raised `ButtonBase.ClickEvent`: a raised event runs no command.

**6. Files beyond the plan's list:** `DetailViewModel.Relist` (reads the list again only while the game is still shown, so it cannot drop the list of another game) and `RowListViewModel.BackupFolderReachable`.

## Strings to confirm at acceptance

Not worded by the UI spec: `Delete_BodyOthers`, `Delete_Done`, `Delete_LockedTitle`, `Delete_LockedBody`, `Delete_CannotCheckTitle`, `Delete_CannotCheckBody`, `Delete_Failed_Title`, `Delete_Busy`.

## Open

- UNOWNED: the tooltip of the ⋯ button shows only the game name (found here, not fixed, in `deferred-items.md`).
- The artboard of the question has a red triangle and a trash icon on the button. The dialog uses the warning severity (amber triangle) and dialog buttons carry no icon.
- Two backups made within one minute have the same date, so their buttons have the same tooltip.

## Known Stubs

None.

## Self-Check: PASSED

6258341, b68592b, bf75454 and b4f2ba8 are ancestors of HEAD; `DeleteBackupFlow.cs` exists.
