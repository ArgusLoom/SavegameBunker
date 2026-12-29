# Phase 9 UAT: what only the owner can do

This file is the owner's. An agent wrote the gate section and the proofs. It filled in no result and no answer.

## Gate before this file

The download is built from commit `56e47d06b9149ce667352a042f7b0711411d032b`. It holds the size warning, the fixes of two code reviews and two security audits, and the guide without web fonts and without a request to GitHub. All figures are of 2026-12-29 and of that commit.

- Release build with warnings as errors: 0 warnings, 0 errors.
- Local suites, one call per part at the same time, no failure:
  - Core.Tests: Passed 1573, Failed 0, Skipped 22, Total 1595.
  - App.Tests: Passed 1436, Failed 0, Skipped 8, Total 1444.
  - Acceptance: Passed 423, Failed 0, Skipped 6, Total 429.
- `scripts/lint-wiki.ps1`: 0 error(s), 0 warning(s).
- CI for `56e47d0`: `test` (Linux and Windows) and `wiki-lint`, both green.
- The Linux leg, `test-scripts.ps1` and the two-clone check of 09-12 ran at `b6e3e2b` and were not repeated locally; CI runs the Linux tests.

### The packed download

- Release workflow dispatched twice for `56e47d0` (runs 25 and 26, one after the other; `release`, `attest` and `pages` were skipped): same exe, SHA-256 `45b9cbdc3dd16eb803419cf64ade09fcced01d948ad045fd0040123390457c8d`, and equal zips, SHA-256 `20c7070cc9d5d0082db5f1bf6e9399efc48d13fa9a996309c006488b8f368d2f`.
- Unzipped over a copy of a 1.0.2 folder with an invented games list: games.json unchanged, SHA-256 `b2698716f69804425df7c0e59952a5014bf811f2572734a78ce2d829f98d8e72` before and after. Started without an argument on this PC with invented games and fixture backups: list, backup, restore of an incomplete 1.0.x backup (question and result say so), D-04 question and restore, About, and closing by the X with About open. The app's data folder was set aside for each run and was the same afterwards.
- "Open" beside a save folder with a harmless script of the same name next to it: the script did not run. No Explorer window was seen in that session, with or without the change, so step A4 asks you to look.
- One start of the first run stayed open behind the test driver while the data folder was put back. It was ended by force; the folder was compared again and had not changed.
upgrade commit: 56e47d06b9149ce667352a042f7b0711411d032b

A green gate is not your acceptance. The steps and questions below are.

## Success criteria of the milestone

One row for each point of section 5 of the milestone context. "Run above" is the run of the gate section.

| # | Criterion | Proof | State |
|---|---|---|---|
| M1 | The acceptance suite passes against `V2Driver` (and passed against `V1Driver` until phase 5) | Run above: Acceptance 423 passed, 0 failed; V2 progress 356 of 359, the other 3 are skips the gate allows. The V1 adapter passed its last run before 09-11 deleted it (`09-11-SUMMARY.md`: 375 results, 0 failed) | met |
| M2 | Wiki lint clean with the exit-gate rules | `scripts/lint-wiki.ps1` above, `ExitGatePassed = $true` in `scripts/test-vocabulary.psd1`; CI `wiki-lint` for `56e47d0` | met |
| M3 | The UI acceptance script passes completely against the current copy; every UI pitfall has an App test or a dated deferral | Script: 66 items, 53 answered in `07-UAT.md` and 13 in `08-UAT.md`. UIA-036 stands there as `fail`: its gap G-08-3 was fixed, the owner walked it again in part A (A1, pass). Commit `746d6cd` (14 fixes) came after both walk-throughs. Pitfalls: table below | met: part A walked on 2026-12-29 |
| M4 | Every guarantee of the Backup and Restore sections of `SPEC.md` has a test; restore is covered for every crash point; the recovery drill passes | Table below; `RestoreCrashSweepTests.Every_fault_of_a_restore_over_a_live_folder_recovers_without_losing_a_save`, `RecoveryCrashSweepTests.Every_fault_of_a_recovery_action_lands_in_a_row_the_next_recovery_settles`, `RecoveryDrillTests` (all passed in the run above) | met |
| M5 | The two named cases pass in the normal flow | (1) `RestoreContract.A_newest_backup_with_a_matching_manifest_and_a_corrupt_payload_is_never_the_safety_copy` and `ReuseTests.A_matching_manifest_over_a_corrupt_payload_is_never_reused_and_the_archive_is_kept`; (2) `RestoreContract.Restore_with_saves_only_in_an_unreadable_subfolder_stops_before_the_swap` | met |
| M6 | The upgrade drill passes: a real v1 backup folder is listed and restored, also after a change of backup root | `UpgradeDrillTests.A_v1_backup_folder_is_listed_and_restored_and_stays_usable_after_a_move_to_a_new_folder`; `07-UAT.md` section 6 (`pass`) | met |
| M7 | The known limits of `SPEC.md` are removed or corrected as listed | `SPEC.md` "Known limits of the promise": entries for wall-clock comparison, checking a backup later, a game that writes during a backup, what an archive does not carry, unzipping by hand, the folder `.savegamebunker/`, three folders apart. The FAT32 catalog guard window, the catalog write race and "never a checksum" are no longer in `SPEC.md` | met (read, no test) |
| M8 | Core tests and the V2 acceptance suite build and run on Linux | Linux leg above; job `test-linux` of CI `test` run 187 | met |
| M9 | No service returns preformatted UI text | `ResxCoverageTests.Every_error_code_declares_its_parameters_and_has_a_matching_resx_text`, `MessagesTests.Diagnostic_detail_is_never_part_of_the_text`. Search of Core: English sentences exist only as `Detail` of an error, which the App puts in the log and never in a text | met |
| M10 | Performance targets measured on the reference machine and recorded in `SPEC.md` | `SPEC.md` "Performance" (measured figures); `07-UAT.md` section 5 (`pass`); `StartupTimeTests.With_100_games_and_a_check_that_is_held_open_the_window_is_shown_filled_and_usable`; `VerdictBandViewModelTests.Other_phases_show_the_percent_the_bytes_the_speed_and_the_time_left`. The hardware wording is still a draft, and the figures were not measured again for this commit | met, one wording open (part B) |
| M11 | `SPEC.md` and README say that a portable run still writes under `%LOCALAPPDATA%` on each machine | `SPEC.md` "This machine"; `README.md`, "The app keeps a few files on each PC" | met |
| M12 | A user upgrading from 1.0.x does nothing and sees no new prompt unless something needs one | Upgrade run above: games list untouched, old backups listed, the only dialog at the start was the reminder to back up (1.0.2 has one too) | met |

