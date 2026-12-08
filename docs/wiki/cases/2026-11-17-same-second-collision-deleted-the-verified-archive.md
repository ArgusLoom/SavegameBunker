---
type: case
description: "A backup whose final name was already taken threw, and the surrounding cleanup deleted the archive that had just been written and verified"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - 89de244
  - 70e0458
  - src/SavegameBunker/Services/BackupService.cs#L246-L303@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L31-L37@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L1239-L1281@v1.0.2
  - .planning/ROADMAP.md@v1.0.2
---

# A name collision made the backup destroy its own output

- **Status:** fixed in v1
- **Severity:** high: a successful, verified backup ended with no archive
- **Found:** 2026-11-17, in the post-release audit rounds of that day (the commit subject carries the audit number A4; the audit text itself is not in the repository)
- **Fixed in:** `89de244` (collision ladder), `70e0458` (the ladder's limit gets its own message, 2026-11-17)
- **Area:** backup, final rename

## Symptom

Two backups of one game that finished in the same wall-clock second asked for the same file name. The second one
failed at the last step, and the archive it had written and verified was deleted. The code also names a second cause
of a repeated second: the clock going back when daylight saving time ends
(`src/SavegameBunker/Services/BackupService.cs#L267-L271@v1.0.2`).

## Root cause

The final step moved the verified staging file to `<timestamp>.zip` with the two-argument `File.Move`, which refuses to
overwrite. The exception went to the backup's general catch, and that catch deletes the staging file, the same cleanup
it applies to a failed backup. The cleanup could not tell "the name was taken" from "the write failed" (`89de244`
commit message).

## How it was found

By the post-release audit, as item A4 (`89de244` subject; `.planning/ROADMAP.md@v1.0.2` dates the rounds 2026-11-17). No user report is recorded.

## Reproduction

Back up the same game twice within one second, or pre-create the target name. v1 before the fix: the second call
returns a failure and no second archive remains.

## Fix

The final move retries with `-1`, `-2` and so on, up to `MaxRenameRetries = 100`; any other failure reaches the
existing catch unchanged (`89de244`). The listing still shows a suffixed archive because a name that is not a bare
timestamp falls back to the file's last-write time. A later fix named the limit: at the 101st attempt the backup fails
with "rename retry limit reached" instead of reporting a disk error, and still deletes the staging file and leaves every
existing archive alone (`70e0458`, two boundary tests at
`tests/SavegameBunker.Tests/BackupServiceTests.cs#L1239-L1281@v1.0.2`).

## Regression guard

BHV-BACKUP-022 in [Backup archive](../behaviors/backup-archive.md). The limit of 100 is v1's choice and is not
pinned; the two boundary tests are listed as implementation detail in
[Unmapped v1 tests](../behaviors/unmapped-v1-tests.md).

## How to spot this class of problem

A cleanup `catch` that runs after an operation that already succeeded is a destructive path. Where a name is built from
a clock, ask what happens when the clock yields the same value twice, and make the final publish step refuse to
overwrite and retry instead of throwing into a catch-all.

## Related

- [Same-second archive names](../pitfalls/same-second-archive-names.md)
- [Archive naming](../concepts/archive-naming.md)
- [Backup archive](../behaviors/backup-archive.md)
