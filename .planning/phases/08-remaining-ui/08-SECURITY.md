---
phase: "8"
slug: "remaining-ui"
status: verified
threats_open: 0
asvs_level: 1
created: "2026-12-28"
---

# Phase 8 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail. Trust boundaries are defined in each plan's `<threat_model>`.

## Threat Register

ASVS level 1: each mitigation was looked up in the code, or in the named test, which runs in CI. T-08-SC stands in every plan and is listed once.

| Threat ID | Category | Component | Severity | Disposition | Mitigation found | Status |
|---|---|---|---|---|---|---|
| T-08-01 | Tampering | a new save folder overlapping the backups | high | mitigate | `AddGameFlowTests.A_folder_that_overlaps_the_backup_folder_names_it_and_keeps_Add_game_off`; `ShellEngine.ProbeSaveFolderAsync` | closed |
| T-08-02 | Tampering | a duplicate id sharing an archive folder | high | mitigate | `AddGameFlowTests.The_same_game_added_a_second_time_is_refused_and_no_second_entry_is_written`, `A_name_the_list_gained_while_the_dialog_was_open_is_not_added_and_says_so` | closed |
| T-08-03 | Tampering | a name used as a format string | medium | mitigate | every `Format` helper takes a `Strings.resx` template and passes names as arguments; no other `string.Format` in the view models | closed |
| T-08-04 | Repudiation | a refused write looking like success | medium | mitigate | `AddGameFlowTests.A_games_list_changed_outside_while_the_dialog_is_open_is_not_overwritten_and_asks_to_add_the_game_again` | closed |
| T-08-05 | Denial of service | a share that stalls the live check | medium | mitigate | `FolderChoiceViewModel` checks in `Task.Run` behind a generation guard; `AddGameFlowTests.The_answer_for_an_earlier_folder_never_shows_for_a_later_one`, `Closing_the_dialog_stops_the_check_that_still_walks_the_folder` | closed |
| T-08-06 | Elevation of privilege | `ShellPlatform.OpenHttps` starting a non-web target | high | mitigate | `ShellPlatform.OpenHttps` asks `WikiUrl.IsAllowed`; `WikiButtonTests.The_platform_refuses_an_address_outside_PCGamingWiki` | closed |
| T-08-07 | Tampering | a name breaking out of the search parameter | medium | mitigate | `Uri.EscapeDataString` in `WikiUrl.ForGame`; `WikiButtonTests.Any_other_name_opens_the_search_for_the_trimmed_name_once_and_says_nothing` | closed |
| T-08-08 | Denial of service | probing 1015 folders on the UI thread | medium | mitigate | `AddGameFlowTests.This_PC_is_asked_once_per_dialog_off_the_UI_thread_and_the_list_ranks_without_it_until_then` | closed |
| T-08-09 | Information disclosure | the typed name sent to PCGamingWiki | low | accept | The typed name goes to PCGamingWiki only when the player presses the link. Since 2026-12-28 this also holds for known games (owner decision). | closed |
| T-08-10 | Tampering | a dropped payload that is not one folder | medium | mitigate | `DropFolderTests.Anything_but_one_existing_folder_is_refused` | closed |
| T-08-11 | Denial of service | a dragged network folder stalling the UI thread | medium | mitigate | `DropTargetTests.The_folder_check_does_not_run_on_the_window_thread` | closed |
| T-08-12 | Tampering | Remove deleting saves or archives | high | mitigate | `ShellTracerTests.Removing_a_game_changes_the_games_list_and_not_one_byte_of_its_saves_and_backups` | closed |
| T-08-13 | Repudiation | a removal the player did not mean | medium | mitigate | `RemoveGameFlowTests.The_question_names_the_game_and_both_folders_and_Cancel_is_the_default` | closed |
| T-08-14 | Tampering | a hit overlapping the backup folder | high | mitigate | `FindGamesFlowTests.A_pick_that_overlaps_the_backup_folder_is_left_out_and_named_and_the_others_are_added` | closed |
| T-08-15 | Tampering | a hit whose id is already in the list | high | mitigate | `FindGamesFlowTests.A_hit_whose_id_or_folder_the_list_holds_already_is_not_written` | closed |
| T-08-16 | Denial of service | a long scan holding the window | medium | mitigate | `FindGamesFlowTests.Cancel_stops_the_scan_and_writes_nothing` | closed |
| T-08-17 | Information disclosure | resolved profile paths in the results | low | accept | Paths are shown on the own screen only. | closed |
| T-08-18 | Tampering | a pick written twice after a change meanwhile | high | mitigate | `FindGamesFlowTests.A_pick_taken_meanwhile_is_not_written_again_and_is_named` | closed |
| T-08-19 | Tampering | half a set of picks written | medium | mitigate | `FindGamesFlowTests.A_refused_write_adds_none_of_the_picks_and_the_dialog_says_why` | closed |
| T-08-20 | Information disclosure | names of games already in the list shown again | low | accept | A count only (D-06), confirmed by the owner in UAT 19. | closed |
| T-08-21 | Tampering | deleting the safety copy of an unfinished restore | high | mitigate | `DeleteBackupFlowTests.While_a_restore_is_or_may_be_unfinished_the_delete_is_refused_and_says_why`, `A_journal_that_appears_after_the_question_stops_the_operation_before_the_delete`; seen by the owner (UAT 15) | closed |
| T-08-22 | Tampering | deleting a file that is not a listed archive of the game | high | mitigate | `DeleteBackupFlowTests.A_path_the_listing_of_the_game_does_not_hold_is_not_found_and_nothing_is_deleted` | closed |
| T-08-23 | Tampering | a delete racing a backup or restore of the game | medium | mitigate | `OperationKind.Delete` in the single-slot queue; `DeleteBackupFlowTests.A_queue_that_got_busy_while_the_question_was_open_is_said_and_nothing_is_deleted` | closed |
| T-08-24 | Repudiation | a delete the player did not mean | medium | mitigate | `DeleteBackupFlowTests.The_question_names_the_date_the_size_the_game_and_the_folder_and_Cancel_is_the_default` | closed |
| T-08-25 | Denial of service | closing the window mid-delete | low | mitigate | `CloseFlow` answers `WaitThenClose` for `OperationKind.Delete` | closed |
| T-08-26 | Elevation of privilege | the guide link starting another file | medium | mitigate | `HelpPath.Resolve` and the `GuideSite` check in `ShellPlatform.OpenGuide`; About tests | closed |
| T-08-27 | Tampering | the theme written to the machine settings | low | mitigate | `ThemeSwitchTests.The_chosen_theme_is_not_written_and_the_next_window_follows_Windows`; seen by the owner (UAT 14) | closed |
| T-08-28 | Information disclosure | the language code in the online URL | low | accept | Only "de" or "en" is sent. | closed |
| T-08-29 | Tampering | Ctrl+R restoring a game the player cannot see | high | mitigate | `MenuAndShortcutTests.A_hidden_focused_game_leaves_the_shortcuts_without_a_target_although_another_ticked_game_is_in_view` | closed |
| T-08-30 | Denial of service | a dialog button pushed out of the window at 150 percent | medium | mitigate | `ScalingTests`; seen by the owner at 100, 125 and 150 percent (UAT 13) | closed |
| T-08-31 | Information disclosure | a user path or name copied into the public docs from a real-app check | medium | mitigate | `git grep` for the profile folder name finds nothing but one made-up name in a test comment | closed |
| T-08-32 | Repudiation | a script item marked passed by the agent | low | mitigate | the owner did the acceptance steps on 2026-12-27 and 2026-12-28 | closed |
| T-08-33 | Repudiation | an agent marking the phase accepted | high | mitigate | every result in `08-UAT.md` was entered from an answer of the owner; acceptance is their own "confirm" | closed |
| T-08-34 | Tampering | the real-app check restoring over real saves | high | mitigate | the walk-through used test lists and test folders only | closed |
| T-08-35 | Information disclosure | a machine path in 08-UAT.md or the review | medium | mitigate | the paths of the test folder in `08-UAT.md` were replaced by a placeholder on 2026-12-28; `git grep` finds none | closed |
| T-08-36 | Tampering | the scan changing a scanned folder | high | mitigate | `KnownGamesScanner` reads through `SaveFolders.WalkAsync` only | closed |
| T-08-37 | Tampering | a scan started while a backup or restore runs, or a cancelled scan that still writes | medium | mitigate | `FindGamesFlowTests.A_busy_queue_starts_no_scan_and_says_so`, `Cancel_pressed_as_the_scan_ends_shows_no_results_and_writes_nothing` | closed |
| T-08-38 | Information disclosure | a user path or name copied into the wiki from a real-app check | medium | mitigate | as T-08-31 | closed |
| T-08-SC | Tampering | package installs | low | accept | No package was added in the phase: the App has its two shipped packages. | closed |

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---|---|---|---|---|
| R-08-01 | T-08-09 | The typed name goes to PCGamingWiki only when the player presses the link. Since 2026-12-28 this also holds for known games (owner decision). | plan (accept) | 2026-12-28 |
| R-08-02 | T-08-17 | Paths are shown on the own screen only. | plan (accept) | 2026-12-28 |
| R-08-03 | T-08-20 | A count only (D-06), confirmed by the owner in UAT 19. | plan (accept) | 2026-12-28 |
| R-08-04 | T-08-28 | Only "de" or "en" is sent. | plan (accept) | 2026-12-28 |
| R-08-05 | T-08-SC | No package was added in the phase: the App has its two shipped packages. | plan (accept) | 2026-12-28 |

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|---|---|---|---|---|
| 2026-12-28 | 39 | 39 | 0 | orchestrator, level 1 lookup, no separate auditor |

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