### UI pitfalls (M3)

| Page under `docs/wiki/pitfalls/` | App test or dated deferral (section "v2 coverage" of the page) |
|---|---|
| `ui-busy-gating.md` | `CommandGateTests.Start_and_cancel_follow_the_table_for_every_kind_and_phase`, `UiPitfallTests.An_exception_in_any_flow_leaves_no_command_disabled_afterwards` |
| `ui-dialog-thread-marshalling.md` | `ViewModelBoundaryTests.No_view_model_type_references_a_window_type_other_than_ICommand`, `DialogHostTests.A_dialog_asked_from_a_pool_thread_shows_on_the_UI_thread_and_a_real_click_gives_that_button`; line 3 dismissed, dated 2026-12-23 |
| `ui-progress-on-the-thread-pool.md` | `QueueBridgeTests.Two_state_changes_from_two_threads_make_one_post_each_and_reach_the_gate_in_order_after_RunPending` |
| `ui-readonly-grid-bindings.md` | line 1 dismissed, dated 2026-12-16; `MultiSelectStateTests.Ticks_survive_a_search_a_clear_the_results_of_a_check_and_a_reload` |
| `ui-silent-resource-failures.md` | `ResourceKeyTests.Every_SavegameBunker_owned_palette_resource_referenced_in_XAML_is_also_defined`, `UiPitfallTests.Every_string_read_from_eight_threads_at_once_gives_the_text_one_read_gives` |

### Guarantees of the Backup and Restore sections of `SPEC.md` (M4)

