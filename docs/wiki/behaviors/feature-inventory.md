---
type: index
description: "Every user-visible v1 function, the parity checklist for the rebuild"
last_verified: 2026-12-08
status: draft
applies_to: v1
---

# Feature inventory

Every function a v1 user can trigger or observe, one row per function, named by what it does and not by where its
control sits. A function reachable from two controls (a toolbar button and a keyboard shortcut, for example) is one
row that names both. The Behaviour page column links the prose block that describes the function; plan 01-18
retargets the rows an engine page holds and derives the UI acceptance script from the rows that stay here. The
functions the owner deferred on 2026-12-07 (High Contrast, screen-reader support, Alt access keys) stay in the list
with the status `deferred (2026-12-07)` so the rebuild does not drop them silently.

Where in v1 cites the XAML or the view-model lines at tag `v1.0.2`. The v1 strings quoted in the prose blocks are
the starting expectation for v2, not a contract on the exact words.

| ID | Function | Where in v1 | Behaviour page | Status |
|----|----------|-------------|----------------|--------|
| FI-001 | Back up one game | row Back up button `src/SavegameBunker/MainWindow.xaml#L626-L635@v1.0.2`; Ctrl+B on the focused row `src/SavegameBunker/MainWindow.xaml#L321-L332@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-002 | Restore an earlier backup of one game | row Restore button `src/SavegameBunker/MainWindow.xaml#L636-L646@v1.0.2`; Ctrl+R on the focused row `src/SavegameBunker/MainWindow.xaml#L321-L332@v1.0.2` | [ui-main-window.md](ui-main-window.md), [ui-dialogs.md](ui-dialogs.md) | active |
| FI-003 | Pick which backup of a game to restore | restore list window opened by the row Restore button `src/SavegameBunker/Views/RestorePickerWindow.xaml#L1-L138@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-004 | Delete one backup from the restore list | delete button on each backup in the restore list `src/SavegameBunker/Views/RestorePickerWindow.xaml#L85-L95@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-005 | Open a game's save folder in Explorer | Open save folder item in the row More actions menu `src/SavegameBunker/MainWindow.xaml#L673-L677@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-006 | Change a game's save folder | Change save folder item in the row More actions menu `src/SavegameBunker/MainWindow.xaml#L678-L682@v1.0.2`; Change Save Folder dialog `src/SavegameBunker/Views/ChangeSaveFolderDialog.xaml#L1-L46@v1.0.2` | [ui-main-window.md](ui-main-window.md), [ui-dialogs.md](ui-dialogs.md) | active |
| FI-007 | Remove a game from the list without deleting anything | Remove from list item in the row More actions menu `src/SavegameBunker/MainWindow.xaml#L684-L688@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-008 | Back up every game with unsaved changes | toolbar button Back up all changed `src/SavegameBunker/MainWindow.xaml#L119-L127@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-009 | Back up the ticked games | toolbar button Back up (N) `src/SavegameBunker/MainWindow.xaml#L134-L142@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-010 | Restore the ticked games from their newest backups | toolbar button Restore (N) `src/SavegameBunker/MainWindow.xaml#L143-L151@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-011 | Tick games for the bulk actions | tick box on each row and select-all box in the column header `src/SavegameBunker/MainWindow.xaml#L354-L375@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-012 | Search games by name | search box `src/SavegameBunker/MainWindow.xaml#L161-L165@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-013 | Add a game by name and save folder | toolbar button Add game `src/SavegameBunker/MainWindow.xaml#L91-L98@v1.0.2` (Alt+A); Add a game manually link in the empty state `src/SavegameBunker/MainWindow.xaml#L729-L733@v1.0.2`; Add Game dialog `src/SavegameBunker/Views/AddGameDialog.xaml#L1-L155@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-014 | Suggestions while typing a game name | name field of the Add Game dialog with Down, Up, Enter and Escape `src/SavegameBunker/Views/AddGameDialog.xaml#L57-L104@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-015 | Look up a game on PCGamingWiki | PCGamingWiki button in the Add Game dialog `src/SavegameBunker/Views/AddGameDialog.xaml#L48-L58@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-016 | Start adding a game by dropping its save folder on the window | drag and drop onto the window `src/SavegameBunker/MainWindow.xaml.cs#L76-L108@v1.0.2`; drop highlight `src/SavegameBunker/MainWindow.xaml#L768-L778@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-017 | Find known games on this PC | toolbar button Scan `src/SavegameBunker/MainWindow.xaml#L83-L90@v1.0.2` (Alt+S); Scan button in the empty state `src/SavegameBunker/MainWindow.xaml#L725-L728@v1.0.2`; Find games window `src/SavegameBunker/Views/ScanWindow.xaml#L1-L159@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-018 | Re-read the games list and check every save folder again | toolbar button Refresh `src/SavegameBunker/MainWindow.xaml#L99-L106@v1.0.2` (Alt+R) | [ui-main-window.md](ui-main-window.md) | active |
| FI-019 | Open the games list in the editor | toolbar button Open the games list `src/SavegameBunker/MainWindow.xaml#L73-L81@v1.0.2` (Alt+O) | [ui-main-window.md](ui-main-window.md) | active |
| FI-020 | Choose or change the backup folder | toolbar button Backup folder `src/SavegameBunker/MainWindow.xaml#L107-L114@v1.0.2` (Alt+F); the first backup without a folder opens the same picker `src/SavegameBunker/ViewModels/MainViewModel.cs#L1742-L1786@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-021 | Dark and light theme follow Windows at start | application start `src/SavegameBunker/App.xaml.cs#L160-L169@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-022 | Switch between dark and light for the session | toolbar button Switch theme `src/SavegameBunker/MainWindow.xaml#L60-L68@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-023 | About window with version and build date | toolbar button About `src/SavegameBunker/MainWindow.xaml#L46-L54@v1.0.2` (Alt+U); About window `src/SavegameBunker/Views/AboutDialog.xaml#L1-L133@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-024 | Open the user guide from About | Open the user guide link in the About window `src/SavegameBunker/Views/AboutDialog.xaml#L102-L108@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-025 | Startup reminder for games with unsaved changes | question shown once after start `src/SavegameBunker/ViewModels/MainViewModel.cs#L845-L975@v1.0.2` | [ui-main-window.md](ui-main-window.md), [ui-dialogs.md](ui-dialogs.md) | active |
| FI-026 | Report of the games list at startup | status line and dialogs after the window opens `src/SavegameBunker/ViewModels/MainViewModel.cs#L799-L843@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-027 | Save folder notes under each game name | Game column `src/SavegameBunker/MainWindow.xaml#L376-L411@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-028 | Backup verdict and age of the newest backup per game | Status column `src/SavegameBunker/MainWindow.xaml#L450-L500@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-029 | File count, size and last changed time per game | Files, Size and Last changed columns `src/SavegameBunker/MainWindow.xaml#L412-L439@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-030 | Progress shown inside a busy game row | Status column while the row is busy `src/SavegameBunker/MainWindow.xaml#L501-L598@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-031 | Progress panel of a bulk run | bulk progress panel `src/SavegameBunker/MainWindow.xaml#L219-L245@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-032 | Status line with the free-space hint | status strip message `src/SavegameBunker/MainWindow.xaml#L194-L199@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-033 | Games list and backup folder named in the status strip | status strip facts with full paths as tooltips `src/SavegameBunker/MainWindow.xaml#L200-L215@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-034 | Empty states for no games and for no search match | game list area `src/SavegameBunker/MainWindow.xaml#L700-L764@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-035 | Buttons that appear or disable depending on state | toolbar `src/SavegameBunker/MainWindow.xaml#L40-L153@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-036 | Window refuses to close while a backup or restore runs | closing the window `src/SavegameBunker/MainWindow.xaml.cs#L110-L125@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-037 | Brief message after a success | message surface shared by every action `src/SavegameBunker/Services/DialogService.cs#L44-L52@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-038 | Blocking dialog after a failure | error dialog shared by every action `src/SavegameBunker/Services/DialogService.cs#L54-L116@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-039 | Confirmation question before an act | confirmation dialog shared by remove, restore, delete and the startup reminder `src/SavegameBunker/Services/DialogService.cs#L118-L158@v1.0.2` | [ui-dialogs.md](ui-dialogs.md), [ui-main-window.md](ui-main-window.md) | active |
| FI-040 | Report of an unexpected failure | handlers for unhandled errors `src/SavegameBunker/App.xaml.cs#L260-L337@v1.0.2` | [ui-dialogs.md](ui-dialogs.md) | active |
| FI-041 | Window title with the version, centred at a minimum size | main window `src/SavegameBunker/MainWindow.xaml#L1-L32@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-042 | Tooltips on the toolbar and the row buttons | toolbar and row buttons `src/SavegameBunker/Themes/Strings.en.xaml#L51-L64@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-043 | Window scaling at 125% and 150% | whole window and every dialog `src/SavegameBunker/MainWindow.xaml#L599-L610@v1.0.2` | [ui-main-window.md](ui-main-window.md) | active |
| FI-044 | High Contrast support | dark High Contrast followed at start `src/SavegameBunker/App.xaml.cs#L143-L159@v1.0.2`; Switch theme hidden `src/SavegameBunker/MainWindow.xaml.cs#L15-L18@v1.0.2` | [ui-main-window.md](ui-main-window.md) | deferred (2026-12-07) |
| FI-045 | Screen-reader support | accessible names on buttons and progress elements `src/SavegameBunker/MainWindow.xaml#L46-L151@v1.0.2` | [ui-main-window.md](ui-main-window.md) | deferred (2026-12-07) |
| FI-046 | Alt access keys on the toolbar buttons | underscore labels `src/SavegameBunker/Themes/Strings.en.xaml#L36-L49@v1.0.2` | [ui-main-window.md](ui-main-window.md) | deferred (2026-12-07) |
