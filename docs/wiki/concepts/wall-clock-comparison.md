---
type: concept
description: "How v1 decides whether a save folder is backed up: the save's newest write time against the archive time, both on the local wall clock, with the restored-archive hint and the cases where the clock misleads"
last_verified: 2026-12-11
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupComparer.cs#L12-L70@v1.0.2
  - src/SavegameBunker/Services/SaveStatusScanner.cs#L66-L83@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L196-L206@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L456-L462@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L510-L525@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L884-L890@v1.0.2
  - src/SavegameBunker/ViewModels/GameRowViewModel.cs#L105-L117@v1.0.2
  - src/SavegameBunker/ViewModels/RowActionsCoordinator.cs#L82-L93@v1.0.2
  - src/SavegameBunker/ViewModels/RowActionsCoordinator.cs#L156-L166@v1.0.2
  - src/SavegameBunker/ViewModels/StatusSweepCoordinator.cs#L115-L122@v1.0.2
  - SPEC.md#known-limits-of-the-promise
  - SPEC.md#2-save-status-and-backup-comparison
  - docs/DECISIONS.md#backup-and-restore
---

# Wall-clock comparison

The "is this game backed up?" verdict is not computed from content. It compares two times, and both come from
the local wall clock. This page holds what is compared, the exact rule, the hint that corrects it after a
restore, and the situations where the clock gives a wrong answer. The outcomes are held by the status contract
in [Status comparison](../behaviors/status-comparison.md); the decision itself is stated in
`SPEC.md#known-limits-of-the-promise`: the comparison informs a decision and never gates one, and every restore
is preceded by a safety backup whatever it says.

## The two times

- **The save's time** is the newest last-write time of any file the walk counts, read as the local
  `FileInfo.LastWriteTime` (`src/SavegameBunker/Services/SaveStatusScanner.cs#L66-L83@v1.0.2`). The folder's own
  time is never used, so adding an empty subfolder changes nothing, and this app's own archives, when they sit
  inside the save folder, are left out of the walk so a fresh archive cannot read as a newer save.
- **The archive's time** is `TakenAt`. A bare timestamp name is parsed as it was written, from
  `DateTime.Now` at the end of the backup (`src/SavegameBunker/Services/BackupService.cs#L196-L206@v1.0.2`). Any
  other name, which means every `-partial`, `-pre-restore` and `-N` archive and every hand-renamed one, takes the
  file's own last-write time (`#L510-L525`). Both are local times, and neither carries a zone
  ([Archive naming](archive-naming.md)).
- **Each archive entry also carries a time**, the source file's last-write time at the format's two-second
  resolution (`#L884-L890`, [Archive layout](archive-layout.md)). It is not part of the verdict. It matters after a
  restore, because the restored files get their time from it, within two seconds of the original.

Listing is newest `TakenAt` first, ties broken by path in descending, case-insensitive order
(`src/SavegameBunker/Services/BackupService.cs#L456-L462@v1.0.2`); the comparison reads position zero and applies
no sort of its own (BHV-STATUS-013 and 014).

## The rule

`BackupComparer.Compare` is pure: it takes the scan, whether the backup folder is reachable, the listing and an
optional restored-archive time, and checks in this order (`src/SavegameBunker/Services/BackupComparer.cs#L12-L70@v1.0.2`):

1. Backup folder unreachable: the verdict is "folder not available", whatever the save side says (BHV-STATUS-001).
2. Scan still running: "checking".
3. No saves found, a path error, or found saves with no write time: "no save data" (BHV-STATUS-008 to 012). A path error
   shares this bucket on purpose, because the row already shows a path error in its own style.
4. No archives: "never backed up" (BHV-STATUS-007).
5. A restored-archive time that differs from the newest archive's time: "saves changed since backup", with the span
   from that archive to the newest (BHV-STATUS-015). Restoring the newest archive itself is still "up to date"
   (BHV-STATUS-016); with no hint, only step 6 decides (BHV-STATUS-017).
6. The newest complete archive taken at or after the save's time: "up to date" (BHV-STATUS-002). Equality counts as
   up to date and one tick earlier does not (BHV-STATUS-005 and 006). There is no tolerance.
7. Otherwise, if the newest archive of any kind is at or after the save's time, that archive is partial: "last backup
   partial", never "up to date" (BHV-STATUS-003).