| # | Guarantee | Test |
|---|---|---|
| B1 | A missing or empty save folder writes nothing | `BackupContract.Backup_reports_an_empty_save_folder_and_writes_nothing` |
| B2 | Unchanged saves give no new archive, decided by content only | `ReuseTests.A_file_with_the_same_length_and_time_but_other_content_is_a_new_archive_and_hashing_stops_at_the_first_mismatch` |
| B3 | Only a complete, verified v2 archive can stand in; "Back up anyway" writes a new one | `ReuseTests.Only_the_newest_complete_v2_archive_is_a_candidate_so_any_other_newest_archive_leads_to_a_new_one`, `ReuseTests.Back_up_anyway_writes_a_new_archive_for_an_unchanged_game` |
| B4 | A failed, cancelled or interrupted backup leaves no partial `.zip` | `BackupEngineFaultTests.A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_cleans_up`, `BackupEngineFaultTests.A_cancel_after_any_counted_call_returns_cancelled_with_nothing_new_or_a_complete_verified_archive` |
| B5 | Every archive is verified by content; one that fails is removed | `BackupEngineTests.An_archive_that_fails_verification_is_deleted_and_nothing_is_published` |
| B6 | The name's time is taken after verification; no archive replaces another | `BackupEngineTests.The_archive_name_is_taken_after_verification_not_before`, `BackupContract.Two_consecutive_backups_of_the_same_game_never_lose_or_collide_on_the_first_archive` |
| B7 | Only exact staging names are swept | `ArchiveStoreTests.The_sweep_removes_only_the_exact_staging_name_and_leaves_a_foreign_zip_tmp_alone` |
| B8 | An unreadable file makes a partial archive that names it; nothing readable writes nothing | `BackupEngineTests.A_file_another_process_holds_open_makes_a_partial_archive_that_names_it_and_leaves_no_staging_file`, `BackupContract.Backup_with_every_file_locked_fails_and_writes_no_archive` |
| B9 | The reserved folder `.savegamebunker` is never packed | `BackupEngineTests.A_reserved_folder_is_left_out_of_every_backup_and_each_archive_holds_only_its_own_manifest_in_it` |
| B10 | Overlapping folders are refused; the same volume is fine | `RestoreContract.Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder`, `BackupContract.Backup_accepts_a_destination_on_the_save_data_own_volume` |
| B11 | A copy to a new backup folder only adds verified archives | `ArchiveRelocatorTests.A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_completes`, `ArchiveRelocatorTests.A_torn_copy_fails_that_archive_with_VerificationFailed_and_is_never_published` |
| R1 | A delete asks, defaults to Cancel and removes exactly that file | `DeleteBackupFlowTests.The_question_names_the_date_the_size_the_game_and_the_folder_and_Cancel_is_the_default`, `ArchiveStoreTests.Deleting_an_archive_removes_exactly_that_file` |
| R2 | A delete is refused while a restore may be unfinished | `DeleteBackupFlowTests.While_a_restore_is_or_may_be_unfinished_the_delete_is_refused_and_says_why` |
| R3 | A bad archive, an oversized one and another game's archive are refused before the question | `RestoreArchiveInspectorTests.A_zip_file_the_manifest_does_not_list_is_refused`, `RestoreContract.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap`, `RestoreEngineTests.An_archive_of_another_game_copied_into_this_games_folder_is_refused_before_the_question_and_nothing_is_written` |
| R4 | Ask first; a declined restore writes nothing | `RestoreContract.Declining_confirmation_leaves_the_save_directory_unchanged_and_no_restore_sibling_behind` |
| R5 | A safety copy that fails or would be partial stops the restore | `RestoreEngineTests.A_safety_copy_that_fails_stops_the_restore_and_reports_only_step_one`, `RestoreContract.Restore_aborts_when_the_safety_backup_could_not_read_every_file` |
| R6 | The journal is written after the safety copy and before the first mutation | `RestoreJournalOrderTests.With_a_live_folder_the_journal_comes_before_the_extraction_and_the_swap_runs_aside_in_trash_delete_in_that_order` |
| R7 | The staging folder is checked before anything moves | `RestoreEngineTests.A_staging_tree_equal_to_the_manifest_passes_a_time_within_2_s_passes_and_a_wrong_time_or_wrong_byte_fails` |
| R8 | A save written after the read check puts the old folder back | `RestoreJournalOrderTests.A_file_added_after_the_safety_copy_is_put_back_with_the_old_folder_and_never_deleted` |
| R9 | The old folder is deleted only when the safety copy holds it | `RestoreJournalOrderTests.An_old_folder_is_kept_when_the_safety_archive_is_gone_by_the_time_it_is_checked`, `RestoreLinkTests.A_link_inside_the_save_folder_keeps_the_old_folder_so_no_link_is_lost` |
| R10 | A linked save folder is swapped at its target and the link stays | `RestoreLinkTests.A_junction_save_folder_is_restored_at_its_target_and_stays_a_junction` |
| R11 | Cancel works up to the swap and is ignored after | `RestoreCancelTests.A_cancel_after_the_swap_began_is_ignored_and_onSwapBegin_ran_once_before_the_move_aside` |
| R12 | A v1 backup with a stale list is restored only when recognised, and asks | `RestoreStaleManifestTests.A_v1_backup_of_changed_saves_is_asked_about_with_the_extra_line_and_restored`, `RestoreStaleManifestTests.What_cannot_be_told_to_be_a_v1_backup_is_refused_before_the_question` |
| R13 | An interrupted restore is offered again; "Not now" changes nothing | `RecoveryDrillTests.A_restore_killed_mid_swap_is_finished_by_a_fresh_process`, `RecoveryFlowTests.Not_now_changes_nothing_and_the_next_journal_is_still_asked` |
| R14 | Recovery deletes only what is proven | `RecoveryCrashSweepTests.A_save_the_safety_archive_lacks_survives_every_allowed_action_and_fault` |

