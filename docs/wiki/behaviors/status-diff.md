---
type: behavior
description: "The v2 status rules: Diff.Compare over manifest and live files, the pure BackupNeed rule, bulk targets and outcomes and the oversize limit, and the StatusEngine verdict precedence with its baseline choice and session cache, with three recorded owner assumptions"
last_verified: 2026-12-11
status: stable
applies_to: v2
sources:
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/04-backup-and-status/04-RESEARCH.md
---

# Status diff and need rules

Entries for the v2 status rules: the ones that are pure functions of in-memory values (BHV-STATUS-101 to 117:
`Diff.Compare` (BAK-09), the "needs a backup" rule and the bulk-run rules built on it (BAK-14), and the oversize limit),
and the `StatusEngine` that applies them to a real save folder and a real archive folder (BHV-STATUS-120 to 151). The v1 mtime verdict lives on
[Status comparison](status-comparison.md) and runs unchanged on v2 as `LegacyComparer`, for archives that carry no
manifest. The tests hold the behaviour; this page maps each ID to its test and does not restate the assertions.

Three owner assumptions are recorded here, each conservative and one line to change if the owner decides otherwise.
A1: a v2 manifest is compared with exact times (`DiffOptions.ManifestMetadata`, tolerance zero), because a false alarm
costs one Backup press and a false "up to date" costs a save. A8: a game whose data was not fully read
(`NotFullyChecked`) counts as needing a backup, so a bulk run never skips it. A11: `Diff` compares empty directories as
well as files, because a restore of the archive would not reproduce a folder only the live side has.

### BHV-STATUS-101 — Content level ignores the write time
- **Test:** `DiffTests.Content_level_ignores_the_write_time_and_compares_hashes_case_insensitively` (Core tests)
- **Why it matters:** Skip decisions use content only; a time stamp that moved without the bytes changing must not cause a rewrite, and the hex spelling of a hash must not matter.

### BHV-STATUS-102 — A length difference is modified at either level
- **Test:** `DiffTests.A_length_difference_is_modified_at_either_level_without_needing_a_hash` (Core tests)
- **Why it matters:** A different length is different content whatever the hash state, so no hash is needed to say so and the result stays determinate.

### BHV-STATUS-103 — A missing hash is indeterminate, never equal
- **Test:** `DiffTests.A_missing_hash_at_content_level_is_indeterminate_never_equal` (Core tests)
- **Why it matters:** Equality is never claimed over content that was not hashed; the file is neither unchanged nor modified, so a skip decision cannot rest on it.

### BHV-STATUS-104 — Metadata level has a time tolerance
- **Test:** `DiffTests.Metadata_level_treats_a_time_difference_within_the_tolerance_as_equal_and_one_tick_beyond_as_modified` (Core tests)
- **Why it matters:** A v1 archive's times come from ZIP entries with two-second resolution, so the legacy preset forgives two seconds and not one tick more.

### BHV-STATUS-105 — The manifest preset compares times exactly
- **Test:** `DiffTests.The_manifest_preset_compares_times_exactly_so_one_tick_is_modified` (Core tests)
- **Why it matters:** Assumption A1: a false alarm is preferred to a false "up to date".

### BHV-STATUS-106 — A case-only rename is the same path, an NFC/NFD pair is two
- **Test:** `DiffTests.A_case_only_rename_is_the_same_path_never_added_and_removed` and `An_NFC_and_an_NFD_spelling_are_two_paths_because_NTFS_keeps_both_names` (Core tests)
- **Why it matters:** Paths are keyed with the Windows path comparer: a case difference cannot pose as an extra and a missing file, while an NFC/NFD respelling is another name on NTFS and reads as one added and one removed file (WR-07, BHV-BACKUP-336). The rows run on the Linux leg too, which proves the comparer and not the file system.

### BHV-STATUS-107 — An empty directory on one side only is added or removed
- **Test:** `DiffTests.An_empty_directory_on_one_side_only_counts_as_added_or_removed` (Core tests)
- **Why it matters:** Assumption A11: a restore would not reproduce a folder that only the live side has, so status calls it a change.

