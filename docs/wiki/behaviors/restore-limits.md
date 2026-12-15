---
type: behavior
description: "What restore refuses before it writes anything: archives over 100,000 files or 32 GB declared, and layouts where replacing the save folder would delete archives (refused for more layouts in v2, OD1)"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/RestoreService.cs#L22-L27@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L67-L92@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L242-L310@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L236-L254@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L758-L945@v1.0.2
  - SPEC.md#4-restore
  - SPEC.md#known-limits-of-the-promise
  - docs/DECISIONS.md#backup-and-restore
---

# Restore limits

Entries for the two things restore refuses before it extracts or writes anything: an archive that declares more than
100,000 files or more than 32 GB uncompressed (a zip-bomb guard, not a size limit on legitimate saves), and a layout in
which replacing the save folder would delete the archives themselves. In v1 both refusals come before the stale sweep and
the safety backup, and the outcome is `Failed` (never `Declined`). A layout refusal also comes before the question, so no
question is recorded and nothing below the test's root changes; the limit tests assert the failure, the untouched saves and
the absence of staging folders, and leave open whether a later engine asks first. See [Untrusted archive limits](../invariants/untrusted-archive-limits.md) for why an archive is
untrusted input and [Destination is the user's choice](../invariants/destination-is-the-users-choice.md) for the layouts.

The v1 tests of the limits called an internal helper with a cap of two files or nine bytes, because a real archive over the
cap is expensive to write. The contract tests the cap the user meets, through a restore. An archive over the entry cap is a
real archive of 100,001 empty files, which costs a fraction of a second. An archive over the size cap is a well-formed zip
whose central directory declares nine stored files of just under 4 GiB each (33.75 GiB) and holds none of their data, which
is what a zip bomb is: the declared sizes are all a limit check may trust before it extracts. Entries stay below 4 GiB so no
ZIP64 record is needed. The edge of each cap is held by a restore that is declined at the question, so nothing is extracted
and the edge costs no extraction.

Two layouts that v1 restored into are refused by v2 (OD1, requirement CAT-03: the check runs again before every backup and
every restore swap). The archive in every layout test of this page is a copy of `Fixtures/archives/v1/plain.zip` placed in the
game's archive folder, because v2 refuses the backup that v1 used to make one in these layouts. The refusal itself is the same
in both engines for the layouts v1 also refused.

### BHV-RESTORE-007 — A backup folder inside the save folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): restore replaces the save folder wholesale, and every archive of the game, the safety copy included, would go with it. The result is `LayoutOverlap`, no question is asked and no file below the root changes. v1 made its archive by backing up into the layout, which OD1 refuses; the archive here is the fixture, so the assertion is v1's own.

### BHV-RESTORE-029 — A normal backup is within the limits
- **Test:** `RestoreContract.ExceedsArchiveLimits_is_false_for_a_normal_backup` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_is_false_for_a_normal_backup@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the caps are a guard against bombs and never refuse an archive this engine wrote. Held through a restore of a backup the driver just made, which ends `Restored`, not `ArchiveTooLarge`.

### BHV-RESTORE-030 — An archive over 100,000 files is refused before extraction
- **Test:** `RestoreContract.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a decompression bomb must not fill the save volume during extraction. A 100,001-file archive fails with `ArchiveTooLarge` naming the game, the save folder is byte-identical and no staging folder appears. v1's own tests asserted the helper's boolean with a cap of two; the SPEC number is what a user meets.

### BHV-RESTORE-031 — An archive declaring more than 32 GB is refused before extraction
- **Test:** `RestoreContract.ExceedsArchiveLimits_trips_when_uncompressed_size_exceeds_the_cap` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_uncompressed_size_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the check reads declared sizes from the central directory without extracting, so a few bytes on disk can claim 33.75 GiB and are refused. Same end state as BHV-RESTORE-030.

### BHV-RESTORE-032 — A refused restore with the backup folder inside the save folder deletes nothing
- **Test:** `RestoreContract.A_refused_restore_with_the_backup_folder_inside_the_save_folder_deletes_nothing` (acceptance suite)
- **Ported from:** `RestoreServiceTests.A_refused_restore_with_the_backup_folder_inside_the_save_folder_deletes_nothing@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): the archive, every other archive, the save files and the backup folder itself survive a refused restore, and no restore folder appears beside the save folder.

### BHV-RESTORE-033 — A backup folder equal to the save folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_backup_folder_is_the_save_folder_and_every_archive_survives` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_backup_folder_is_the_save_folder_and_every_archive_survives@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): the game's archive folder lies inside a save folder that is also the backup folder, so replacing it would delete every archive.

### BHV-RESTORE-034 — A save folder that is the game's own archive folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_save_folder_is_the_games_own_archive_folder_and_every_archive_survives` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_save_folder_is_the_games_own_archive_folder_and_every_archive_survives@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): v1 supports backing up in this layout, but replacing the folder that holds the archives is refused before the first write, so the safety backup never happens either.