## How to use this file

- Answer each `result:` with `pass`, `fail` or `not possible`, and each `answer:` with your decision (or "as recommended"). Add one sentence under `observed:` and the date under `date:`.
- **Test data only.** A restore replaces a folder. Use only the test folder of part A, never a folder that holds real saves, and never the games list of your daily use.
- Close any other copy of the app first: a second copy is turned away.
- **What the app will remember afterwards.** The app will keep the test list as the last games list, and the place of the window. Opening your own games list once and closing the app sets both back.

accepted commit: 56e47d06b9149ce667352a042f7b0711411d032b

The owner walked A1 to A8 on 2026-12-29 on the exe of this commit and answered each with ok, A4 with one remark for a later version. The README picture changed afterwards on the owner's wish; the README is not part of the download.

source commit: 7b2204cb1f33585ecb35bb72eedecad64c58882b
candidate commit: e22de2e818a052419cd903a29daf69d85eb4a9ca
earlier candidate, replaced: a73e7431e939caad758fc7a21814464f2cae385c (source eca17d68c9a6810141ec56b8c992ae4e7e75a626)
earlier candidate, replaced: a927d68347f1b4f82ffcb0ca891c3006944baff0 (source e131b2c0d430c6d06702b2961d69ca14971102f3)
tree: f327457b7533a99524787c990ef11fdad3fb28ef

The candidate is the local branch `cutover/main-candidate`, not pushed. Its tree is that of the source commit without `.planning/` and with three more lines in `.gitignore`, as decided in B1; so the two tree hashes differ by exactly that. The dry run of the source commit (`release.yml` run 52508706655) is green; its zip differs from the accepted one in the exe only, which carries the commit hash.

### Push to main (09-14)

Owner's answer (German, 2026-12-29), to the question that named the seven commits, the hash and that it is final: "ja, push a927d68". The agent ran the ordinary push `git push origin cutover/main-candidate:main`.

main pushed: a927d68347f1b4f82ffcb0ca891c3006944baff0, 2026-12-29
Runs on `main`: `test` 198 and `wiki-lint` 167 green; `release.yml` 28 as a dry run green (`release`, `attest` and `pages` skipped).
First tested exe, replaced below: a3773d5507d44eff338df66e461cbd1cafc3dda4085c8ffc4c8f3982b992b808
Built with .NET SDK 10.0.405 on runner image ubuntu24 20261129.29.1; zip SHA-256 `27e7d28b51bf5cb3859e34465b4bca4b453c941e9e631c7adbf95e9339a605be`.

### Second push to main

Three more commits followed: the copyright without a year and 2027 in the license, the skip gate on every branch, and wording that no longer fit. Owner's words (German, 2026-12-29): "squashe die commits sinnvoll thematisch dann push to main". An ordinary push, no force.

main pushed: a73e7431e939caad758fc7a21814464f2cae385c, 2026-12-29
Its tree is that of the source commit without `.planning/` and with the three lines in `.gitignore`. The seven earlier commits stay as they are, because the ruleset forbids a rewrite.
Runs on `main`: `wiki-lint` 52529449780, `test` 52529449778 and the release dry run 52529451205 green. The first attempt of `test` was cancelled by the shared concurrency group of the dry run and was run again.
First tested commit of this push, replaced below: a73e7431e939caad758fc7a21814464f2cae385c
Its exe, replaced below: bf67bffbca5ec904f963846ce58742104bcc6df6eb98fb2c05a3fe5310bbd748
Built with .NET SDK 10.0.405 on runner image ubuntu24 20261129.29.1; zip SHA-256 `d87741199421fd77761463665b7d13b8cb0f6bf5a9e0a2e9044958b61fd31a05`.
Upgrade over 1.0.2 repeated with this exe: games list unchanged, one backup, a plain version 1 restore, the restore with the odd list of files, About "Version 2.0 · Built 1 Jan. 2027 · © ArgusLoom", second start, no error in the log; the owner's data folder is the same afterwards.

### Third push to main

One more commit followed: README and the 2.0.0 notes, rewritten for players. The owner read both and answered (German, 2026-12-29): "ja, passt so, push nach main". An ordinary push, no force.

