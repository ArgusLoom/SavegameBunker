---
phase: 08-remaining-ui
reviewed: 2026-12-23T16:07:00Z
depth: standard
files_reviewed: 51
files_reviewed_list:
  - src/SavegameBunker.App/Infrastructure/ShellEngine.cs
  - src/SavegameBunker.App/Infrastructure/ShellPlatform.cs
  - src/SavegameBunker.App/Infrastructure/ThemeApplier.cs
  - src/SavegameBunker.App/Infrastructure/ThemeTokens.cs
  - src/SavegameBunker.App/Properties/Strings.resx
  - src/SavegameBunker.App/Themes/Styles.xaml
  - src/SavegameBunker.App/ViewModels/AboutViewModel.cs
  - src/SavegameBunker.App/ViewModels/AddGameFlow.cs
  - src/SavegameBunker.App/ViewModels/AddGameViewModel.cs
  - src/SavegameBunker.App/ViewModels/CatalogChanges.cs
  - src/SavegameBunker.App/ViewModels/ChangeSaveFolderFlow.cs
  - src/SavegameBunker.App/ViewModels/ChangeSaveFolderViewModel.cs
  - src/SavegameBunker.App/ViewModels/CloseFlow.cs
  - src/SavegameBunker.App/ViewModels/DeleteBackupFlow.cs
  - src/SavegameBunker.App/ViewModels/DetailViewModel.cs
  - src/SavegameBunker.App/ViewModels/DialogButtonState.cs
  - src/SavegameBunker.App/ViewModels/DialogRequest.cs
  - src/SavegameBunker.App/ViewModels/DropFolder.cs
  - src/SavegameBunker.App/ViewModels/FindGamesFlow.cs
  - src/SavegameBunker.App/ViewModels/FindGamesViewModel.cs
  - src/SavegameBunker.App/ViewModels/IShellEngine.cs
  - src/SavegameBunker.App/ViewModels/IShellPlatform.cs
  - src/SavegameBunker.App/ViewModels/RemoveGameFlow.cs
  - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
  - src/SavegameBunker.App/ViewModels/RowViewModel.cs
  - src/SavegameBunker.App/ViewModels/SaveFolderCheck.cs
  - src/SavegameBunker.App/ViewModels/ScanProgressViewModel.cs
  - src/SavegameBunker.App/ViewModels/ShellActions.cs
  - src/SavegameBunker.App/ViewModels/ShellContext.cs
  - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
  - src/SavegameBunker.App/ViewModels/StatusBarViewModel.cs
  - src/SavegameBunker.App/ViewModels/SuggestionRow.cs
  - src/SavegameBunker.App/ViewModels/ThemeSwitcher.cs
  - src/SavegameBunker.App/ViewModels/WikiLookup.cs
  - src/SavegameBunker.App/Views/AboutView.xaml
  - src/SavegameBunker.App/Views/AboutView.xaml.cs
  - src/SavegameBunker.App/Views/DetailView.xaml
  - src/SavegameBunker.App/Views/DialogHost.cs
  - src/SavegameBunker.App/Views/DropTarget.cs
  - src/SavegameBunker.App/Views/GameListView.xaml
  - src/SavegameBunker.App/Views/GameListView.xaml.cs
  - src/SavegameBunker.App/Views/KnownGameNameBox.xaml
  - src/SavegameBunker.App/Views/KnownGameNameBox.xaml.cs
  - src/SavegameBunker.App/Views/MainWindow.xaml
  - src/SavegameBunker.App/Views/MainWindow.xaml.cs
  - src/SavegameBunker.App/Views/ShellDialog.xaml
  - src/SavegameBunker.App/Views/ShellDialog.xaml.cs
  - src/SavegameBunker.App/Views/VerdictBandView.xaml
  - src/SavegameBunker.Core/KnownGames/KnownGamesRanking.cs
  - src/SavegameBunker.Core/Operations/OperationContracts.cs
  - src/SavegameBunker.Core/Scan/KnownGamesScanner.cs
findings:
  critical: 0
  warning: 2
  info: 3
  total: 5
  necessity: 0
status: issues_found
---

# Phase 8: Code Review Report

**Reviewed:** 2026-12-23
**Depth:** standard
**Files Reviewed:** 51 (diff `1608514..HEAD` and the code around it; long XAML and resource files by their diff)
**Status:** issues_found

## Summary

No path was found that deletes the wrong file, overwrites a hand-edited games list, or starts something other than the intended
address or folder. Delete is contained to a listed archive of the game, reads the restore journals before the question and again
inside the operation, and fails closed. Every games list write goes through the one writer with its byte comparison. Browser and
folder launches take no command line built from text. The dialog-scoped event subscriptions found do not outlive their dialog.

Five smaller defects remain. None loses data by itself. All findings come from reading the code; nothing was built, run or
tested.

## Narrative Findings (AI reviewer)

