---
type: case
description: "A backup that could not read part of the save folder was reported as a plain success, because verification re-derived its expectation with the same blind walk"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - 5c94f3c
  - 61a8a6e
  - 84e6292
  - src/SavegameBunker/Services/BackupService.cs#L140-L184@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L848-L905@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L53-L190@v1.0.2
  - .planning/ROADMAP.md@v1.0.2
---

# An incomplete backup verified clean

- **Status:** fixed in v1
- **Severity:** high: a backup missing files was presented as complete
- **Found:** 2026-11-17, in the post-release audit rounds R1 and R2 (items A1 and A2 in the commit subjects; the audit text is not in the repository)
- **Fixed in:** `5c94f3c` (A1, walk reports what it skips), `61a8a6e` (A2, one locked file no longer aborts the backup), `84e6292` (2026-11-25, the archive is named `-partial` and a backup that read nothing fails)
- **Area:** backup, directory walk, verification

## Symptom

A subtree that was unreadable or vanished during the walk was silently left out. The archive was written, verified and
reported as a plain success with no hint that files were missing. A restore replaces the whole save folder with the
archive, so a file missing from the archive does not come back.

## Root cause

Two things combined. The walk's per-directory handlers dropped a failing subtree without a trace. And verification
rebuilt the set of files it expected by running the same walk again, so it dropped the same subtree and agreed with
the archive (`5c94f3c` commit message). Verification measured the archive against the walk, not against the save
folder.

## How it was found

By the post-release audit rounds of 2026-11-17 (`.planning/ROADMAP.md@v1.0.2`). A1 and A2 are separate findings: A1 is the
silent walk, A2 is `File.OpenRead` sitting outside any recovery, so one locked file threw out of the whole backup. No
failing user session is recorded for either.

## Reproduction

Back up a save folder in which one file is held open by another program with exclusive access, or one subfolder denies
read access. v1 before the fix: the first case aborts the backup (A2), the second yields a clean "backed up" message
(A1).

## Fix

`DirectoryWalk.ForEachFile` takes a skip callback that fires for every path it could not read. Deliberate skips by rule
(links, excluded folders) are never reported. The backup collects the skipped paths, appends a warning naming up to
five of them, and removes them from verification's expected set so verification does not demand what was knowingly
left out. A file that cannot be opened is skipped the same way instead of aborting (`61a8a6e`). It is a warning and not
a failure on purpose: a locked junk file must not turn an otherwise complete backup into a refusal (`5c94f3c`). On
2026-11-25 a backup with skipped paths also got `-partial` in its name, and a backup that could read no file at all
fails and writes nothing (`84e6292`).

## Regression guard

BHV-BACKUP-008, BHV-BACKUP-009 and BHV-BACKUP-011 in [Backup archive](../behaviors/backup-archive.md), and the
promise on [A partial archive is named](../invariants/partial-archive-is-named.md).

## How to spot this class of problem

A check that computes its expected value by the same method that produced the actual value cannot fail on that
method's blind spot. If a failure path is "skip and carry on", ask where the skip is reported and whether anything
downstream treats the result as complete.

## Related

- [Files locked during a backup](../pitfalls/files-locked-during-backup.md)
- [Verification must be independent](../pitfalls/verification-must-be-independent.md)
- [Backup archive](../behaviors/backup-archive.md)
- [Archive layout](../concepts/archive-layout.md)
- [A partial archive is named](../invariants/partial-archive-is-named.md)