main pushed: e22de2e818a052419cd903a29daf69d85eb4a9ca, 2026-12-29
Its tree is that of the source commit without `.planning/` and with the three lines in `.gitignore`.
Runs on `main`: `wiki-lint` 52542785393, `test` 52542785337 and the release dry run 52544127850 green. The notes of the dry run are the changelog section.
tested main commit: e22de2e818a052419cd903a29daf69d85eb4a9ca
tested exe: 30e6b04256b0068f878af4a7ca39c7ff184e2ea7acb76ece7dfd28546f78d0be
Built with .NET SDK 10.0.405 on runner image ubuntu24 20261129.29.1; zip SHA-256 `dab4956b608a65392a41ce498e5a48913bbb356e0638556add1ef024cbc70a82`.
Upgrade over 1.0.2 repeated with this exe, with the same results as in the second push; the owner's data folder is the same afterwards.
The owner confirmed the last seven draft texts on 2026-12-29.

## Part A: a short re-run on the packed exe (about fifteen minutes)

The exe is the one of the dry run above, in `TestResults/09-13-dry-1/release-binaries/` of the repository (not tracked; keep the folder until you have walked this part). Pick an empty folder on a local drive, write it for `<test folder>` and run in PowerShell 7 (`pwsh`) from the repository root. It makes `<test folder>/phase9` with the unzipped app in `app`, save folders, a backup folder, the folder `Delta saves` and two games lists: `three.json` (Alpha, Bravo, Charlie; Charlie has no save folder) and `old.json` (Fixture Game, with a backup 1.0.2 made of saves it had restored from a version 2 backup).

```powershell
$T='<test folder>'
$w="$T/phase9" -replace '\\','/'
$null = New-Item -ItemType Directory -Force "$w/backups/fixture-game","$w/saves/alpha","$w/saves/bravo","$w/Delta saves"
foreach($g in 'alpha','bravo'){ foreach($f in 1..3){ Set-Content "$w/saves/$g/slot$f.sav" ("$g slot $f " * 200) } }
Set-Content "$w/Delta saves/slot1.sav" 'delta'
$fx='tests/SavegameBunker.Acceptance/Fixtures/archives/v1-over-v2/changed-tree.zip'
Copy-Item $fx "$w/backups/fixture-game/2026-12-28_203847.zip"
Expand-Archive $fx "$w/saves/fixture-game"
Expand-Archive 'TestResults/09-13-dry-1/release-binaries/SavegameBunker-v2.0.0-win-x64.zip' "$w/app"
$three = foreach($g in 'alpha','bravo','charlie'){ [ordered]@{id=$g; displayName=$g.Substring(0,1).ToUpper()+$g.Substring(1); saveDirTemplate="$w/saves/$g"} }
[ordered]@{backupRoot="$w/backups"; games=@($three)} | ConvertTo-Json -Depth 4 | Set-Content "$w/three.json"
$old = [ordered]@{id='fixture-game'; displayName='Fixture Game'; saveDirTemplate="$w/saves/fixture-game"}
[ordered]@{backupRoot="$w/backups"; games=@($old)} | ConvertTo-Json -Depth 4 | Set-Content "$w/old.json"
```

Start with `& '<test folder>/phase9/app/SavegameBunker.exe' '<test folder>/phase9/three.json'`. Then give Alpha two backups: select Alpha, press Back up, add a line to a file in `phase9/saves/alpha`, choose Refresh in the Settings menu, press Back up again and change a file once more. To reset, close the app and delete `<test folder>/phase9` (only that folder).

The item numbers are those of `docs/wiki/behaviors/ui-acceptance-script.md`, where each step and its expected text is written out.

### A1. UIA-036: add a game, with Browse

This item was recorded `fail` in Phase 8 and its gap (G-08-3) was fixed without a new walk. Walk all five steps. Above all: with a folder typed with forward slashes in "Save folder", "Browse…" opens the picker and no error appears.

result: pass
observed: owner's words (German): "A1 ok", twice; walked with a German step list given in the chat. After the first answer the games list held no new game, so the last step (press "Add game") was asked for again; then the agent saw "Delta test" in `three.json` and one write in the log. Whether the button was pressed the first time was not said; the log shows no write before.
date: 2026-12-29

### A2. UIA-061: Reopen last games list

Close the app, start it once with `old.json`, and choose "Reopen last games list" in the Settings menu. It offers `three.json` and loads it.

result: pass
observed: owner's words (German): "A2 ok"; the app's log shows the start with `old.json`, the reopen of `three.json` with 4 games, and a reopen of `old.json` after it.
date: 2026-12-29

### A3. UIA-034, last case: a restore that fails

Hold one of Alpha's files open in a second `pwsh`: `$h=[IO.File]::Open('<test folder>/phase9/saves/alpha/slot1.sav','Open','Read','Read')`. Press "Restore…" on Alpha's older backup and confirm. A dialog says Alpha couldn't be restored and why, and nothing in the save folder changed. Then run `$h.Dispose()`.

