---
type: concept
description: "How junctions, symlinks and OneDrive cloud placeholders differ at the filesystem level and how v1 treats each: skipped link, followed link or ordinary data"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/ReparseFile.cs#L5-L77@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L1-L30@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L95-L190@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L536-L548@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L98-L110@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L168-L205@v1.0.2
  - SPEC.md#known-limits-of-the-promise
  - ../sources/windows-reparse-points-and-cloud-files.md
  - docs/DECISIONS.md#owner-decisions-od-numbers
---

# Reparse points

A reparse point is a filesystem object that Windows resolves to something else on access. Three kinds meet
the backup engine, and only two of them are links. Telling them apart is the whole mechanic: treating all
three as links drops real save data, and treating none as links lets a backup walk out of the save folder.
The promise built on this is [Links are never followed](../invariants/links-are-never-followed.md); the
research behind the Windows side is summarised in
[Windows reparse points and cloud files](../sources/windows-reparse-points-and-cloud-files.md).

## The three kinds

| Kind | Sets `FileAttributes.ReparsePoint` | `LinkTarget` resolves | v1 treats it as |
|------|------------------------------------|-----------------------|-----------------|
| Directory junction | yes | yes (mount point) | A link: never entered |
| Symbolic link (file or directory) | yes | yes (symlink) | A link: a file is not archived or counted, a directory is never entered |
| OneDrive Files On-Demand placeholder, file or folder | yes | no | Ordinary data: archived, counted and walked |

The test is `FileSystemInfo.LinkTarget`, not the attribute. The attribute is set by all three, so using it
alone would skip a cloud folder; `LinkTarget` is resolved by the OS only for an actual junction or symbolic
link, and a cloud placeholder never has a target, whether or not its content is downloaded
(`src/SavegameBunker/Services/ReparseFile.cs#L5-L31@v1.0.2`). Two predicates hold the rule for the whole
code base, `ReparseFile.IsSymlink` for files and `ReparseFile.IsLinkDirectory` for directories.

## Where v1 applies the rule

- **The walk.** `DirectoryWalk.ForEachFile` skips a file symlink and never enters a link directory. It is the
  one walk shared by backup, the archive verification, the size figure and the status scan, so a self-referencing
  junction cannot make any of them run forever (BHV-STATUS-025 in
  [Save status scan](../behaviors/save-status-scan.md); `src/SavegameBunker/Services/DirectoryWalk.cs#L95-L190@v1.0.2`).
- **The empty check.** `ReparseFile.HasAnyFile` applies the same two predicates, so a folder holding only a
  symlinked file reads as empty and the backup is refused rather than written empty (BHV-BACKUP-020 in
  [Backup archive](../behaviors/backup-archive.md)). The walk and the empty check must agree or a backup could
  succeed with an empty archive.
- **Mixed folders.** A real file next to a junction is backed up without the junction's target, so a link beside
  the saves cannot pack Documents or SSH keys into an archive (BHV-BACKUP-019). The size figure skips links
  exactly as the archive does (BHV-BACKUP-109 in
  [Backup size and progress](../behaviors/backup-size-and-progress.md)).
- **Restore.** Extraction writes real files. An archive built before the rule existed, which followed junctions,
  still extracts whatever it holds (`SPEC.md#known-limits-of-the-promise`).

## Why a cloud placeholder is not a link

Skipping a placeholder folder would leave real save data out of every backup and safety backup, while
restore's replace step still removes it. A placeholder file is read like any other file, and the OS fetches
its content on read (`SPEC.md#known-limits-of-the-promise`). A placeholder cannot be created in the acceptance
suite: the capability probe always reports `platform: cloud-placeholder creation unproven ...`, so the rule is
covered by reading `LinkTarget`'s documented semantics and the code, not by a running test
([Layout generators](layout-generators.md), decision UD-2).

## Two limits of the rule in v1

Both are read from the code. No v1 test runs either, and owner decision OD17 (2026-12-07) is that v1 is not
investigated or patched for them; v2 closes both by design and proves it with its own tests, tagged `OD17`
and was skipped against `V1Driver`.

- **The walk root is entered even if it is a link.** `ForEachFile` checks every subfolder with
  `IsLinkDirectory` but begins at `rootDir` without checking it (`src/SavegameBunker/Services/DirectoryWalk.cs#L186-L190@v1.0.2`),
  so a save folder that is itself a junction is read through, and its contents are the target's.
  Restore is where this bites: it moves the save-folder path aside with `Directory.Move` and moves the new tree
  into the same path (`src/SavegameBunker/Services/RestoreService.cs#L168-L205@v1.0.2`), so a link at that path
  is moved and a real folder put in its place, and the saves end on the link's drive.
- **An unreadable subfolder reads as "no files".** `HasAnyFile` skips a subfolder that throws while it is being
  listed (`src/SavegameBunker/Services/ReparseFile.cs#L44-L76@v1.0.2`). Restore owes a safety backup only when
  `HasAnyFile` is true (`src/SavegameBunker/Services/RestoreService.cs#L105@v1.0.2`), so a save folder whose only
  files sit in an unreadable subfolder looks like "nothing to protect". Backup uses the same check, which is why
  only an unreadable top-level folder is reported separately from an empty one (BHV-BACKUP-016).

## What v2 keeps and changes

The rule itself carries over unchanged: a junction or symlink is never followed, a placeholder is data. What
changes ([Design decisions](../../DECISIONS.md#owner-decisions-od-numbers), OD17): a save folder that is itself a link is resolved once
and the swap runs at the link's target with the staging and aside folders beside the target, the link itself never
moved; and "access denied" is never "empty", so a folder counts as having nothing to protect only when it is provably
missing or every entry was read and none is a file to back up.

## Building these layouts in tests

A junction needs no privilege on NTFS and is built with `mklink /J`; a symbolic link needs an elevated token or
Developer Mode and otherwise skips with a `platform:` reason; the placeholder cannot be built. The generators,
their probes and the cleanup that unlinks a junction before deleting are on [Layout generators](layout-generators.md).
