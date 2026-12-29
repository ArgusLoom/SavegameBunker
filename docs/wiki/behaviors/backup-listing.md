---
type: behavior
description: "How a game's archives are listed: order, parsing of the name, size, and the difference between none yet and cannot look"
last_verified: 2026-12-11
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L396-L470@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L517-L524@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L623-L756@v1.0.2
  - SPEC.md#3-backup
  - docs/DECISIONS.md#backup-and-restore
---

# Backup listing

Entries for the read-only query that restore and the status row consume: which archives of a game exist, newest first,
and when "none" means "none yet" and when it means "cannot look". The tests hold the behaviour; this page maps each ID
to its test and does not restate the Given/When/Then. Writing archives has its own page, [Backup archive](backup-archive.md).

The driver reports a listing as `ArchiveListing(Readable, Archives)`. v1 has two queries, `ListBackups` (an empty list for
any problem) and `TryListBackups` (adds whether the folder could be read); both are observed through the one driver member,
because `Readable` is the second query's result and `Archives` is the first's.

### BHV-BACKUP-024 — Archives are listed newest first
- **Test:** `BackupContract.ListBackups_returns_archives_newest_first` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_archives_newest_first@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the restore list shows the latest backup on top.

### BHV-BACKUP-025 — Staging files are not listed
- **Test:** `BackupContract.ListBackups_ignores_temp_files` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_ignores_temp_files@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a half-written staging file is never offered as a backup.

### BHV-BACKUP-026 — The timestamp is read from the file name
- **Test:** `BackupContract.ListBackups_parses_the_timestamp_out_of_the_file_name` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_parses_the_timestamp_out_of_the_file_name@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the target path `<id>\<yyyy-MM-dd_HHmmss>.zip` is also the record of when the backup was taken.

### BHV-BACKUP-027 — An unparseable name falls back to the write time
- **Test:** `BackupContract.ListBackups_falls_back_to_the_write_time_for_a_name_it_cannot_parse` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_falls_back_to_the_write_time_for_a_name_it_cannot_parse@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): a hand-renamed archive stays listed instead of vanishing.

### BHV-BACKUP-028 — The listed size is the size on disk
- **Test:** `BackupContract.ListBackups_reports_the_archive_size_on_disk` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_reports_the_archive_size_on_disk@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): the list shows what the archive occupies, not the size of its contents.

### BHV-BACKUP-029 — An unreachable backup root lists as empty
- **Test:** `BackupContract.ListBackups_returns_empty_for_an_unreachable_backup_root` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_empty_for_an_unreachable_backup_root@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): listing is read-only and never throws, and it does not create the missing folder.

### BHV-BACKUP-030 — A game never backed up lists as empty
- **Test:** `BackupContract.ListBackups_returns_empty_for_a_game_that_has_never_been_backed_up` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_empty_for_a_game_that_has_never_been_backed_up@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md#3-backup): looking at a game creates no folder for it.