### BHV-STATUS-108 — An unreadable live path makes the result indeterminate
- **Test:** `DiffTests.Any_unreadable_live_path_makes_the_result_indeterminate_even_when_everything_else_is_equal` (Core tests)
- **Why it matters:** Access denied is not unchanged: status shows "not fully checked" instead of "up to date" over data it could not read.

### BHV-STATUS-109 — Two empty snapshots are equal, an unreadable-only live one never is
- **Test:** `DiffTests.Two_snapshots_with_nothing_in_them_are_equal_but_a_live_snapshot_with_only_an_unreadable_path_never_is` (Core tests)
- **Why it matters:** Emptiness and unreadability are different facts; a folder whose only content sits behind a denied path is not an empty one.

### BHV-STATUS-110 — A missing live folder shows every baseline file as removed
- **Test:** `DiffTests.A_missing_live_folder_shows_every_baseline_file_as_removed` (Core tests)
- **Why it matters:** A save folder that vanished is a change against a backup that holds files, not an equal state.

### BHV-STATUS-111 — Which verdicts need a backup
- **Test:** `BackupNeedTests.A_game_needs_a_backup_when_it_changed_was_never_backed_up_has_a_partial_newest_or_was_not_fully_checked` (Core tests)
- **Why it matters:** One rule for the bulk run, the startup prompt and the space advisory. Assumption A8 adds `NotFullyChecked` to the v1 set, so a game whose data was not fully read is never skipped.

### BHV-STATUS-112 — A newest partial archive needs a backup despite an older complete one
- **Test:** `BackupNeedTests.A_newest_partial_archive_needs_a_backup_even_when_an_older_complete_archive_exists` (Core tests)
- **Why it matters:** A partial archive misses files, so the newest archive decides and the game is not up to date (BAK-14).

### BHV-STATUS-113 — Changed targets keep row order and drop busy rows
- **Test:** `BackupNeedTests.Changed_targets_keep_row_order_include_not_fully_checked_and_drop_busy_and_unneeded_rows` (Core tests)
- **Why it matters:** A row already on its own backup or restore is never claimed twice, and the run follows the order the user sees.

### BHV-STATUS-114 — Selected targets keep row order and drop busy rows
- **Test:** `BackupNeedTests.Selected_targets_keep_row_order_and_drop_busy_rows_whatever_the_verdict` (Core tests)
- **Why it matters:** A ticked game is an explicit choice, so the verdict does not filter it; only a busy row is dropped.

### BHV-STATUS-115 — A bulk backup closes as single, all or partial failure
- **Test:** `BackupNeedTests.A_bulk_backup_closes_as_single_all_or_partial_failure` (Core tests)
- **Why it matters:** Core returns the kind, the counts and the names; Phase 7 turns them into text.

### BHV-STATUS-116 — A bulk restore can be cancelled and a failure wins over a decline
- **Test:** `BackupNeedTests.A_bulk_restore_is_cancelled_when_nothing_was_restored_and_a_failure_wins_over_a_decline` (Core tests)
- **Why it matters:** A run that restored nothing and failed nothing reads as cancelled, and a run with a declined game never claims "all".

### BHV-STATUS-117 — Oversized only strictly above a limit
- **Test:** `BackupNeedTests.A_save_set_is_oversized_only_strictly_above_either_limit` (Core tests)
- **Why it matters:** The limits are 20,000 files and 5 GiB as in v1, and a set exactly at either limit is not flagged (BHV-STATUS-026 holds the same rule through the driver).

## StatusEngine

`StatusEngine.CheckAsync` (BAK-09, BAK-10, BAK-14) walks the save folder by metadata only, picks one baseline and returns
one verdict plus the save summary, so the row, the bulk "back up all changed" button and the startup reminder cannot
disagree. The first rule that matches wins:

