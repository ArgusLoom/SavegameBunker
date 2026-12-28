---
type: behavior
description: "What the v1 dialogs, startup prompts and message surfaces do that no engine test can hold: Add Game, Scan, Change Save Folder, Restore picker, About, confirmations and error reports"
last_verified: 2026-12-23
status: stable
applies_to: v1
sources:
  - src/SavegameBunker/Views/AddGameDialog.xaml@v1.0.2
  - src/SavegameBunker/Views/ScanWindow.xaml@v1.0.2
  - src/SavegameBunker/Views/ChangeSaveFolderDialog.xaml@v1.0.2
  - src/SavegameBunker/Views/RestorePickerWindow.xaml@v1.0.2
  - src/SavegameBunker/Views/AboutDialog.xaml@v1.0.2
  - src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs@v1.0.2
  - src/SavegameBunker/ViewModels/ScanWindowViewModel.cs@v1.0.2
  - src/SavegameBunker/ViewModels/ScanHitRowViewModel.cs@v1.0.2
  - src/SavegameBunker/ViewModels/ChangeSaveFolderDialogViewModel.cs@v1.0.2
  - src/SavegameBunker/ViewModels/RestorePickerViewModel.cs@v1.0.2
  - src/SavegameBunker/ViewModels/AboutDialogViewModel.cs@v1.0.2
  - src/SavegameBunker/Services/DialogService.cs@v1.0.2
  - src/SavegameBunker/Services/CrashReport.cs@v1.0.2
  - src/SavegameBunker/Themes/Strings.en.xaml@v1.0.2
  - .planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2
  - SPEC.md
---

# UI behaviour of the dialogs and message surfaces

Prose blocks for the v1 dialogs, the startup prompt and the three message surfaces (brief message, blocking error
dialog, confirmation) that no engine test can hold. The main window's own behaviour is in
[ui-main-window.md](ui-main-window.md), and every function is listed in
[feature-inventory.md](feature-inventory.md). The quoted strings are v1's wording at tag `v1.0.2` and are the
starting expectation for v2, not a contract on the exact words. What the scan finds is held by
[known-games-scan.md](known-games-scan.md); what the path templates mean is held by
[path-resolution.md](path-resolution.md). Controls are named by what they do, never by where they sit.