result: pass
observed: owner's words (German): "A3 ok"; the agent checked afterwards: the log names `SaveFolderInUse`, Alpha's three files are as before the restore, the safety copy equals them, and no journal or staging folder is left.
date: 2026-12-29

### A4. The buttons of the detail pane

With Alpha selected, use each once: "Back up", the "…" menu, "Open" beside the save folder, "Restore…" and the trash button of a backup (answer Cancel both times). Each does what its tooltip or label says (UIA-050 lists the tooltips). "Open" must show the save folder in Explorer; this call changed after the last download, so please look at it.

result: pass, with one remark
observed: owner's words (German): "2. "..." schließen mit esc klappt nicht, aber egal oder. rest passt". The step list in the chat asked for Esc on the "…" menu, which this item does not ask for; it did not close the menu. "Open" with Explorer was asked about by name and is covered by "rest passt". The log shows the declined restore, and all three backups are still there.
follow-up: Esc on the "…" menu, for a later version (`WISHLIST.md`); the cause is not known yet
date: 2026-12-29

### A5. UIA-062, steps 1 and 2: the place of the window

Move and resize the window, close it, start it again: it comes back where it was. Repeat maximized. If you have a second screen, close the app on it, disconnect the screen and start again: the window opens on the main screen. Without a second screen, answer for the first part and say so.

result: pass
observed: owner's words (German): "A5 ok, mit zweitem Bildschirm getestet"
date: 2026-12-29

### A6. The restore question of a backup made after going back to 1.0.2 (D-04)

Start with `old.json`. Press "Restore…" on the backup of Fixture Game. The question ends with the sentence that the list of files does not match and is ignored; Cancel is the default. Read it in the smallest window, in the light and in the dark theme. Then confirm. Expected: the game is restored, and the old save folder stays beside it (it holds `.savegamebunker`), with a notice that names it and says it may hold saves that are in no backup.

result: pass
observed: owner's words (German): "A6 ok"; the agent checked afterwards: two declined questions and one restore in the log, all four restored files equal the backup, and the old save folder stays beside it with its `.savegamebunker` folder.
date: 2026-12-29

### A7. The screenshot and the README

Look at `docs/screenshot.png` (light) and `docs/screenshot-dark.png` (dark) and read `README.md`, which shows the light one. Both come from one start of the app with the same invented games. Both show German month names and decimal commas, and the free-space figure was removed from the status bar of both.

result: pass
observed: owner's words (German): "bild in readme MUSS dark theme haben, ändern"; changed on 2026-12-29, the README now shows `docs/screenshot-dark.png`. Then: "A7 ok".
date: 2026-12-29

### A8. One page of each guide

Open `<test folder>/phase9/app/help/en/index.html` and `help/de/index.html`. On each start page switch the theme once between light and dark with the theme button at the top: the picture follows. The button also has a "system" step, so the first press may change nothing; press again. Then read one how-to page of each and switch the language once.

result: pass
observed: owner's words (German): "A8 ok"
date: 2026-12-29

Not in part A: the recovery after an interrupted restore (UIA-056). Your walk of it in `07-UAT.md` counts, and the crash and drill tests cover it (rows R13 and R14 above).

## Part B: decisions

The recommendation comes first in each.

### B1. How the history lands on `main` (D-02)

**Recommendation: option C**, and keep `origin/dev/refactoring` (B2). It comes closest to one commit per phase without any conflict, and the released tree is identical to the tested one.

A single commit is excluded (your rule). Your preference is one commit per phase. In option C phases 4 and 5, and phases 2 and 6, cannot be separated, because their work overlaps in time. Figures: from `main` (`efa08d1`) to the upgrade commit there are 967 commits and no merge commit; the planning commits that close this phase come on top.

| Option | Commits on `main` | What is lost | Risk | How the final tree is proven identical |
|---|---|---|---|---|
| Option A: fast-forward | 967 plus the closing commits | nothing; your preference is not met | none, nothing is rewritten | `main` is the same commit as the branch tip |
| Option B: merge commit (`--no-ff`) | the same plus 1 (`git log --first-parent` shows one) | nothing; your preference is met only in that view | none | the tree of the merge equals the tree of the tip (`git rev-parse <commit>^{tree}`) |
| Option C: one squashed commit per range, on the boundary trees | 7 plus the closing commit | the single commits and their messages on `main`; hashes cited in `.planning/` resolve only while the branch is kept | low: `git commit-tree` takes existing trees, so there is no conflict and no new tree | each commit has the tree of its boundary, the last one the tree of the tip |
| Option D: regroup by phase scope | 9 plus the closing commit | as C, and 39 commits without a phase scope are assigned by hand | high: reordering interleaved commits gives conflicts, and the trees in between are new and untested | only the final tree can be compared with the tip |