### BHV-RESTORE-035 — A save folder that is another game's archive folder refuses the restore
- **Test:** `RestoreContract.Restore_is_refused_when_the_save_folder_is_another_games_archive_folder` (acceptance suite)
- **Ported from:** `RestoreServiceTests.Restore_is_refused_when_the_save_folder_is_another_games_archive_folder@v1.0.2`
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): a save folder directly in the backup root that holds archives this app wrote would lose them with the folder, so restore refuses it; a save folder that merely sits in the backup root and holds none stays restorable in v1.

### BHV-RESTORE-036 — A save folder inside the backup folder is refused
- **Test:** `RestoreContract.A_save_folder_inside_the_backup_folder_round_trips_its_subfolders_through_restore` (acceptance suite; skipped on v1 with `decision:OD1`)
- **Ported from:** `RestoreServiceTests.A_save_folder_inside_the_backup_folder_round_trips_its_subfolders_through_restore@v1.0.2`
- **Replaced v1 behaviour:** v1 restored into a save folder `Documents/My Games/X` with the backup folder `Documents`, handing back every subfolder, because the archives lay outside the folder it replaced (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L903-L922@v1.0.2`, `src/SavegameBunker/Services/RestoreService.cs#L288-L310@v1.0.2`). v2 refuses the layout (OD1): `LayoutOverlap`, no question, and the saves, the subfolder files and the archive are byte-identical
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): CAT-03 narrows "honoured without comment" to layouts that do not overlap, because a backup folder that contains a save folder can be swept with it.

### BHV-RESTORE-037 — A save folder inside its own archive folder is refused
- **Test:** `RestoreContract.A_save_folder_inside_its_own_archive_folder_round_trips_its_subfolders_through_restore` (acceptance suite; skipped on v1 with `decision:OD1`)
- **Ported from:** `RestoreServiceTests.A_save_folder_inside_its_own_archive_folder_round_trips_its_subfolders_through_restore@v1.0.2`
- **Replaced v1 behaviour:** v1 restored into `b3/x/saves` with the archive folder `b3/x`, kept the original archive and wrote a second one for the safety backup (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L925-L945@v1.0.2`). v2 refuses the layout (OD1): `LayoutOverlap`, no question, and the saves and the one archive are untouched
- **Why it matters:** [Destination is the user's choice](../invariants/destination-is-the-users-choice.md): the same containment rule as BHV-RESTORE-036, one level down.

### BHV-RESTORE-038 — An archive at exactly 100,000 files is not refused for its size
- **Test:** `RestoreContract.An_archive_with_exactly_the_entry_cap_is_not_refused_as_too_large` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the cap is "more than" 100,000, so an archive at the cap restores. v1's second half asserted that a cap of three accepts three entries; this is the SPEC-sized version, with the question declined so no 100,000 files are extracted.

### BHV-RESTORE-039 — An archive declaring just under the size cap is not refused for its size
- **Test:** `RestoreContract.An_archive_declaring_just_under_the_size_cap_is_not_refused_as_too_large` (acceptance suite)
- **Ported from:** `RestoreServiceTests.ExceedsArchiveLimits_trips_when_uncompressed_size_exceeds_the_cap@v1.0.2`
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): the size cap is "more than" 32 GB. Eight entries of just under 4 GiB declare 30 GiB and are accepted; v1's second half asserted that a cap of ten bytes accepts ten. The exact edge of 32 GiB needs a ZIP64 record and is not built.

### BHV-RESTORE-080 — A legacy archive restores through the same order and is verified
- **Test:** `RestoreLegacyArchiveTests.A_v1_archive_is_inspected_asked_about_extracted_verified_and_swapped_in_and_leaves_nothing_behind` (Core tests, both legs; the archive is the v1 fixture `Fixtures/archives/v1/plain.zip`, linked into the test output)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): an archive without `.savegamebunker/manifest.json` (a v1 archive, or one the user renamed) is not refused. `RestoreArchiveInspector` reads only its central directory and plans the extraction from it (each entry's declared length, no time of its own: the extractor keeps the ZIP time), the question is asked, and the staging tree is checked against the central directory by CRC-32 and length (BHV-RESTORE-086) before the swap. The saves equal the fixture's entries, and no sibling folder and no journal remain.

### BHV-RESTORE-086 — Legacy verification compares the CRC-32 of each extracted file with the central directory
- **Test:** `Crc32Tests.The_check_value_of_the_standard_test_string_is_0xCBF43926_and_empty_input_is_zero`, `An_input_split_into_three_calls_gives_the_value_of_one_call`, `The_crc_of_a_stream_equals_the_crc_a_zip_writer_stored_in_the_central_directory` (Core tests, both legs)
- **Why it matters:** [Untrusted archive limits](../invariants/untrusted-archive-limits.md): a legacy archive has no hashes, and .NET 10 does not check an entry's CRC while it reads the entry (measured on 10.0.16: a stored entry with one flipped byte reads without error). Hashing the entry stream against the file extracted from that same stream could therefore never catch a damaged byte. `ExtractionVerifier.VerifyLegacyAsync` computes the CRC-32 and length of each extracted file with a small table-driven `Crc32` (polynomial `0xEDB88320`; no package, the two-package rule) and compares them with `ZipArchiveEntry.Crc32` and `Length` from the central directory. A CRC detects damage, not deliberate tampering, which is enough because the archive itself is the user's source of truth.