## Warnings

### WR-01: Find games refuses every pick when one overlaps the backup folder, and does not say which

**File:** `src/SavegameBunker.App/ViewModels/FindGamesFlow.cs:186-212`, `src/SavegameBunker.App/ViewModels/CatalogChanges.cs:207-213`
**Issue:** The scan never looks at the backup folder, so a hit whose save folder overlaps it is offered and ticked like any
other. All picks go into one write. The writer refuses the whole write for the first overlap (CAT-03). The dialog then shows the
field text of the Add and Change dialogs ("This folder is inside your backup folder {0} ... Choose the game's own save folder.")
followed by "Please add the {n} games again." No game is named, there is no folder field, and only the backup folder is in the
error arguments.

Trigger: the backup folder is `Documents/My Games` (no listed game below it). The bundled table has about a hundred templates
there. Press Find games, keep a hit under `My Games` ticked together with hits elsewhere, press Add. Nothing is added. Doing what
the dialog says fails in the same way, because the next scan ticks the same hit again. The player has to find it by trial.
**Fix:** Before the write, check each pick the way Add a game does (`ProbeSaveFolderAsync`), leave the overlapping ones out and
name them, as the taken ones are named. A smaller change is to name the overlapping games in the refusal and give Find games its
own sentence.

### WR-02: "In your list" misses a listed save folder written with a trailing slash

**File:** `src/SavegameBunker.App/ViewModels/AddGameViewModel.cs:127,269`, `src/SavegameBunker.App/ViewModels/AddGameFlow.cs:134`
**Issue:** `_listFolders` holds the list's folders as `ResolveSaveFolder` returns them. `Path.GetFullPath` keeps a trailing
separator. The comparer is a plain case-insensitive string comparison. The scan and the Find games write both trim the separator
(`KnownGamesScanner`, `FindGamesFlow.cs:192-196`); Add a game does not.

Trigger: a hand-edited entry under another id than the table's, with `"saveDirTemplate": "%DOCUMENTS%/.../Game/"`. Open Add game
and type that game's name. The suggestion is not greyed, taking it is accepted, and a second entry with the same save folder is
written. The layout check compares save folders with backup folders only, so nothing else stops it. Two entries then back up and
restore one folder.
**Fix:**
```csharp
_listFolders.UnionWith(listFolders.Select(Path.TrimEndingDirectorySeparator)!);
// and in Row():
_listFolders.Contains(Path.TrimEndingDirectorySeparator(path))
```

## Info

### IN-01: Add game can say "Added" when it added nothing

**File:** `src/SavegameBunker.App/ViewModels/AddGameFlow.cs:110-123`
**Issue:** When the id is already in the session's list, the change returns `data` unchanged. The writer saves it, the outcome is
`Saved`, and the flow says "Added {name}." and selects the other entry. The chosen folder is not stored.
Refresh is not a queue operation, so Add game stays enabled while it reads a slow backup folder, after the session already holds
the new file. Trigger (narrow): add game `foo` by hand in the file, press Refresh with a slow backup share, then add "Foo" in the
dialog before the list updates.
**Fix:** Return `null` (outcome `Unchanged`) when the id is present, and say that the name is taken.

### IN-02: Ctrl+B and Ctrl+R act on a game in a folded group

**File:** `src/SavegameBunker.App/ViewModels/ShellActions.cs:199`, `src/SavegameBunker.App/ViewModels/RowListViewModel.cs:115-119`
**Issue:** `SelectedRow` is null only for a game the search hides. A folded group keeps its rows in `Rows`. D-04 says the keys act
"only on a visible, focused game". Trigger: select a game, fold its group, press Ctrl+B. The hidden row is backed up. Ctrl+R asks
first and names the game. The detail pane still shows the game, so the owner may read "visible" as "not filtered out".
**Fix:** Either treat a collapsed row as not selected for the two keys, or narrow the wording of D-04 to the search filter.

### IN-03: A delete refused for missing rights says the backup "could not be opened"

**File:** `src/SavegameBunker.App/ViewModels/DeleteBackupFlow.cs:119-121`
**Issue:** `ArchiveStore.DeleteAsync` maps `UnauthorizedAccessException` to `ArchiveUnreadable`, worded for reading: "The backup
"{0}" could not be opened." Trigger: the backup folder is a share where the player may read but not delete; confirm a delete. The
title says it was not deleted, but the reason given is wrong.
**Fix:** Word this case for delete (no permission to delete the file).

## Not confirmed

- `GameListView.xaml.cs:92`: the gesture mark now ends at `DispatcherPriority.Send`. A drag across rows selects from the row's
  mouse-enter, which may come before the list's next mouse-move mark, and the selection would then be put back. This depends on
  the input order of WPF and needs a try in the running app (hold the button and drag over several games).
- Tests were read by name and in part, not run.

---

_Reviewed: 2026-12-23_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
