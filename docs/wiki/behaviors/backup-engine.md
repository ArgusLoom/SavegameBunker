---
type: behavior
description: "The v2 backup engine's own behaviours, starting with the archive manifest: its round trip to a snapshot, the fail-closed refusals, the size cap, deterministic bytes, UTF-8 without a BOM and no archive kind"
last_verified: 2026-12-11
status: stable
applies_to: v2
sources:
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/04-backup-and-status/04-RESEARCH.md
---

# Backup engine

Entries for the v2 backup engine as it is built in phase 4, in the order the plans land them. This first batch is the
manifest format (BAK-01); the shape itself is on [Archive manifest](../concepts/archive-manifest.md). The tests hold the
behaviour and this page maps each ID to its test. Later plans add BHV-BACKUP-220 to 319 here. The v1 archive behaviours
stay on [Backup archive](backup-archive.md).

### BHV-BACKUP-201 — A snapshot survives the manifest round trip
- **Test:** `ManifestTests.A_snapshot_survives_manifest_serialization_and_parsing_with_content_level_equality` (Core tests)
- **Why it matters:** The manifest is the record of what an archive holds, so reuse and status compare it with a live folder through `Diff.Compare`; if a snapshot did not come back equal at content level, every later comparison would be wrong.

### BHV-BACKUP-202 — A malformed, unsupported or hostile manifest is refused
- **Test:** `ManifestTests.A_manifest_that_is_malformed_unsupported_or_hostile_is_refused_and_never_throws` (Core tests, one row per refusal)
- **Why it matters:** A manifest inside an archive is untrusted input. Traversal and reserved names, duplicate spellings of one file, bad hashes, lengths and times, an unknown version and a completeness flag that contradicts the skipped list are all refused with `ArchiveManifestInvalid`, and the parser never throws. The duplicate rows include an NFC/NFD pair, so they hold on Linux too.

### BHV-BACKUP-203 — The size cap applies before parsing
- **Test:** `ManifestTests.A_manifest_over_the_size_limit_is_refused_before_it_is_parsed` (Core tests)
- **Why it matters:** A reader that took any size could be stalled by a crafted archive. The cap is 64 MiB (`Manifest.MaxBytes`), far above any real manifest.

### BHV-BACKUP-204 — A manifest with no files can still be valid
- **Test:** `ManifestTests.A_manifest_with_no_files_is_accepted_when_it_holds_an_empty_directory_or_a_skipped_entry` (Core tests)
- **Why it matters:** A save set made only of an empty folder, or of files that were all unreadable, is a real partial or minimal archive; refusing it would hide a backup that exists.

### BHV-BACKUP-205 — The bytes do not depend on walk order
- **Test:** `ManifestTests.The_bytes_do_not_depend_on_the_order_the_folder_was_walked_in` (Core tests)
- **Why it matters:** Files, empty directories and skipped paths are sorted by path with an ordinal comparison, so two backups of one unchanged folder write the same manifest.

### BHV-BACKUP-206 — Serializing again never changes a byte
- **Test:** `ManifestTests.Serializing_a_parsed_manifest_gives_the_same_bytes_and_so_does_a_second_serialization` (Core tests)
- **Why it matters:** Read-then-write must be a no-op, or a tool that only verifies an archive could still alter what it checks.

### BHV-BACKUP-207 — UTF-8 without a BOM, non-ASCII paths survive
- **Test:** `ManifestTests.The_manifest_is_utf8_without_a_byte_order_mark_and_non_ascii_paths_survive` (Core tests)
- **Why it matters:** A path with a non-ASCII letter and a surrogate pair is a normal save file name on a Windows machine, and it has to come back as the same name.

### BHV-BACKUP-208 — No archive kind and no pre-restore marker
- **Test:** `ManifestTests.The_manifest_names_no_archive_kind_and_no_pre_restore_marker` (Core tests)
- **Why it matters:** OD15: the file name carries the kind, so the manifest never has a second statement of it that could disagree.
