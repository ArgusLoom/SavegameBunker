---
type: invariant
description: "Backup, the empty-check and the status scan never walk into a junction or symlink, while OneDrive cloud files and folders are ordinary data"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/ReparseFile.cs#L5-L77@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L5-L25@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L95-L158@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L141-L149@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L168-L200@v1.0.2
  - SPEC.md#known-limits-of-the-promise
  - docs/DECISIONS.md#owner-decisions-od-numbers
verified_by:
  - BHV-BACKUP-019
  - BHV-BACKUP-020
  - BHV-BACKUP-109
  - BHV-RESTORE-004
  - BHV-RESTORE-041
  - BHV-STATUS-025
---

# Links are never followed

## Promise

A junction or directory symbolic link inside a save folder is not entered, and a file symbolic link is
not archived, counted or treated as content. A OneDrive cloud folder or Files On-Demand placeholder is
reparse-flagged but is not a link and is backed up like any other data.

## Why

The rule is stated in [SPEC, known limits of the promise](../../../SPEC.md#known-limits-of-the-promise).
A link next to the saves must not silently pack Documents or SSH keys into a backup zip, and a link
pointing back up the tree must not make a walk run forever. The opposite error is as bad: skipping a
OneDrive folder would leave real save data out of every backup while restore still replaces it.

## Failure modes it guards against

- `ZipFile.CreateFromDirectory` follows directory junctions and would archive whatever they point at;
  v1 therefore uses its own walk (`src/SavegameBunker/Services/BackupService.cs#L141-L149@v1.0.2`).
- A self-referencing junction making the empty-check, the status scan or the walk recurse forever.
- Personal data outside the save folder ending up in a shared backup.
- Treating every reparse-flagged item as a link: `FileAttributes.ReparsePoint` is also set by OneDrive.
  Only `FileSystemInfo.LinkTarget` is resolved for a real symlink or junction, so it is the test.
- Reading an all-junction save folder as holding data. It reads as empty and the backup is refused.

## v1 behaviour

- `ReparseFile.IsSymlink` is true only for a reparse-flagged file with a `LinkTarget`.
  `ReparseFile.IsLinkDirectory` is true only for a reparse-flagged directory with a `LinkTarget`
  (`src/SavegameBunker/Services/ReparseFile.cs#L5-L31@v1.0.2`).
- `DirectoryWalk` is the one walk that `SaveStatusScanner` and `BackupService` share, so the rule cannot
  drift between them. It skips a file symlink and never enters a link directory
  (`src/SavegameBunker/Services/DirectoryWalk.cs#L95-L158@v1.0.2`).
- `ReparseFile.HasAnyFile`, the empty-check used by backup and by restore's safety-backup decision,
  applies the same two predicates (`src/SavegameBunker/Services/ReparseFile.cs#L44-L76@v1.0.2`).
- Restore of an older archive that did follow junctions (built before the rule) still extracts whatever
  that archive holds.
- A mixed folder is backed up without the junction's target.

## v2 change

**OD17** covers the one place v1 does not apply the rule: a save folder that is itself a link.
`RestoreService` calls `Directory.Move` on the save-folder path as given (`src/SavegameBunker/Services/RestoreService.cs#L168-L200@v1.0.2`),
so a user who redirected a save folder to another drive may find the link moved and a real folder put in
its place, with the saves silently on the link's drive. This is read from the code only; no v1 test
covers it and v1 is deliberately not investigated or patched. v2 resolves the link once, runs the swap
at the link's target with staging and aside folders beside the target, and never moves or replaces the
link itself. The ported acceptance test carries the OD17 trait and was skipped on `V1Driver`.

The rest of this invariant carries over unchanged: no link is followed, and the cloud-placeholder rule
stays.