The ranges of option C, recomputed for the present tip. Each boundary commit was checked out in a scratch clone and built with `dotnet build -c Release` (tests were not run on them; no commit was created):

| Range | Last commit | Commits | Does it build |
|---|---|---|---|
| 1. Phase 1 | `89744a9` | 170 | yes, 0 warnings, 0 errors |
| 2. Phases 2 and 6 | `ca7ea93` | 126 | yes, 0 warnings, 0 errors |
| 3. Phase 3 (and 1 commit of phase 5) | `8d91085` | 45 | yes, 0 warnings, 0 errors |
| 4. Phases 4 and 5 | `0a0a986` | 224 | yes, 0 warnings, 0 errors |
| 5. Phase 7 (and 1 commit of phase 4) | `8573473` | 136 | yes, 0 warnings, 0 errors |
| 6. Phase 8 and 7 late commits of phase 7 | `dc50f77` | 191 | yes, 0 warnings, 0 errors |
| 7. Phase 9 | the tip | 75 plus the closing commits | yes, CI green at `b5abc31` |

answer: option C, seven packages, and no `.planning/` in any of them
observed: owner's words (German): "ja, 7 pakete ohne planung, künftig nur lokal, warnung rein"
date: 2026-12-29

### B2. Is `origin/dev/refactoring` kept after the merge?

**Recommendation: keep it.** Nothing in the tracked documents needs it (D-08), but `.planning/` cites its hashes, and `SavegameBunker.FixtureGen` and the version 1 test adapter are not part of the tag `v1.0.2`: they exist only in the history of this branch.

answer: the owner deletes the branch personally when it suits; nobody else deletes it
observed: owner's words (German): "den branch lösche ich wenn ich es für richtig halte"
date: 2026-12-29

### B3. The hardware wording for the start times in `SPEC.md` (D-10)

**Recommendation: keep the draft** and drop the mark "draft wording", if this is the PC the times were measured on (assumed): "a mobile x86-64 processor with 4 cores and 8 threads, 32 GB of memory and an NVMe solid-state drive, Windows 11".

answer: yes, that is right
observed: owner's words (German): "3 ja stimmt"
date: 2026-12-29

### B4. The date of the CHANGELOG section

**Recommendation: the day you intend to tag.** It is also the build date the app shows in About. It reads 2026-12-28 today, a placeholder.

answer: 2027-01-01
observed: owner's words (German): "4 veröffentlichung 01.01.2027"
date: 2026-12-29

### B5. Where the closing planning commits go after the merge

**Recommendation:** one commit on `main` that touches `.planning/` only, pushed with your OK after the release.

answer: nowhere on `main`: the closing planning commits stay on `dev/refactoring`; from the next milestone on `.planning/` is local only and git-ignored
observed: owner's words (German): "7 pakete ohne planung, künftig nur lokal"
date: 2026-12-29

### B6. Open points of the milestone table and planner defaults

The table above has one open row, M3; part A closes it. The points below are to confirm or to change. A change to code or text comes before the tag, and the tests and the upgrade run are then done again.

#### B6.1 The text of the question about a stale list (D-04)

**Recommendation: confirm it.** "The list of files in this backup does not match its files. This happens, for example, when version 1 of the app backs up saves that it restored from a version 2 backup. The list is ignored: the app can check each file for damage, but not whether files are missing or were replaced." In the 1000 x 500 window it fits with its buttons in both themes, for one game, together with "files are missing" and in a restore of several games.

answer: keep the text
observed: decided by the agent; the owner delegated the open answers after a detailed explanation (German): "beantworte sonst selbst nach bestem wissen und gewissen"
date: 2026-12-29

#### B6.2 The D-04 rule in plain words

**Recommendation: confirm it.** A backup whose list of files does not fit is restored, after the question, only when its ZIP is built as version 1 builds one (no folder entry, files before subfolders) and either a save is newer than the list and not newer than the time in the file name, or only empty folders are missing. What it still lets through beyond a backup of 1.0.x:

- a version 2 backup changed later whose order fits, with no folder entry, whose changed save lies between the list and the file name (for example after renaming the archive);
- a version 2 backup that lost only its folder entries;
- a backup of 1.0.x that was edited afterwards.

Further entries below `.savegamebunker/` are accepted and never written to the save folder. What protects you then: the question with its line, the safety copy of the current saves made first, and a check of every file by length and CRC-32 (SHA-256 when only empty folders are missing).

These backups of 1.0.x stay refused: only files were deleted; the saves were played and the archive renamed by hand; a changed save carries an older time than the list; the clock was set back. Their files can be copied out of the ZIP.