1. The save folder template does not expand: path error, "no save data" ([BHV-STATUS-132](#bhv-status-132--a-template-that-does-not-expand-is-a-path-error)).
2. The backup folder is unreachable, or its game folder cannot be listed: "backup folder not available", with the save
   side still reported ([130](#bhv-status-130--an-unreachable-backup-folder-wins-and-the-save-summary-is-filled), [138](#bhv-status-138--an-archive-folder-that-cannot-be-listed-is-not-never-backed-up)).
3. A missing or provably empty save folder: "no save data" ([131](#bhv-status-131--a-missing-or-empty-save-folder-is-no-save-data)). A root that cannot be listed is "no saves" but goes on ([135](#bhv-status-135--an-unreadable-root-is-never-up-to-date)).
4. No archive: "never backed up" ([133](#bhv-status-133--saves-and-no-archive-is-never-backed-up)).
5. Any unreadable live path: "not fully checked" ([134](#bhv-status-134--an-unreadable-subfolder-is-not-fully-checked)).
6. The baseline is the first archive in listing order that is not partial-named and has a complete manifest that fits its
   own ZIP ([152](#bhv-status-152--a-list-that-does-not-fit-its-archive-is-no-baseline)); any complete v2
   archive beats a newer legacy one ([124](#bhv-status-124--a-complete-v2-archive-beats-a-newer-legacy-one)). Without one, v1's rule runs over every listed archive ([125](#bhv-status-125--the-legacy-rule-until-the-first-v2-backup), [126](#bhv-status-126--the-restored-archive-hint-belongs-to-the-legacy-rule), [128](#bhv-status-128--a-partial-newest-is-last-backup-partial-by-the-legacy-rule)).
7. Against a baseline the live set is compared at `ManifestMetadata` level: equal is up to date ([120](#bhv-status-120--a-v2-backup-with-nothing-touched-is-up-to-date)), so is a set this session proved equal by content ([122](#bhv-status-122--a-content-proven-set-is-up-to-date-for-the-session)), otherwise a newest `-partial` reads "last backup partial" ([127](#bhv-status-127--a-newest-partial-over-a-differing-set-is-last-backup-partial)) and anything else "changed" ([121](#bhv-status-121--a-touched-file-is-changed)).

An archive whose manifest cannot be read, or does not fit its ZIP, is skipped as a baseline and never fails the check ([129](#bhv-status-129--an-unreadable-archive-is-skipped-as-a-baseline)). Status opens no save file, makes no
mutating call and creates no folder ([137](#bhv-status-137--status-only-looks)). It gates nothing: a restore always takes a safety copy first.

### BHV-STATUS-120 — A v2 backup with nothing touched is up to date
- **Test:** `StatusEngineTests.After_a_v2_backup_with_nothing_touched_the_game_is_up_to_date_against_that_archive` (Core tests)
- **Why it matters:** A manifest written by the engine must equal the walk of the same files exactly, or every game would read "changed" right after its backup.

### BHV-STATUS-121 — A touched file is changed
- **Test:** `StatusEngineTests.A_touched_file_is_changed_because_the_manifest_time_is_exact_and_nothing_is_remembered_that_was_not_proven` (Core tests)
- **Why it matters:** Assumption A1: a one-second difference is a change, and the session cache holds nothing for a set that was never proven equal by content (BAK-10 empty case).

### BHV-STATUS-122 — A content-proven set is up to date, also after a restart
- **Test:** `StatusEngineTests.A_touched_set_the_backup_press_proved_equal_is_up_to_date_and_a_further_real_edit_is_changed_again` (Core tests)
- **Why it matters:** After a Backup press returned "reused" the row, the summary and the reminder agree (OD24), and so they do at the next start (BHV-BACKUP-357); a real edit afterwards is a different key and reads "changed" again.

### BHV-STATUS-123 — The Metadata level cannot see a same-length edit with the time put back
- **Test:** `StatusEngineTests.A_same_length_edit_with_the_time_put_back_reads_up_to_date_at_metadata_level_and_the_backup_button_still_writes_a_new_archive` (Core tests)
- **Why it matters:** Documents the limit of a status hint: only the Content level proves equality, and the skip decision of the Backup button never uses Metadata, so this costs nothing.

### BHV-STATUS-124 — A complete v2 archive beats a newer legacy one
- **Test:** `StatusEngineTests.A_complete_v2_archive_is_the_baseline_even_when_a_legacy_archive_is_newer_and_the_elapsed_time_is_measured_from_it` (Core tests)
- **Why it matters:** The legacy rule would call this game up to date; the manifest says it changed. The elapsed time is measured from the baseline on the absolute time line.

### BHV-STATUS-125 — The legacy rule until the first v2 backup
- **Test:** `StatusEngineTests.With_only_legacy_archives_a_stamp_after_the_newest_save_is_up_to_date_and_one_before_it_is_changed` (Core tests)
- **Why it matters:** A game with only v1 archives keeps v1's verdict (see [Wall-clock comparison](../concepts/wall-clock-comparison.md)).

### BHV-STATUS-126 — The restored-archive hint belongs to the legacy rule
- **Test:** `StatusEngineTests.The_restored_archive_hint_decides_the_legacy_verdict_and_is_ignored_once_a_v2_baseline_exists` (Core tests)
- **Why it matters:** A manifest comparison says the same thing the hint did (C2), so the hint is passed through for the legacy path and ignored for a v2 baseline.

### BHV-STATUS-127 — A newest partial over a differing set is last backup partial
- **Test:** `StatusEngineTests.A_newest_partial_archive_over_a_differing_live_set_is_last_backup_partial_and_needs_a_backup` and `StatusEngineTests.A_newest_partial_archive_does_not_change_an_up_to_date_game_that_equals_its_complete_baseline` (Core tests)
- **Why it matters:** BAK-14: the newest archive decides whether a game needs a backup, but a set that equals its complete baseline is still protected.

### BHV-STATUS-128 — A partial newest is last backup partial by the legacy rule
- **Test:** `StatusEngineTests.With_no_complete_v2_archive_a_partial_one_at_or_after_the_save_is_last_backup_partial_by_the_legacy_rule` (Core tests)
- **Why it matters:** The legacy path keeps v1's partial verdict.

### BHV-STATUS-129 — An unreadable archive is skipped as a baseline
- **Test:** `StatusEngineTests.A_newest_archive_that_cannot_be_read_is_skipped_as_a_baseline_and_the_next_complete_v2_archive_is_used` (Core tests, a corrupt file and a broken manifest)
- **Why it matters:** One bad archive must not turn a status sweep into an error (T-04-26).

### BHV-STATUS-130 — An unreachable backup folder wins and the save summary is filled
- **Test:** `StatusEngineTests.An_unreachable_backup_folder_is_reported_with_the_save_summary_filled_and_wins_over_an_empty_save_folder` (Core tests)
- **Why it matters:** Nothing can be compared without the backup folder, but the row still shows what the save folder holds.

### BHV-STATUS-131 — A missing or empty save folder is no save data
- **Test:** `StatusEngineTests.A_missing_or_empty_save_folder_is_no_save_data_with_no_saves_and_zero_counts` (Core tests, BHV-STATUS-021 and 022 through the driver)
- **Why it matters:** Nothing to protect never needs a backup.

### BHV-STATUS-132 — A template that does not expand is a path error
- **Test:** `StatusEngineTests.A_save_folder_template_that_does_not_expand_is_a_path_error_with_no_save_data` (Core tests, BHV-STATUS-023 and BHV-ROBUST-014 through the driver)
- **Why it matters:** A configuration mistake never reads as "no saves yet".

### BHV-STATUS-133 — Saves and no archive is never backed up
- **Test:** `StatusEngineTests.A_game_with_saves_and_no_archive_is_never_backed_up` (Core tests)
- **Why it matters:** The first backup is always needed.

### BHV-STATUS-134 — An unreadable subfolder is not fully checked
- **Test:** `StatusEngineTests.An_unreadable_subfolder_is_not_fully_checked_when_archives_exist_and_never_backed_up_when_none_do` (Core tests, Windows deny-ACL)
- **Why it matters:** Assumption A8: "up to date" is never claimed over data that was not read, and a bulk run never skips such a game.

### BHV-STATUS-135 — An unreadable root is never up to date
- **Test:** `StatusEngineTests.An_unreadable_save_folder_root_is_no_saves_with_the_root_as_skipped_path_and_never_up_to_date` (Core tests, Windows deny-ACL)
- **Why it matters:** Access denied is not empty; the root is reported as the skipped path `.`.

### BHV-STATUS-136 — The save summary
- **Test:** `StatusEngineTests.The_save_summary_counts_the_files_reports_the_newest_write_in_local_time_and_names_the_left_out_folder` (Core tests)
- **Why it matters:** The row shows counts and the newest write time in local time, and the archive's own `.savegamebunker` folder is named as left out, not counted.

### BHV-STATUS-137 — Status only looks
- **Test:** `StatusEngineTests.Status_opens_no_save_file_and_makes_no_mutating_call` and `StatusEngineTests.Status_of_a_game_with_no_archive_folder_creates_no_folder` (Core tests)
- **Why it matters:** BAK-09: an online-only OneDrive file is never downloaded by a status sweep, and drawing a row never makes a folder (T-04-27).

### BHV-STATUS-138 — An archive folder that cannot be listed is not never backed up
- **Test:** `StatusEngineTests.An_archive_folder_that_cannot_be_listed_is_not_never_backed_up_but_an_empty_save_folder_still_reads_no_save_data` (Core tests, Windows deny-ACL)
- **Why it matters:** "Cannot look" is not "none yet" (BHV-BACKUP-033); the verdict claims nothing it did not see.

### BHV-STATUS-139 — A backup taken after the local clock went back is still the newest and the baseline
- **Test:** `StatusEngineTests.A_backup_taken_after_the_clock_was_set_back_is_still_the_newest_and_the_baseline` (Core tests)
- **Why it matters:** WR-01. The second backup's name stamp is an hour earlier than the first's, yet it is listed first, is the baseline, and the game reads up to date (see BHV-BACKUP-334).

### BHV-STATUS-140 — A v2 archive that cannot be read is not answered by the legacy rule
- **Test:** `StatusEngineTests.When_the_only_v2_archive_cannot_be_read_the_legacy_rule_does_not_answer_and_the_game_is_not_fully_checked` (Core tests, a corrupt file and a broken manifest)
- **Why it matters:** WR-05, owner decision 2026-12-11. Without a complete v2 baseline v1's mtime rule runs only when no listed archive is or may be a v2 archive. If one was read and is not complete, or could not be read at all (locked, corrupt, offline), the verdict is "not fully checked", which needs a backup (A8), because after a restore the legacy rule says "up to date" for content that differs from the newest archive. A `-partial`-named archive is not read and does not raise this doubt; the legacy rule answers "last backup partial" for it as before.

### BHV-STATUS-141 — A game that is not in the catalog reads as no save data, not as an exception
- **Test:** `StatusEngineTests.A_game_that_is_not_in_the_catalog_is_no_save_data_with_a_path_error_and_does_not_throw` (Core tests)
- **Why it matters:** WR-06. A stale row id gets the same report as a save folder template that does not expand (BHV-STATUS-132): `NoSaveData` with `PathError` and no newest archive. The save-size query returns 0 for it. The failure code is not carried in the report; the backup call is where `GameNotInCatalog` is named (BHV-BACKUP-335).

### BHV-STATUS-142 — A bulk run claims all only when every target was covered
- **Test:** `BackupNeedTests.A_bulk_run_claims_all_only_when_every_target_was_covered` (Core tests; V1 has no counterpart, its rule returns all-succeeded for these inputs)
- **Why it matters:** Review finding IN-06, owner decision 2026-12-11. v1 closed a restore with 2 of 3 games restored, none failed and none declined (a cancel before the last game) as "all 3 succeeded", and a backup with no target as "all 0 succeeded", although the type says the run never claims all over games it skipped. The restore is now `PartialSkipped` (counts 2 of 3, no names, because the games never reached are not known) and a run with no target is `Cancelled`. Every case the V1 contract rows cover (BHV-STATUS-035 to 041) is unchanged.

### BHV-STATUS-143 — After a restore of an older archive the status is up to date and names that archive
- **Test:** `RestoreStatusTests.After_restoring_an_older_archive_the_status_is_up_to_date_and_names_that_archive` (Core tests; V1 has no counterpart)
- **Why it matters:** D-04, UI-SPEC section 3. A restore puts an older archive's files back, so the saves equal that archive and not the baseline (the newest complete one). Without the match the row would turn amber right after the restore and invite a Backup press that writes a duplicate. `StatusEngine` runs the search only after the baseline comparison failed, and a hit reads `UpToDate` with `StatusVerdict.MatchedArchive` naming the archive. `NewestTakenAt` still names the newest archive, so `BackupNeed` and the Backup button are unchanged. The search takes complete (not `-partial`) archives newest first, skips the baseline and compares each manifest with the live set at `DiffOptions.ManifestMetadata` level, exactly as the baseline comparison does. It is bounded by BHV-STATUS-144 (a time rule) and BHV-STATUS-145 (a cap). A restore sets every file to the manifest's last-write time, each written before that archive was taken, so the newest live write is at or before the archive's true time; that is what makes the time rule sound. Same row also in `StatusEngineTests.Saves_equal_to_the_third_newest_archive_are_up_to_date_and_name_that_archive`.

Three limits are known and each costs one Backup press: a restored legacy (v1) archive still reads `Changed` (BHV-STATUS-146); a save file whose last-write time lies in the future defeats the time rule and reads `Changed`; a save folder on FAT32 or exFAT stores the restored times rounded, so the exact-time comparison reads `Changed` there (the restore itself tolerates 2 s when it verifies the extraction, BHV-RESTORE-070 to 079).

### BHV-STATUS-144 — Play after the newest backup reads changed and costs no extra manifest read
- **Test:** `StatusEngineTests.Play_more_than_the_slack_after_every_archive_reads_changed_and_no_manifest_beyond_the_baseline` (Core tests, with the read log of the fault-injecting file seam)
- **Why it matters:** D-04, T-05-47. The older-archive search skips an archive without reading it when its `Instant` plus 1 h 1 s (`StatusEngine.InstantSlack`) is still earlier than the newest live write. In the ordinary "changed" case, where the player played more than an hour after the last backup, no archive reaches the save, so the status check reads the baseline's manifest only, as it did before the search existed. The search is also never run for an up-to-date baseline match, so `MatchedArchive` is null there.

### BHV-STATUS-145 — The search reads at most 20 manifests and a miss reads changed
- **Test:** `StatusEngineTests.The_search_reads_at_most_20_manifests_beyond_the_baseline_and_a_miss_reads_changed` (Core tests; 21 other archives miss, 20 match on the last read allowed)
- **Why it matters:** D-04, T-05-22. A folder with many archives taken after a backdated save would otherwise make every status check read every manifest. `StatusEngine.MaxOlderManifestReads` is 20; reaching it reads `Changed` as before, which costs the user one Backup press. Each read keeps `Manifest.MaxBytes`.

### BHV-STATUS-146 — A restored legacy archive still reads changed
- **Test:** `RestoreStatusTests.After_restoring_a_legacy_archive_the_status_is_still_changed_because_it_has_no_manifest_to_match` (Core tests; a v1 archive has no manifest, so there is nothing to compare by metadata)
- **Why it matters:** Stated limit of D-04, owner-visible in the UI-SPEC wording: the row reads "changed" after restoring a v1 archive, and one Backup press settles it. Reading the archive's entries to compare would open every archive on every status check, which the metadata-only status rule forbids (BAK-09).

### BHV-STATUS-147 — The 1 h 1 s slack keeps a matching archive in the search
- **Test:** `StatusEngineTests.An_archive_whose_instant_lies_up_to_an_hour_and_a_second_before_the_true_time_still_matches` (Core tests; 0.7 s, 59 min 30 s and exactly 1 h 1 s after the stamp match, 1 h 2 s does not)
- **Why it matters:** D-04, review 05-08. `StoredArchive.Instant` comes from the name stamp: it drops sub-second precision (up to 1 s early) and resolves the ambiguous hour at the end of daylight saving time to the earlier instant (up to 1 h early). Skipping by `Instant` alone would drop the very archive a restore just put back. The slack is 1 h 1 s, which covers both; the cap of BHV-STATUS-145 still bounds the wider window (T-05-47).

### BHV-STATUS-148 — A status sweep delivers one StatusChecked per game, in catalog order
- **Test:** `StatusSweepDeliveryTests.A_sweep_over_three_games_delivers_three_StatusChecked_in_catalog_order_each_holding_the_report_CheckAsync_returned` (Core tests, real engine in a temp world; the sweep body is the loop the App runs: `SetCurrentGame`, `CheckAsync`, `ReportGameCompleted`)
- **Why it matters:** PA-12, APP-01. Row state has one writer, the queue's observer, and the observer only hears `GameOutcome` values. `StatusReport` is a record and cannot derive from the class `GameOutcome` (CS8864), so `StatusChecked` carries it: sealed, internal-only construction through `StatusChecked.Of`, no text. A sweep is therefore an ordinary `OperationRequest` of kind `StatusSweep`, and the App needs no second road into the rows. The factory refuses a null report, and `OutcomeFactoryTests.StatusChecked_is_built_only_by_its_factory_and_refuses_a_null_report` pins the shape.

### BHV-STATUS-149 — A pre-empted sweep keeps what it delivered and runs again without an idle state
- **Test:** `StatusSweepDeliveryTests.A_user_operation_that_pre_empts_the_sweep_keeps_the_results_already_delivered_and_the_sweep_runs_again_without_an_idle_state` (Core tests; the second game of the sweep is held open while a backup starts)
- **Why it matters:** APP-03. The sweep's token is cancelled, the result of the first game stays delivered, the backup runs, and the queue starts the sweep request again as a new operation without a state in between where the queue is idle (the window never shows commands enabled for a gap). The rerun reports every game again under its own operation id, so a row that was already filled is simply written a second time with a fresher result.

### BHV-STATUS-150 — A newest v2 partial archive says how many paths it missed
- **Test:** `StatusEngineTests.A_newest_v2_partial_archive_says_how_many_paths_it_missed_beside_a_complete_baseline` and `StatusEngineTests.A_first_ever_backup_that_was_partial_says_how_many_paths_it_missed_although_the_legacy_rule_decides` (Core tests; hand-made v2 archives whose manifest lists two and three skipped paths)
- **Why it matters:** G16, APP-11. The detail line of a "last backup partial" row can say "3 files couldn't be read" only if the verdict carries the number. `StatusVerdict.SkippedCount` is the length of `Manifest.Skipped` of the newest archive, read by `StatusEngine` only when it returns `LastBackupPartial`, on the baseline path and on the legacy-rule path alike (a first-ever partial backup has no complete baseline, so the legacy rule answers). The newest partial archive is never the baseline, so the read costs one manifest, once per such check. The count is the list the bounded manifest reader already validated (T-07-04). No verdict kind and no order of checks changed.

### BHV-STATUS-151 — A v1 partial archive, an unreadable manifest and every other verdict give no number
- **Test:** `StatusEngineTests.A_newest_v1_partial_archive_gives_no_number_because_it_has_no_manifest` (both paths), `StatusEngineTests.A_newest_partial_archive_whose_manifest_cannot_be_read_gives_no_number_and_the_same_verdict` and `StatusEngineTests.Every_verdict_that_is_not_a_partial_one_has_no_number` (Core tests)
- **Why it matters:** G16. A v1 archive has no manifest, so there is nothing to count; the row words the verdict without a number instead of inventing one. A manifest that cannot be read is never a failure of the status check (BHV-STATUS-129): the verdict is the one it was and the number is missing. `SkippedCount` is null for every kind but `LastBackupPartial`.

### BHV-STATUS-152 — A list that does not fit its archive is no baseline
- **Test:** `StatusEngineTests.Saves_that_equal_only_a_list_that_does_not_fit_its_archive_are_not_fully_checked_until_a_backup`, `StatusEngineTests.Saves_that_equal_the_files_of_an_archive_with_a_stale_list_are_not_fully_checked`, `StatusEngineTests.An_older_archive_that_fits_its_list_answers_behind_a_newer_one_that_does_not`, `StatusEngineTests.The_search_for_an_older_match_does_not_trust_a_list_that_does_not_fit_its_archive` and `StatusEngineTests.A_v1_backup_that_matches_its_list_is_still_the_baseline` (Core tests; archives v1.0.2 wrote)
- **Why it matters:** D-04. v1.0.2 packs the list of an older v2 archive into its backup. Saves that equal that old list may be in no archive, and "up to date" would make "Back up all changed" skip the game. Such an archive is passed over like one whose manifest cannot be read: an older archive that fits may answer, and without one the game is "not fully checked". "Fits" means the same file names, spelling, count and lengths, folder entries equal to the listed empty folders, and not recognised as a v1 backup with a stale list ([BHV-RESTORE-156](restore-limits.md)). The check reads the central directory and the manifest entry, never a file's bytes, so a changed save of the same length whose time is older than the list cannot be seen.