### BHV-BACKUP-031 — An unreadable archive folder lists as empty without throwing
- **Test:** `BackupContract.ListBackups_returns_empty_rather_than_throwing_for_a_folder_it_cannot_read` (acceptance suite)
- **Ported from:** `BackupServiceTests.ListBackups_returns_empty_rather_than_throwing_for_a_folder_it_cannot_read@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): a read-only query reports an empty list instead of an exception.

### BHV-BACKUP-032 — A game never backed up is readable
- **Test:** `BackupContract.TryListBackups_returns_true_for_a_game_that_has_never_been_backed_up` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryListBackups_returns_true_for_a_game_that_has_never_been_backed_up@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): "none yet" is a readable, empty answer.

### BHV-BACKUP-033 — An unreadable archive folder is reported as not readable
- **Test:** `BackupContract.TryListBackups_returns_false_for_a_folder_it_cannot_read` (acceptance suite)
- **Ported from:** `BackupServiceTests.TryListBackups_returns_false_for_a_folder_it_cannot_read@v1.0.2`
- **Why it matters:** [No silent failure](../invariants/no-silent-failure.md): "none yet" and "cannot look" differ, so the user is not sent to make a first backup into a folder the app cannot read.

## v2 store

The v2 `ArchiveStore` (`EngineServices.Archives`) lists, reads and deletes archives. BHV-BACKUP-024 to 033, 101, 104 and
BHV-ROBUST-012 and 013 above run on it through the V2 driver; the entries below are the Core tests for what the driver
cannot reach: legacy and renamed archives, the folder rules, the retry on a locked archive, the manifest reader and the
instant a legacy name stands for. Every v1 archive keeps listing and reading with no migration (BAK-11). The name rules
are on [Archive naming](../concepts/archive-naming.md) and the manifest shape on [Archive manifest](../concepts/archive-manifest.md).

### BHV-BACKUP-240 — Every name form v1 listed is listed, a renamed zip on its write time
- **Test:** `ArchiveStoreTests.Every_name_form_v1_listed_is_listed_with_its_kind_instant_and_a_renamed_zip_on_its_write_time` (Core tests, on the v1 fixtures)
- **Why it matters:** A plain, `-partial` and `-pre-restore` name and a hand-renamed `.zip` all stay listed with no migration step. A renamed file has no parsed name, so the listing type (`StoredArchive`) carries its write time and says so; Phase 5's restore request must accept that type.

### BHV-BACKUP-241 — Only regular zip files directly in the folder are listed
- **Test:** `ArchiveStoreTests.Only_regular_zip_files_directly_in_the_folder_are_listed_and_a_missing_folder_is_readable_and_empty` (Core tests)
- **Why it matters:** `x.zip.tmp`, `x.zip.bak`, other extensions and a folder named like an archive are never offered as a backup, and a missing folder (or a null or blank root) is "none yet": readable, empty, and not created.

### BHV-BACKUP-242 — A folder that cannot be listed is not "no backups"
- **Test:** `ArchiveStoreTests.A_folder_that_cannot_be_listed_is_reported_unreadable_never_as_no_backups` (Core tests, Windows only: the deny ACE)
- **Why it matters:** The restore pre-flight must not send the user to make a first backup into a folder the app just proved it cannot read. BHV-BACKUP-031 and 033 hold the same rule through the driver.

### BHV-BACKUP-243 — A held archive is still listed
- **Test:** `ArchiveStoreTests.An_archive_another_program_holds_open_is_still_listed_because_listing_opens_nothing` (Core tests, Windows only)
- **Why it matters:** Listing reads the folder entry and never opens the archive, so a sync client or scanner holding it open cannot hide it.

### BHV-BACKUP-244 — Order: newest first, sequence as a number, then path
- **Test:** `ArchiveStoreTests.Order_is_newest_first_by_time_then_by_sequence_as_a_number_then_by_path_descending` (Core tests)
- **Why it matters:** Within one file write time (BHV-BACKUP-334), same time shown, `-10` ranks above `-2` (v1 sorted the path as a string and put `-9` above `-10`, a difference the comparer documents). Two renamed files with one write time fall back to v1's rule, path descending without regard to case.

### BHV-BACKUP-245 — A legacy name stamp becomes an instant through the clock's zone
- **Test:** `ArchiveInstantTests.An_ambiguous_fall_back_stamp_resolves_to_the_earlier_instant` and `A_spring_forward_gap_stamp_moves_forward_one_hour` (Core tests, custom DST zone, both legs)
- **Why it matters:** A name holds a local stamp and no offset. In the repeated hour of a fall-back the stamp resolves to the earlier instant, in the skipped hour of a spring-forward it moves forward one hour, and a v2 archive's instant is its manifest's `createdUtc`, so "newest" compares on one line. Assumption A6: a machine whose zone changed since the v1 backup shifts that archive's instant by the difference, as v1 did.

### BHV-BACKUP-246 — A locked archive is retried on the injected clock
- **Test:** `ArchiveOpenerTests.A_sharing_violation_is_retried_after_RetryDelay_on_the_injected_clock_until_the_holder_lets_go` (Core tests)
- **Why it matters:** A sync client often holds a just-written archive for a moment (BAK-12). The open waits one `RetryDelay` on the fake clock between attempts and succeeds when the holder lets go; one tick short of the delay makes no second attempt.

### BHV-BACKUP-247 — A holder that never lets go is ArchiveLocked after the bound
- **Test:** `ArchiveOpenerTests.A_holder_that_never_lets_go_gives_ArchiveLocked_after_exactly_MaxAttempts` (Core tests)
- **Why it matters:** The wait is bounded (about a second), so a held archive never hangs the app (T-04-12).

### BHV-BACKUP-248 — Any other failure is attempted once and maps the same way every time
- **Test:** `ArchiveOpenerTests.A_non_transient_failure_is_attempted_once_and_maps_to_the_same_code_on_every_call` (Core tests)
- **Why it matters:** Access denied, a missing file or folder and an unknown I/O error are never retried and always give the same code, so a refusal is never a coin toss.

### BHV-BACKUP-249 — An offline cloud provider is not a lock
- **Test:** `ArchiveOpenerTests.An_offline_cloud_provider_is_reported_differently_from_a_lock_and_is_not_retried` (Core tests)
- **Why it matters:** The right reaction differs: wait for the sync client to come online, or for a program to let go. Only 0x8007016A is recognised as cloud (assumption A3, see [Backup engine](backup-engine.md)).

### BHV-BACKUP-250 — A cancel during the retry wait stops the open
- **Test:** `ArchiveOpenerTests.A_cancel_during_the_retry_delay_throws_OperationCanceledException` (Core tests)
- **Why it matters:** The wait is on the clock and the token, so a user cancel does not sit out the remaining attempts.

### BHV-BACKUP-251 — An archive without the reserved folder reads as legacy
- **Test:** `ArchiveStoreTests.A_v1_or_crafted_archive_without_the_reserved_folder_reads_as_legacy_with_no_manifest` (Core tests, ten fixtures including the non-ASCII `nfc-nfd` one)
- **Why it matters:** Every v1 archive reads with no manifest and no error. Entry names are read as UTF-8 without a byte order mark, never in the machine's code page, so the answer does not depend on the machine's locale.

### BHV-BACKUP-252 — A v2 archive returns its manifest
- **Test:** `ArchiveStoreTests.A_v2_archive_returns_its_parsed_manifest` (Core tests)
- **Why it matters:** Reuse, verification and status find the newest complete v2 archive through this read.

### BHV-BACKUP-253 — A broken reserved folder is refused, never read as legacy
- **Test:** `ArchiveStoreTests.An_archive_carrying_the_reserved_folder_with_a_missing_oversized_or_broken_manifest_is_refused_never_read_as_legacy` (Core tests: no manifest, broken JSON, wrong format, a declared length over the limit, two spellings of the manifest, the reserved name as a file)
- **Why it matters:** C1 and T-04-10: a damaged v2 archive must not pass as a v1 one. A manifest over `Manifest.MaxBytes` is refused from its header, and the copy itself is bounded in case the header lies (T-04-11).

### BHV-BACKUP-254 — A file that is not a zip is ArchiveCorrupt
- **Test:** `ArchiveStoreTests.A_file_that_is_not_a_zip_is_ArchiveCorrupt_and_does_not_throw` (Core tests)
- **Why it matters:** A truncated or hand-made `.zip` is an outcome with a code, not an exception.

### BHV-BACKUP-255 — The reserved folder matches without regard to case
- **Test:** `ArchiveStoreTests.A_reserved_folder_in_another_spelling_is_still_the_reserved_folder` (Core tests)
- **Why it matters:** Windows extracts `.SaveGameBunker` into the same folder as `.savegamebunker`, so an archive with that spelling is a v2 archive, not a legacy one.

### BHV-BACKUP-256 — A missing archive and a cancel are outcomes
- **Test:** `ArchiveStoreTests.A_missing_archive_and_a_cancelled_token_are_outcomes_not_exceptions` (Core tests)
- **Why it matters:** An archive deleted since it was listed is `ArchiveNotFound`, and a cancelled read is a cancelled result.

### BHV-BACKUP-257 — Deleting a missing, blank or folder path fails and touches nothing
- **Test:** `ArchiveStoreTests.Deleting_a_missing_blank_or_folder_path_fails_without_throwing_and_touches_nothing` (Core tests); BHV-ROBUST-012 holds the same through the driver
- **Why it matters:** A row the user confirmed deleting that has meanwhile vanished is named, not reported as a success, and a folder named like an archive is never deleted.

### BHV-BACKUP-258 — Deleting a held archive fails and keeps the file
- **Test:** `ArchiveStoreTests.Deleting_an_archive_another_program_holds_open_fails_with_ArchiveLocked_and_keeps_the_file` (Core tests, Windows only); BHV-ROBUST-013 holds the same through the driver
- **Why it matters:** The store adds no retry of its own; only the file seam's bounded wait applies, so a held archive fails promptly and stays.

### BHV-BACKUP-259 — Deleting removes exactly one file
- **Test:** `ArchiveStoreTests.Deleting_an_archive_removes_exactly_that_file` (Core tests)
- **Why it matters:** The caller's confirmation covered one archive, so nothing else in the folder moves (T-04-13).

### BHV-BACKUP-334 — File time and name decide which archive is newest, and the manifest where they disagree
- **Test:** `ArchiveStoreTests.The_published_file_time_decides_newest_and_a_name_stamp_that_runs_backwards_does_not`, `ArchiveStoreTests.File_times_a_sync_reset_do_not_change_the_order_because_the_manifests_decide`, `ArchiveStoreTests.Archives_without_a_manifest_count_by_their_name_once_the_file_time_is_more_than_a_day_off` `ArchiveStoreTests.No_archive_is_opened_when_the_file_times_were_reset_more_than_a_day_after_the_names` and `ArchiveStoreTests.An_archive_that_cannot_be_opened_is_listed_and_its_order_falls_back_to_the_file_time` (Core tests); BHV-STATUS-139 holds the same through the status baseline
- **Why it matters:** Owner decision 2026-12-24, which replaces the one of 2026-12-11 (review finding WR-01: the file time alone). Neither source can be trusted alone. The name holds a local stamp and no offset, so a zone change west or the repeated hour of daylight saving time gives the archive taken last an earlier stamp. The file time is reset by a sync client, by unpacking and by a move to a new PC; then the oldest archive could be the first in the list, and Restore takes the first. Where both give the same order, no archive is opened. Where they disagree and an archive's name and file time lie more than a day apart, the file time was reset and the name decides, with the archive closed: after a sync that is every archive, and opening 300 of them took 6.7 s at every start (measured 2026-12-24). The archives within a day are opened, once per session, and the manifest's `createdUtc` decides. An archive with no manifest (v1) or with a list that does not fit it ([BHV-BACKUP-364](#bhv-backup-364--a-list-that-does-not-fit-its-archive-does-not-decide-the-archives-place)), one that is held or damaged, and an online-only file, which a look would download, count by the file time. Every reader of `Archives[0]` (the reuse candidate, the status baseline, the legacy rule) follows this order.

### BHV-BACKUP-337 — One filter says "this ZIP is damaged" for the manifest reader and the verifier
- **Test:** `ArchiveOpenerTests.A_truncated_or_unreadable_ZIP_structure_is_one_set_of_exceptions_for_the_manifest_reader_and_the_verifier` (Core tests)
- **Why it matters:** Review finding IN-01. The verifier mapped `InvalidDataException`, `EndOfStreamException` and `NotSupportedException` to `ArchiveCorrupt`, while the manifest reader mapped only the first, so a truncated entry would have read "could not be opened" there. Both now ask `ArchiveOpener.IsDamagedZip`, so one damaged archive has one code on every path. No input that makes .NET raise the other two for the manifest entry was found, so the row pins the shared filter, not a crafted file.

### BHV-BACKUP-338 — Delete refuses a file whose name does not end in `.zip`
- **Test:** `ArchiveStoreTests.Deleting_a_file_that_is_not_a_zip_is_refused_and_an_upper_case_extension_is_still_an_archive` (Core tests)
- **Why it matters:** Review finding IN-02. `DeleteAsync` is public on `EngineServices.Archives` and checked only that a file existed, so any existing path would have gone. A path that does not end in `.zip` (ordinal, ignoring case, the listing's own rule) is `ArchiveNotFound` and the file stays, so a staging file or a note beside the archives cannot be removed through it. A path outside the game's folder that does end in `.zip` is still the caller's responsibility (T-04-13: the UI passes a listing path).

### BHV-BACKUP-339 — The staging name the writers make is the name the sweep removes
- **Test:** `ArchiveStoreTests.The_staging_name_the_writers_make_is_the_name_the_sweep_removes` (Core tests)
- **Why it matters:** Review finding IN-03. The archive writer spelled the staging suffix as a literal while the store and the relocator each kept a private copy for the sweep, so one edit could have made the sweep stop matching and leftovers pile up silently. `ArchiveStore.StagingSuffix` and `ArchiveStore.NewStagingPath` are now the one spelling: the writer and the relocator name through it and the sweep matches on it. The engine and the relocator also share one `StagingAttempt` type for the file a call owns.

### BHV-BACKUP-343 — The sweep removes only the engine's own staging names
- **Test:** `ArchiveStoreTests.The_sweep_removes_only_the_exact_staging_name_and_leaves_a_foreign_zip_tmp_alone` (Core tests)
- **Why it matters:** Re-review finding WR-01, owner decision 2026-12-11. The sweep matched every `*.zip.tmp` in the game's folder, so another tool's work file or the user's own temp file named like that was deleted at the start of every backup and every relocation into the folder, and since the read-only clearing of BHV-BACKUP-341 even a file the user had marked read-only. The backup root is a folder the user chose and may hold other content. The sweep now deletes only the exact shape `NewStagingPath` makes: a dot, 32 hex digits and `.zip.tmp`. A foreign `notes.zip.tmp`, a read-only one, a name with 31 or 33 hex digits or a non-hex character, and v1's old timestamp-named staging file all survive; the engine's own stale file is removed.

### BHV-BACKUP-341 — A read-only staging file is swept like any other
- **Test:** `ArchiveStoreTests.A_read_only_staging_file_is_swept_like_any_other` (Core tests); the file seam has its own row in the physical file operations tests
- **Why it matters:** Review finding IN-07. A copy of a read-only archive carries the flag to its staging file, so on a failed verification or a lost race the delete threw access denied, the best-effort cleanup swallowed it and every later sweep failed the same way: the `.zip.tmp` stayed for ever with no signal. `DeleteFileAsync` now clears a read-only attribute before it deletes, as `DeleteDirectoryAsync` already did for the files of a tree. The side effect is deliberate: a user-confirmed delete of an archive marked read-only now succeeds instead of reporting access denied.

### BHV-BACKUP-344 — A delete that fails keeps the read-only flag
- **Test:** `PhysicalFileOperationsTests.DeleteFile_that_fails_on_a_read_only_file_puts_the_read_only_flag_back` (Core tests)
- **Why it matters:** Re-review finding WR-02. `DeleteFileAsync` clears a read-only attribute before it deletes (BHV-BACKUP-341). When the delete then failed, on a sharing violation that outlasted the retries or access denied by an ACL, the file stayed but its flag was gone, so a user-confirmed archive delete that reported the file as kept had silently removed the user's protection. The seam now restores the original attributes whenever the delete does not happen, before the retry and before the failure reaches the caller.

### BHV-BACKUP-345 — An archive name at the edge of the date range does not hide the game's folder
- **Test:** `ArchiveStoreTests.An_archive_name_at_the_edge_of_the_date_range_does_not_make_the_whole_folder_unreadable` and `ArchiveInstantTests.A_stamp_whose_offset_would_leave_the_date_range_is_read_as_utc_instead_of_throwing` (Core tests)
- **Why it matters:** Deep review finding WR-01. `ArchiveName.Parse` accepts any real date, and `DateTimeOffset(stamp, offset)` throws when the offset pushes the UTC time out of year 1 to 9999 (`0001-01-01_000000.zip` at UTC+1, `9999-12-31_235959.zip` west of UTC). The listing caught that as "cannot look", so one hand-named file made status report the folder as unavailable, skipped the game in every bulk run and kept the relocator from moving any of its archives. `ArchiveInstant.FromLocalStamp` is now total: a stamp whose offset would leave the range is read as UTC, and the archive lists like any other.

### BHV-BACKUP-346 — A backup root is not configured, available, a missing folder, or a volume that is offline
- **Test:** `ArchiveStoreTests.A_backup_root_that_is_null_empty_or_blank_is_not_configured`, `ArchiveStoreTests.An_existing_folder_is_available`, `ArchiveStoreTests.A_folder_that_does_not_exist_on_a_connected_volume_is_missing_with_or_without_its_parents_and_nothing_is_created`, `ArchiveStoreTests.A_path_on_a_drive_letter_that_is_not_mounted_is_volume_offline` (Windows only; the other leg skips with a `platform:` reason) and `ArchiveStoreTests.A_path_without_a_root_and_a_share_that_does_not_answer_are_volume_offline` (Core tests)
- **Why it matters:** R2-IN-04, PA-14. A backup folder on an unplugged drive and one that was never created need different words and different buttons: "connect the drive" against "the folder isn't there yet". `ArchiveStore.ProbeRoot` answers with `BackupRootPresence`: the folder exists, else its path root exists (the folder is missing and a backup can create it), else the volume is offline; a path without a root, such as a relative one, counts as offline. `IsRootReachable` is `ProbeRoot == Available`, so there is one rule, and the status verdict stays `BackupFolderNotAvailable` for all three unusable answers; `StatusEngine`, `RestoreEngine`, `ArchiveRelocator` and `RestoreRecovery` are unchanged. Two limits are recorded in the doc comment: access denied has no answer of its own, because `Directory.Exists` does not throw for it (a folder that denies access is available while its parent can be listed, and a folder below one that cannot be read counts as missing), and another disk mounted under the same drive letter looks like a missing folder. The second is why the App never offers a copy from a missing folder.

### BHV-BACKUP-347 — Asking about a backup root creates nothing and never throws
- **Test:** `ArchiveStoreTests.No_path_text_makes_the_probe_throw_or_create_anything` and `ArchiveStoreTests.A_path_with_invalid_characters_below_an_existing_volume_root_is_missing_like_any_other_absent_folder` (Core tests); the acceptance row of BHV-BACKUP-104 still holds
- **Why it matters:** BHV-BACKUP-104 for the new query. A status row asks it for every game, so it must not make a folder for each one, and a hand-edited backup root must not turn into an exception: an embedded null character, a bare drive, a prefix with nothing after it and a 5000-character path all answer one of the four values and leave the scratch folder as it was. A name with invalid characters below an existing volume root follows the normal rule and reads `FolderMissing` (measured; the review concern R-02 asked for this to be stated).

### BHV-BACKUP-356 — An archive dated in the future comes last
- **Test:** `ArchiveStoreTests.An_archive_dated_in_the_future_comes_last_and_not_first` (Core tests)
- **Why it matters:** Owner decision 2026-12-24. A backup made while the clock ran ahead (2031, say) stayed "the newest" until that date: Restore offered it first and every press of Back up wrote another archive of unchanged saves. An archive whose time lies more than a day after the clock is listed after all others.

### BHV-BACKUP-364 — A list that does not fit its archive does not decide the archive's place
- **Test:** `ArchiveStoreTests.A_v1_backup_with_a_stale_list_is_ordered_by_its_file_time_and_not_by_the_time_its_list_names` (Core tests; the v1.0.2 fixture beside a plain v1 backup, stamps and file times in the two orders of a repeated hour)
- **Why it matters:** D-04, code review 2026-12-29. A v1 backup over restored saves carries the creation time of the old version 2 backup. In a dispute within a day that time would put it behind archives older than it, and "Restore newest backup" would offer one of those. A list that does not fit (`RestoreArchiveInspector.ListMismatch`) counts like no manifest: the file time decides. It is asked only of an archive that is opened for the dispute anyway, and the answer is remembered like a time. A v1 backup that still matches its list in every point (nothing changed since the restore) cannot be told from a version 2 backup and keeps the listed time.