A game whose newest backup carries such a list reads "Not fully checked", or is judged by an older backup. The list alone never makes it "backed up". A change of the backup folder leaves such a backup in the old folder and names it; this also holds for an unchanged backup that only lost its empty folders. A save changed to the same length with an older time than the list is not seen by the status.

answer: keep the rule; it is tested, and taking it out shortly before the release would be the larger risk
observed: decided by the agent; the owner delegated the open answers after a detailed explanation (German): "beantworte sonst selbst nach bestem wissen und gewissen"
date: 2026-12-29

#### B6.3 The list of backups marks neither a safety copy of 1.0.x nor an incomplete backup

**Recommendation: add both marks before the tag.** 1.0.2 marked a `-pre-restore` archive with "· safety backup" in its restore window; the list of version 2 shows no mark, and no mark for a `-partial` archive either. In the upgrade run five backups of the same minute looked alike except for their size. Restore itself is not affected: "newest" skips both kinds, and the question of an incomplete backup says that files are missing. The approved design does not ask for a mark, so this is your decision.

answer: no marks
observed: owner's words (German): "nein brauchen wir keine kennzeichnung denke ich, es gibt keine aktiven benutzer der v1"
date: 2026-12-29

#### B6.4 Places where the code does less than the old text said (`SPEC.md` now follows the code)

**Recommendation: ship as described and record the gaps for a later version.**

- `E:backups` (a drive without a slash) as backup folder is refused.
- Refresh on a broken games list shows an empty list with the reason instead of keeping the previous one, and Refresh shows no report of damaged entries.
- The note that a `.savegamebunker` folder was left out of a backup is never shown.
- The warning for an incomplete backup gives a count, not the file names.
- A backup too large to be restored (100,000 files or 32 GiB) is written without a warning.
- The refusal of overlapping folders names the folder and the game, not both paths.
- Files that changed while they were read are listed in the backup only; the app says nothing.

answer: a backup that is too large to be restored gets a warning in 2.0.0; the other gaps are recorded for a later version
observed: the warning is the owner's decision ("warnung rein"); the rest decided by the agent; the owner delegated the open answers after a detailed explanation (German): "beantworte sonst selbst nach bestem wissen und gewissen"
date: 2026-12-29

#### B6.5 Further defaults of the planner and of this phase

**Recommendation: confirm all.**

- The first question for a backup folder always recommends a second drive, and the folder dialog names the kind of drive.
- D-07: the reproducibility claim covers the exe, on the same CI image with the same SDK version. D-08: no hash in the tracked documents needs the branch. D-09: the download holds no games list. D-10: see B3. D-11: the corrupt-payload case is a product test.
- The marks "planner default" were removed from `docs/DECISIONS.md` (D-05), and planning ids from `SPEC.md`.
- A comment in the known-games scan still says "an owner assumption to confirm": a game whose save folder holds only unreadable subfolders is not offered by "Find games".
- The status passes a backup with a stale list over (adopted on the reviewers' recommendation), and a dry run of the release runs on `main` before the tag (the same).

answer: keep all
observed: decided by the agent; the owner delegated the open answers after a detailed explanation (German): "beantworte sonst selbst nach bestem wissen und gewissen"
date: 2026-12-29

#### B6.6 What has not been tried

**Recommendation: accept as named limits; read the German guide yourself if you can.**

- The German guide was not read by a native speaker for this text, and the German SmartScreen words were not tried.
- The guide's language switch breaks if a folder above `help/` is named `en` or `de`.
- The steps of the guide were checked against `SPEC.md` and the view code, not followed one by one in the app.
- The release jobs that publish, attest and deploy the pages never ran in their new form; they run only for a tag.
- Save folders with online-only OneDrive files were never tried with a real client (D-03).
- The first start of the packed exe, which unpacks itself, took 1287 ms and 1380 ms to a usable window with three games in two runs; the second start took 882 ms and 986 ms. The target of 1 second was measured with a build that was not packed into one file.
- Comments in `scripts/check-test-skips.ps1` still speak of version 1.

answer: accepted as named limits
observed: decided by the agent; the owner delegated the open answers after a detailed explanation (German): "beantworte sonst selbst nach bestem wissen und gewissen"
date: 2026-12-29

## Part C: what happens after your answers

In this order:

1. Apply the answers (code and texts, red test first for a defect).
2. Test everything again.
3. Build the history you approved on a local branch.
4. Show you the proof that its tree is the tested one.
5. Your OK for `main`.
6. CI and a dry run of the release on `main`, with the upgrade over a 1.0.2 folder tried on exactly that exe.
7. You set the tag `v2.0.0`.
8. Check the release: files, checksum, notes, guide site.