### BHV-UI-037 — Add a game by name and save folder
- **Given:** the user opened Add game from the toolbar, from the empty-state link, or by dropping a folder (the folder is then already in the save-folder field and the name is empty)
- **When:** the user fills in a name and a save folder and presses Add, or presses Cancel or Escape
- **Then:** the dialog has a Name field, a Save Folder field with Browse…, a button that looks the name up on PCGamingWiki, and the buttons Add (default) and Cancel; Add is enabled only when the name yields a usable, unused id and the save folder is not blank (BHV-UI-039); Add writes the games list, the new row appears in name order (not at the end), the status reads "Added {0}." and the new row's checks run; Cancel writes nothing and reads "Add game cancelled."; a failed write or an id that was taken meanwhile is reported ("Nothing was added — already in your list under the same save-folder name: {0}.") and no row appears; the window behind the dialog is not usable while it is open
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L977-L1046@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L300-L312@v1.0.2`, `src/SavegameBunker/Views/AddGameDialog.xaml#L1-L155@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L69@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L240-L246@v1.0.2`
- **v2 coverage:** the dialog and its three entry points are built ([BHV-UI-254](ui-shell.md#bhv-ui-254--a-game-added-in-the-dialog-is-in-the-games-list-in-the-window-and-selected-and-its-folder-is-checked-as-the-writer-checks-it), [BHV-UI-255](ui-shell.md#bhv-ui-255--a-name-that-gives-no-free-id-is-refused-in-words-before-add-game-can-be-pressed), [BHV-UI-257](ui-shell.md#bhv-ui-257--add-a-game-opens-from-the-footer-the-first-run-and-a-search-with-no-match-and-each-is-off-when-it-cannot-be-used); plans 08-01 and 08-02, 2026-12-23). The known-game suggestions are built (BHV-UI-259 to 262, plan 08-04). So are the PCGamingWiki link ([BHV-UI-265](ui-shell.md#bhv-ui-265--the-pcgamingwiki-link-of-add-a-game-always-opens-the-search-and-leaves-the-form-as-it-is), plan 08-05) and a dropped folder ([BHV-UI-272](ui-shell.md#bhv-ui-272--a-dropped-folder-opens-add-a-game-with-the-folder-and-no-name), plan 08-06). Script item UIA-036.

### BHV-UI-038 — Name suggestions from the known-games table
- **Given:** the Add Game dialog is open
- **When:** the user types in the Name field
- **Then:** a list of up to 8 suggestions opens for the field: the table entries whose display name or alias contains the text (ignoring case), the earliest match first and then by name; a blank field shows none; Down and Up move the highlight (stopping at the ends), Enter takes the highlighted suggestion and Escape closes the list; taking a suggestion fills the Name with the table's display name, the Save Folder with the table's template and the id with the table's stored id, and closes the list; a name that equals one table entry's display name or alias exactly fills the Save Folder by itself while the folder is empty or still the previous suggestion, but never replaces a folder the user typed or browsed to; two entries sharing an alias are not an exact match; the id of the new game is the table entry's stored id while the suggestion stands, and is derived from the display name again as soon as the Name is edited afterwards (an entry with a blank stored id gets one derived from its display name); a stored id that is unsafe or already in the list, ignoring case, keeps Add disabled with the messages of BHV-UI-039
- **Evidence:** `tests/SavegameBunker.Tests/AddGameDialogViewModelTests.cs#L204-L295@v1.0.2`, `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L81-L117@v1.0.2`, `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L170-L272@v1.0.2`, `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L292-L345@v1.0.2`, `src/SavegameBunker/Services/KnownGamesCatalog.cs#L28-L95@v1.0.2`, `src/SavegameBunker/Views/AddGameDialog.xaml#L57-L104@v1.0.2`
- **v2 coverage:** [BHV-UI-259](ui-shell.md#bhv-ui-259--typing-a-name-in-add-a-game-lists-up-to-eight-known-games-ranked-under-the-field), [BHV-UI-260](ui-shell.md#bhv-ui-260--taking-a-suggestion-fills-the-name-the-folder-and-the-tables-id-and-never-replaces-the-players-folder) and [BHV-UI-262](ui-shell.md#bhv-ui-262--the-suggestion-list-takes-the-arrow-keys-enter-and-esc-and-closes-when-it-could-be-left-behind) (plan 08-04, 2026-12-23). Changed: v1 listed up to 8 entries that contain the text, earliest match first; v2 shows 8 ranked rows (found on this PC, then starts with, then contains; article and punctuation ignored), greys a game that is in the list, fills the resolved folder in place of the template, and leaves a typed exact name as typed. Script item UIA-037.

### BHV-UI-039 — The name and the id are validated as the user types
- **Given:** the Add Game dialog is open
- **When:** the user edits the Name or the Save Folder
- **Then:** nothing is said while the name is empty; a name that cannot be turned into a safe save-folder name reads "SavegameBunker couldn't turn that name into a save-folder name — add a letter or number to it."; a name whose id equals an id already in the list, ignoring case, reads "A game with a very similar name is already in your list. Try a slightly different name."; Add stays disabled while either message shows, while the name or the folder is blank; the id is never shown or edited (how it is derived is held by the game-id behaviours in [game-ids.md](game-ids.md))
- **Evidence:** `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L346-L372@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L244-L245@v1.0.2`
- **v2 coverage:** [BHV-UI-255](ui-shell.md#bhv-ui-255--a-name-that-gives-no-free-id-is-refused-in-words-before-add-game-can-be-pressed), with v1's two messages (plan 08-02, 2026-12-23). The stored id of a known game comes with a taken suggestion ([BHV-UI-260](ui-shell.md#bhv-ui-260--taking-a-suggestion-fills-the-name-the-folder-and-the-tables-id-and-never-replaces-the-players-folder), plan 08-04).

### BHV-UI-040 — The chosen save folder is checked as the user types
- **Given:** the Add Game or Change Save Folder dialog is open
- **When:** the save-folder text changes
- **Then:** a status line for the field reads "Checking…" at once and then settles to one of: the problem text when the template cannot be resolved; "Folder does not exist yet" (not an error: the dialog still accepts it); "1 file, {size}" or "{0} files, {size}"; the check runs off the UI thread and only the newest edit's result is shown, so fast typing never leaves a stale line
- **Evidence:** `src/SavegameBunker/Services/SaveFolderPreview.cs#L15-L30@v1.0.2`, `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L373-L388@v1.0.2`, `src/SavegameBunker/ViewModels/ChangeSaveFolderDialogViewModel.cs#L58-L86@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L173-L175@v1.0.2`
- **v2 coverage:** the live check of a folder is built for Change save folder (BHV-UI-203); for Add game it is [BHV-UI-256](ui-shell.md#bhv-ui-256--the-save-folder-of-a-new-game-is-checked-live-and-only-a-usable-folder-turns-add-game-on) (plan 08-02), which refuses a folder that does not exist (D-03; a known-game suggestion is the exception, [BHV-UI-261](ui-shell.md#bhv-ui-261--the-folder-of-a-suggestion-may-not-exist-yet-a-typed-one-stays-refused)); UI acceptance script UIA-009.

### BHV-UI-041 — Browse for a save folder
- **Given:** the Add Game or Change Save Folder dialog is open
- **When:** the user presses Browse…
- **Then:** a folder picker titled "Select the game's save folder" opens (starting in Documents); choosing a folder writes it into the Save Folder field converted to a path template (the template forms are held by [path-resolution.md](path-resolution.md)); cancelling leaves the field as it was
- **Evidence:** `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L183-L192@v1.0.2`, `src/SavegameBunker/ViewModels/ChangeSaveFolderDialogViewModel.cs#L58-L66@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L160-L171@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L176@v1.0.2`
- **v2 coverage:** Browse… of Change save folder is built (BHV-UI-203); UI acceptance script UIA-009. Browse… of Add game is [BHV-UI-256](ui-shell.md#bhv-ui-256--the-save-folder-of-a-new-game-is-checked-live-and-only-a-usable-folder-turns-add-game-on) (plan 08-02).

### BHV-UI-042 — A shared save folder is named but not blocked
- **Given:** the user took a suggestion whose save folder template is also used by other table entries
- **When:** the suggestion fills the form
- **Then:** a note reads "This save folder is also used by 1 other known game — a backup of this entry will contain its saves too." or "This save folder is also used by {0} other known games — a backup of this entry will contain their saves too."; Add stays enabled (the scan, by contrast, skips such titles); the note disappears the moment the Name or the Save Folder is edited, because it describes the chosen table entry only
- **Evidence:** `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L219-L291@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L248-L249@v1.0.2`
- **v2 coverage:** deferred (owner decision 2026-12-10: the known-games table no longer carries shared save folders, so the note and its wording were removed; the scan still skips any shared template a future table edit brings back, and a test asserts the shipped table has none)

### BHV-UI-043 — Look up a game on PCGamingWiki
- **Given:** the Name field is not blank
- **When:** the user presses the PCGamingWiki button next to the name
- **Then:** when the name is an exact table match the form is filled as in BHV-UI-038 and no browser opens (unlike typing, the button also replaces a save folder the user typed or browsed to); otherwise the default browser opens a PCGamingWiki search for the trimmed name; any address outside that site is refused; the button is disabled while the name is blank and its tooltip reads "Find game on PCGamingWiki". v1 discards the outcome of the call, so no message appears whether the browser opened or not, although the wording "Opened PCGamingWiki." and "Could not open PCGamingWiki: {0}" exists in the string table
- **Evidence:** `tests/SavegameBunker.Tests/AddGameDialogViewModelTests.cs#L150-L161@v1.0.2`, `src/SavegameBunker/ViewModels/AddGameDialogViewModel.cs#L143-L182@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L309-L325@v1.0.2`, `src/SavegameBunker/Services/WikiUrl.cs#L11-L24@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L247-L252@v1.0.2`
- **v2 coverage:** [BHV-UI-265](ui-shell.md#bhv-ui-265--the-pcgamingwiki-link-of-add-a-game-always-opens-the-search-and-leaves-the-form-as-it-is), [BHV-UI-266](ui-shell.md#bhv-ui-266--only-a-pcgamingwiki-address-is-handed-to-the-browser-and-a-lookup-that-did-not-open-says-so-in-the-dialog) and, for Change save folder, [BHV-UI-267](ui-shell.md#bhv-ui-267--change-save-folder-has-the-pcgamingwiki-link-for-its-game) (plan 08-05, 2026-12-23). Changed: v2 says a refused or failed lookup in the dialog, where v1 said nothing; the control is a link under the save folder in place of a button next to the name; the link always opens the search and never fills the form (owner decision 2026-12-27). Script item UIA-038.

### BHV-UI-044 — The Find games window lists what the scan found
- **Given:** the user pressed Scan and the scan finished
- **When:** the Find games window opens
- **Then:** the header reads "No known games with save data found on this machine." (and the list area shows the same sentence), "1 folder with save data found" or "{0} folders with save data found"; each hit shows the game name, its resolved folder (full path on hover), "1 file" or "{0} files" and the size, with a tick box that starts ticked, because the user unticks what they do not want; All ticks every hit and None clears them; the confirm button reads "Add ({n})" with the count of ticked hits and is disabled at zero; Cancel closes without adding; the window can be resized, and the lines outside the hit list wrap instead of running past the edge
- **Evidence:** `src/SavegameBunker/ViewModels/ScanWindowViewModel.cs#L19-L72@v1.0.2`, `src/SavegameBunker/ViewModels/ScanHitRowViewModel.cs#L17-L41@v1.0.2`, `src/SavegameBunker/Views/ScanWindow.xaml#L1-L159@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L254-L262@v1.0.2`, [known-games-scan.md](known-games-scan.md)
- **v2 coverage:** built in Phase 8: the results dialog with every hit ticked, its size and folder and the counting add button ([BHV-UI-280](ui-shell.md#bhv-ui-280--every-hit-is-offered-ticked-and-add-writes-the-ticked-ones-in-one-write)), the gate in front of the scan ([BHV-UI-283](ui-shell.md#bhv-ui-283--find-games-starts-only-when-it-may-and-a-second-scan-offers-no-added-game-again)). The results are ordered by last played, counted in the heading, with Select all and Select none ([BHV-UI-284](ui-shell.md#bhv-ui-284--the-results-list-the-last-played-game-first-counted-and-every-tick-can-be-set-or-cleared-at-once)); what was left out is told under the list ([BHV-UI-285](ui-shell.md#bhv-ui-285--the-results-name-the-games-left-out-for-a-shared-folder-and-only-count-those-already-in-the-list)); a scan with no new hit shows its own dialog ([BHV-UI-282](ui-shell.md#bhv-ui-282--a-hit-the-list-already-holds-is-not-written-and-a-scan-with-no-hit-offers-no-list)).

### BHV-UI-045 — The Find games window says what it left out
- **Given:** the scan skipped titles because their folder is shared, or because they are already in the games list
- **When:** the Find games window opens
- **Then:** a line reads "1 title skipped: shared folder" or "{0} titles skipped: shared folder", and a line reads "{0} already in your games list"; each line appears only when its count is above zero; the Details button, enabled only while shared titles were skipped, opens and closes a list of the skipped titles' names
- **Evidence:** `src/SavegameBunker/ViewModels/ScanWindowViewModel.cs#L73-L119@v1.0.2`, `src/SavegameBunker/Views/ScanWindow.xaml#L31-L63@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L263-L266@v1.0.2`
- **v2 coverage:** built in Phase 8 ([BHV-UI-285](ui-shell.md#bhv-ui-285--the-results-name-the-games-left-out-for-a-shared-folder-and-only-count-those-already-in-the-list)): the shared games are named in a closed row under the list, without a Details button, and the games already in the list are a count only (D-06).

### BHV-UI-046 — What the status line says around a scan
- **Given:** the user pressed Scan
- **When:** the scan runs and the window closes
- **Then:** the status line reads "Scanning…" while the folders are probed (the window stays usable and no second scan can start); Cancel gives "Scan cancelled."; confirming with nothing ticked gives "Nothing selected — nothing added."; the ticked games are added in one write and appear in name order with the status "Added {0}." (one game) or "Added {0} games."; a pick whose id was taken meanwhile (Refresh or Add game ran during the scan; the comparison ignores letter case and the entry already in the list stays unchanged) is refused by name: "Nothing added — already in your list: {0}." when all are refused, otherwise "{0} Already in your list: {1}." after the added message; a catalog update that started meanwhile gives "The games list is being updated — try again in a moment."; a failed write reports the failure and leaves no half-added rows
- **Evidence:** `tests/SavegameBunker.Tests/MainViewModelTests.cs#L399-L550@v1.0.2`, `src/SavegameBunker/ViewModels/MainViewModel.cs#L1048-L1131@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L267-L272@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L71@v1.0.2`
- **v2 coverage:** built in Phase 8: the status line is gone and the scan has its own dialog ([BHV-UI-279](ui-shell.md#bhv-ui-279--the-scan-shows-its-counts-against-the-whole-table-and-never-queues-up-on-the-ui-thread)); Cancel, a busy queue and a refused write change nothing ([BHV-UI-281](ui-shell.md#bhv-ui-281--cancel-a-failure-and-a-busy-queue-write-nothing-and-closing-the-window-is-never-held-up)); the added games appear with their message ([BHV-UI-280](ui-shell.md#bhv-ui-280--every-hit-is-offered-ticked-and-add-writes-the-ticked-ones-in-one-write)); no second scan starts beside a running one ([BHV-UI-283](ui-shell.md#bhv-ui-283--find-games-starts-only-when-it-may-and-a-second-scan-offers-no-added-game-again)). Games taken meanwhile are named in a dialog ([BHV-UI-286](ui-shell.md#bhv-ui-286--a-pick-taken-meanwhile-is-named-and-a-refused-write-adds-none)), and Cancel on the scanning dialog says "Scan cancelled.".

### BHV-UI-047 — Change a game's save folder in a dialog
- **Given:** the user chose Change save folder in a row's More actions menu
- **When:** the dialog opens
- **Then:** the title reads "Change Save Folder — {0}" with the game's name; the Save Folder field holds the game's current template, with Browse… and the live check of BHV-UI-040; the confirm button reads "Update folder" and is enabled while the field is not blank; a folder that does not exist yet is accepted; Cancel or Escape closes without a change; the game's name and its backups' folder are untouched, only the template changes
- **Evidence:** `src/SavegameBunker/ViewModels/ChangeSaveFolderDialogViewModel.cs#L18-L86@v1.0.2`, `src/SavegameBunker/Views/ChangeSaveFolderDialog.xaml#L1-L46@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L192-L196@v1.0.2`
- **v2 coverage:** revised by APP-07 on 2026-12-18: the v2 dialog is titled "Change save folder for {0}", shows the current folder and its problem, the live check of [BHV-UI-203](ui-shell.md#bhv-ui-203--change-save-folder-shows-what-a-folder-holds-and-refuses-one-that-cannot-be-used) and the button Use this folder, which is off while the folder cannot be used

### BHV-UI-048 — The restore picker lists the backups
- **Given:** the user pressed Restore on a game that has at least one backup
- **When:** the picker opens
- **Then:** the title reads "Restore — {0}" with the game's name; the header reads "1 backup available" or "{0} backups available, newest first"; each row shows a delete button, the archive's size, its time as `yyyy-MM-dd HH:mm` with the relative time after "  ·  ", and the tag "· safety backup" on a safety copy; the Restore button is enabled only while a row is selected and no delete is pending; Cancel or Escape closes the picker without a restore. v2 has no archive kind (OD15), so the safety tag has no source there and the UI script must not expect it
- **Evidence:** `src/SavegameBunker/ViewModels/RestorePickerViewModel.cs#L36-L97@v1.0.2`, `src/SavegameBunker/Views/RestorePickerWindow.xaml#L1-L138@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L305-L312@v1.0.2`, `SPEC.md#ui-v1-minimal@v1.0.2`
- **v2 coverage:** superseded: v2 has no picker window. The Backups card of the detail pane lists the backups newest first, each with a Restore… button (BHV-UI-128, BHV-UI-170) and, since 2026-12-23, a delete button ([BHV-UI-291](ui-shell.md#bhv-ui-291--every-backup-of-the-card-has-its-own-delete-button)); UI acceptance script UIA-032 and UIA-031.

### BHV-UI-049 — Delete one backup from the restore picker
- **Given:** the restore picker is open with two or more backups
- **When:** the user presses a row's delete button
- **Then:** a confirmation reads "Delete this archive permanently? This deletes the ZIP file on disk." with the buttons Delete and Cancel and appears inside the picker window, answerable with a real click while the picker is open (in v1 it first appeared hidden behind the modal picker, a defect fixed by giving the picker its own dialog host); Cancel keeps the archive; Delete removes exactly that file and exactly that row, updates the header count and clears the selection when the deleted row was selected; a failed delete shows the failure in an error dialog and keeps the row (an archive that has vanished since the list was built is a failure, "Archive not found: {path}", never a reported success; an archive held open by another program fails with "The archive could not be deleted — it may be open in another program: {path} ({reason})"; neither crashes the picker, and afterwards Restore and every delete button work again); while a delete is pending every delete button and the Restore button are disabled
- **Evidence:** `.planning/phases/02-audit-follow-ups/02-UAT.md@v1.0.2` items 6 and 8, `tests/SavegameBunker.Tests/RestorePickerViewModelTests.cs#L186-L400@v1.0.2`, `src/SavegameBunker/Services/BackupService.cs#L480-L508@v1.0.2`, `src/SavegameBunker/ViewModels/RestorePickerViewModel.cs#L83-L140@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L191-L213@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L310-L312@v1.0.2`
- **v2 coverage:** covered by the flow since 2026-12-23: the question, the delete and the failure dialog are [BHV-UI-288](ui-shell.md#bhv-ui-288--delete-asks-first-names-the-backup-and-cancel-is-the-default) and [BHV-UI-289](ui-shell.md#bhv-ui-289--a-confirmed-delete-removes-that-one-backup-as-its-own-operation-and-says-so). v2 has no picker window, so the question is asked in the window's one host, and the delete is a queue operation instead of a pending flag (D-05). New in v2: no backup of a game is deleted while a restore of it is unfinished (D-02, [BHV-UI-290](ui-shell.md#bhv-ui-290--nothing-is-deleted-while-a-restore-of-the-game-is-or-may-be-unfinished)). The delete button of each row of the Backups card is [BHV-UI-291](ui-shell.md#bhv-ui-291--every-backup-of-the-card-has-its-own-delete-button).

### BHV-UI-050 — The restore confirmation
- **Given:** a restore has a picked archive and the safety backup step has finished (v1 asks after it; OD13 moves the question ahead of any write in v2)
- **When:** the restore reaches its confirmation
- **Then:** a confirmation with the buttons Restore and Cancel reads "Restore {0} from the backup from {1}?" ("Restore {0} ({1} of {2}) from the backup from {3}?" inside Restore (N)), with the relative age of the archive; then "This will replace everything in {0} with that backup." followed on the next line by "Your current saves were backed up first, just in case." or, when there was nothing to back up, "There were no current saves to back up first — the save folder is empty right now."; and, only when the saves changed after the archive was made, "Warning: the current saves are newer than this backup by {0} — restoring now will undo that play." with the elapsed time worded as "less than a minute", "{n} minutes", "{n} hours" or "{n} days"; the two safety lines and the warning never appear together; Cancel ends the restore with the status "Restore cancelled." and nothing swapped
- **Evidence:** `src/SavegameBunker/ViewModels/GameActions.cs#L163-L228@v1.0.2`, `src/SavegameBunker/Services/ElapsedFormat.cs#L19-L38@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L298-L303@v1.0.2`
- **v2 coverage:** the question is asked before any write (OD13) and defaults to Cancel; its text and buttons are [BHV-UI-170](ui-shell.md#bhv-ui-170--the-restore-question-leads-with-what-is-lost-names-the-backup-and-the-folder-and-enter-presses-cancel) (2026-12-17).

### BHV-UI-051 — The About window
- **Given:** the user pressed About
- **When:** the window opens
- **Then:** a fixed-size window titled "About SavegameBunker" shows the app icon, "SavegameBunker", the tagline "Your save games, safely backed up.", the sentence "SavegameBunker copies your PC game saves to a folder you choose and puts them back with a couple of clicks. No account, nothing to install.", one line "Version {0}  ·  Built {1}  ·  © ArgusLoom" in which a part that is unknown (no version, no build date) is left out together with its separator, a link "Open the user guide" and a Close button that is both the default and the cancel button
- **Evidence:** `src/SavegameBunker/ViewModels/AboutDialogViewModel.cs#L19-L47@v1.0.2`, `src/SavegameBunker/Views/AboutDialog.xaml#L1-L133@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L74-L86@v1.0.2`, `SPEC.md#ui-v1-minimal@v1.0.2`
- **v2 coverage:** revised by APP-10 on 2026-12-18: the v2 About is a dialog of the shell titled "About SavegameBunker" with the app icon at 88 DIP, "SavegameBunker {version}" (the version the title bar shows), "Built {date} · © ArgusLoom" with an unknown part left out, a shorter sentence, the link "Open the log folder" and one default Close button ([BHV-UI-226](ui-shell.md#bhv-ui-226--about-shows-the-product-the-version-the-title-bar-shows-the-build-date-and-the-log-folder-link)), and since 2026-12-23 the link to the user guide ([BHV-UI-297](ui-shell.md#bhv-ui-297--the-user-guide-link-in-about-says-inside-about-what-it-opened)). Since 2026-12-28 the title is the name alone, the version leads the line under it, and the links are "User guide", "Open log folder" and "Copy version". The wording is a draft for owner acceptance.

### BHV-UI-052 — The user guide link in About
- **Given:** the About window is open
- **When:** the user presses "Open the user guide"
- **Then:** the offline guide next to the executable opens in the browser in the language Windows runs in (English or German) with a brief message "Opened the user guide."; when no offline copy exists the same guide on the project's web page opens and the message reads "Opened the online user guide — no offline copy was found next to the SavegameBunker executable."; a failure reads "Could not open the user guide: {0}" in an error dialog; the message and the dialog appear inside the About window, because the window is modal and one in the main window would sit out of reach
- **Evidence:** `src/SavegameBunker/ViewModels/AboutDialogViewModel.cs#L49-L65@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L213-L233@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L291-L307@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L66-L72@v1.0.2`
- **v2 coverage:** covered since 2026-12-23: [BHV-UI-297](ui-shell.md#bhv-ui-297--the-user-guide-link-in-about-says-inside-about-what-it-opened) (the link and what About says) and [BHV-UI-298](ui-shell.md#bhv-ui-298--the-guide-link-starts-the-help-index-beside-the-app-or-an-address-of-the-guide-site-nothing-else) (what is started). v2 words all three outcomes as one line in the dialog, the failure in the error colour, instead of a snackbar or an error dialog.

### BHV-UI-053 — A success is a brief message, not a dialog
- **Given:** an action finished successfully, or a bulk run succeeded with warnings
- **When:** the outcome is reported
- **Then:** the status line takes the text and a brief message titled "SavegameBunker" in the success style shows it for about four seconds and disappears by itself; it needs no click and never blocks the window; when a bulk run carries per-game details, they follow the message as "- " lines; a cancelled action (a cancelled folder picker, a declined restore) writes the status line only and shows no message
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1802-L1829@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L28-L52@v1.0.2`, `.planning/phases/01-bugfixing-refactoring/01-UAT.md@v1.0.2` item 1
- **v2 coverage:** superseded by the snackbar of BHV-UI-149 and BHV-UI-150: six seconds, stopped by the pointer and the focus, dismissed by its button or Esc; UI acceptance script UIA-044.

### BHV-UI-054 — A failure is a blocking dialog
- **Given:** an action failed
- **When:** the failure is reported
- **Then:** the status line takes the text and a dialog titled "SavegameBunker" shows it with one OK button; the dialog is drawn inside the window that raised it (the main window, the restore picker and About each have their own host) and never as a system message box; several failures queue and show one after another, and a dialog that failed to show does not block the ones behind it; a bulk failure lists one "- " line per game; every failed action gives visible feedback, never silence
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L1802-L1829@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L54-L116@v1.0.2`, `SPEC.md#error-handling@v1.0.2`, [no silent failure](../invariants/no-silent-failure.md)
- **v2 coverage:** BHV-UI-148 and BHV-UI-150: a dialog of the shell, drawn inside the window, with the cause and one fix button; UI acceptance script UIA-045.

### BHV-UI-055 — A confirmation asks for one specific act
- **Given:** an action needs the user's agreement
- **When:** the confirmation shows
- **Then:** a dialog titled "SavegameBunker" shows the question with two buttons: one named for the act ("Back up now", "Remove", "Restore", "Delete") and "Cancel"; only the first button agrees; any other way of closing the dialog counts as no; the question is asked in the window that raised it, and the restore picker's own question is not held behind a dialog still waiting in the main window
- **Evidence:** `src/SavegameBunker/Services/DialogService.cs#L118-L158@v1.0.2`, `src/SavegameBunker/Services/DialogService.cs#L191-L213@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L124@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L187@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L311@v1.0.2`
- **v2 coverage:** BHV-UI-249 and BHV-UI-148: the button named for the act agrees, Esc, the close button and the default Cancel do not; UI acceptance script UIA-046.

### BHV-UI-056 — The wording of the startup reminder
- **Given:** the conditions of BHV-UI-024 are met
- **When:** the reminder shows
- **Then:** for one game it reads "'{0}' has changes not backed up yet — back up now?" with the game's name; for several it reads "{0} games have changes not backed up yet — back up now?" with the count; the buttons are "Back up now" and "Cancel"
- **Evidence:** `src/SavegameBunker/ViewModels/MainViewModel.cs#L940-L953@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L121-L125@v1.0.2`
- **v2 coverage:** superseded by APP-11 on 2026-12-17: the v2 reminder is titled "{n} games need a backup", lists every game with the size of its save data in a scrolling box of about six rows, adds "About {size} · {free} free on {drive}" and has the buttons "Back up {n} games" (the accent button) and "Not now" ([BHV-UI-194](ui-shell.md#bhv-ui-194--the-startup-reminder-asks-once-last-and-only-about-games-that-are-still-open)). The wording is a draft for owner acceptance.

### BHV-UI-057 — An unexpected failure is reported and the app stays up
- **Given:** an exception reaches the window's message loop unhandled, or a background task faults and nobody awaited it
- **When:** it happens
- **Then:** the user sees an error dialog "Something went wrong while {0}." where {0} is "carrying out that action" or "finishing something in the background", followed by the innermost error message (or "No further detail was given."), followed by "SavegameBunker is still running. Check that the last thing you did came out the way you expected before carrying on."; the application does not close; before the main window exists the same text shows in a system message box, and a failure while reporting is swallowed; a failure while starting up that nothing else handles shows "Failed to start SavegameBunker:" with the exception's details in a system message box and then exits
- **Evidence:** `src/SavegameBunker/App.xaml.cs#L214-L337@v1.0.2`, `src/SavegameBunker/Services/CrashReport.cs#L16-L47@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L346-L354@v1.0.2`, [no silent failure](../invariants/no-silent-failure.md)
- **v2 coverage:** revised by APP-10 on 2026-12-18: the report is a dialog of the shell titled "Something went wrong" with the same three lines (the activity, the innermost message, that SavegameBunker is still running), a muted sentence about the log and the buttons Open log folder (opens the log folder, leaves the dialog open) and Close ([BHV-UI-227](ui-shell.md#bhv-ui-227--the-unexpected-error-dialog-is-worded-for-the-player-and-its-details-are-in-the-log), [BHV-UI-228](ui-shell.md#bhv-ui-228--every-unexpected-failure-becomes-this-dialog-in-the-order-it-came-and-never-closes-the-app)); the whole exception goes to the log. The owner confirmed the wording on 2026-12-28.

### BHV-UI-061 — The unexpected-failure report is written for the user, not the developer
- **Given:** the report of BHV-UI-057 is shown for any failure, including one with a stack trace
- **When:** the text is composed
- **Then:** it holds no stack frame (no "   at ..." line, no name of a class or method of the code), no exception type name ("Exception" never appears in it), and none of the developer words "null" or "dispatcher"; only the failure's own message, the activity and the reassurance appear; a failure that is not there at all (a missing exception object) is a programming error that the report builder rejects instead of producing a vague text
- **Evidence:** `tests/SavegameBunker.Tests/CrashReportTests.cs#L35-L99@v1.0.2`, `src/SavegameBunker/Services/CrashReport.cs#L16-L47@v1.0.2`, `src/SavegameBunker/Themes/Strings.en.xaml#L351-L354@v1.0.2`
- **v2 coverage:** carried over by APP-10 on 2026-12-18: the same rules hold for the v2 report text, with the activity, the innermost message and the reassurance only ([BHV-UI-227](ui-shell.md#bhv-ui-227--the-unexpected-error-dialog-is-worded-for-the-player-and-its-details-are-in-the-log)).