8. Otherwise "saves changed since backup", with the span from the newest archive to the save's time, which is
   positive here.

The archive time is taken after the archive is written and verified so that rule 6 holds for a backup that has just
succeeded: a time taken before the copy could be earlier than the newest file it captured and read as "changed"
(BHV-BACKUP-023 in [Backup archive](../behaviors/backup-archive.md)).

## The restored-archive hint

Restore replaces the save folder with an older archive's files, and with them their times. The safety backup taken a
moment earlier is newer than those times, so rule 6 alone would call the game "up to date" although the newest archive
holds the content that was just replaced. `RestoredArchiveTakenAt` names which archive the disk content matches
(`src/SavegameBunker/ViewModels/GameRowViewModel.cs#L105-L117@v1.0.2`). The row actions set it after a successful
restore and clear it after the row's next successful backup, and the status sweep passes it into `Compare`
(`src/SavegameBunker/ViewModels/RowActionsCoordinator.cs#L156-L166@v1.0.2`, `#L82-L93`,
`src/SavegameBunker/ViewModels/StatusSweepCoordinator.cs#L115-L122@v1.0.2`).

The hint is in memory on the row and is not saved anywhere. After a restart that follows a restore of an older archive,
rule 6 decides alone and can say "up to date" wrongly. This is a known weakness of v1, recorded as a reason for the
manifest design below (C2 of the milestone's design).

## Where the clock misleads

`SPEC.md#known-limits-of-the-promise` names the cases; the code adds two details.

- **Another machine or a clock change.** An archive taken on a machine with a different or wrong clock compares against
  this machine's save times, and a clock set back makes a new archive older than a save it just captured.
- **The hour that repeats.** When daylight saving time ends, the same wall-clock second occurs twice, so two backups can
  get the same name; the collision ladder keeps both, and their order in the list then rests on the tie-break above
  (`src/SavegameBunker/Services/BackupService.cs#L267-L271@v1.0.2`).
- **Names versus file times.** A suffixed archive is dated by its file's last-write time, which is not the number in the
  name. A copy tool that does not preserve last-write times would change an archive's `TakenAt` for those names and
  leave it unchanged for bare ones.

## What v2 does with it

Recorded decisions ([Design decisions](../../DECISIONS.md#backup-and-restore)), stated as requirements:

- The manifest stores per-file path, length, last-write time in UTC and SHA-256, and a creation time in UTC. The status
  compares path, length and last-write time against the newest complete archive's manifest, as a provisional answer that
  never hydrates cloud files. Equality, which is required before anything skips writing, is a full SHA-256 comparison.
- After extraction restore sets each file's last-write time from the manifest, so the status right after a restore says
  "up to date", and the in-memory hint is not needed for v2 archives.
- Legacy archives have no manifest. They keep the v1 verdict above, with a two-second tolerance, until the first v2 backup
  exists, and v1 mtime is never grounds for skipping a backup.
- Every clock read goes through `TimeProvider`, so a test sets the time instead of waiting for it.

The rules above are therefore requirements for the legacy path and history for the rest, which is why the acceptance suite
holds the comparison as a truth table over `Compare` (BHV-STATUS-001 to 018) and not through a clock.

## v2

The v2 `StatusEngine` ([Status diff and need rules](../behaviors/status-diff.md), BHV-STATUS-120 to 141) takes its verdict from
the manifest `Diff` of the newest complete v2 archive, with exact times (assumption A1), so the clock rule above no longer
decides anything for a game that has one. The legacy rule applies only until the first complete v2 archive exists: it runs
over every listed archive when none has a manifest, and any complete v2 archive wins even over a newer legacy one
(BHV-STATUS-124 and 125). It does not run when a listed archive is or may be a v2 archive whose manifest could not be read: that game is "not fully checked" (BHV-STATUS-140). A list of files that does not fit its own archive, as a v1 backup over restored saves carries it, counts as one that could not be read (BHV-STATUS-152). The restored-archive hint is no longer needed once a v2 baseline exists, because the manifest comparison
says the same thing exactly; the engine passes it to the legacy rule only and ignores it otherwise (C2, BHV-STATUS-126). A set
that was proved equal by content reads up to date even when its times moved (BHV-STATUS-122, OD24).
