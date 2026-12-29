---
phase: 09-cutover
reviewed: 2026-12-29T03:00:00Z
depth: standard
files_reviewed: 37
files_reviewed_list:
  - .github/workflows/pages.yml
  - .github/workflows/release.yml
  - .github/workflows/test.yml
  - .github/workflows/wiki-lint.yml
  - build/notices/dotnet-wpf.txt
  - build/notices/header.txt
  - scripts/lint-wiki.ps1
  - src/.editorconfig
  - src/Directory.Build.props
  - src/SavegameBunker.App/Infrastructure/ThemeTokens.cs
  - src/SavegameBunker.App/Properties/Strings.Designer.cs
  - src/SavegameBunker.App/Properties/Strings.resx
  - src/SavegameBunker.App/SavegameBunker.App.csproj
  - src/SavegameBunker.App/ViewModels/BackupActions.cs
  - src/SavegameBunker.App/ViewModels/BulkSummary.cs
  - src/SavegameBunker.App/ViewModels/RestorePromptText.cs
  - src/SavegameBunker.App/ViewModels/RowListViewModel.cs
  - src/SavegameBunker.App/ViewModels/VerdictBandViewModel.cs
  - src/SavegameBunker.App/Views/AboutView.xaml
  - src/SavegameBunker.App/Views/MainWindow.xaml
  - src/SavegameBunker.App/Views/VerdictBandView.xaml
  - src/SavegameBunker.App/app.manifest
  - src/SavegameBunker.Core/Backup/ArchiveRelocator.cs
  - src/SavegameBunker.Core/Backup/ArchiveStore.cs
  - src/SavegameBunker.Core/Backup/BackupEngine.cs
  - src/SavegameBunker.Core/Backup/Diff.cs
  - src/SavegameBunker.Core/Backup/EnsureBackupResult.cs
  - src/SavegameBunker.Core/Backup/RestoreLimits.cs
  - src/SavegameBunker.Core/Backup/StatusEngine.cs
  - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
  - src/SavegameBunker.Core/KnownGames/KnownGamesRanking.cs
  - src/SavegameBunker.Core/Layout/LayoutChecker.cs
  - src/SavegameBunker.Core/Restore/IRestoreEngine.cs
  - src/SavegameBunker.Core/Restore/RecoveryFacts.cs
  - src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs
  - src/SavegameBunker.Core/Restore/RestoreEngine.cs
  - src/SavegameBunker.Core/Restore/RestoreRecoveryTable.cs
findings:
  critical: 1
  warning: 3
  info: 3
  total: 7
  necessity: 0
status: fixed
---

# Phase 9: Code Review Report

**Reviewed:** 2026-12-29
**Depth:** standard, deep for the restore and release parts
**Files Reviewed:** 37 (diff `82010f8..HEAD` without the deleted v1 trees, and the code around it; test changes read for
findings but not counted)
**Status:** issues_found

## Summary

No path was found that loses a save, restores a stale-list or damaged archive without the question, or lets a branch run
publish. One defect needs a fix before the tag: the stale-list rule of D-04 reached the restore inspector and the status,
but not the reuse decision of the backup. A recognised v1 backup can therefore be reused as "Already backed up" and as the
safety copy, and the status of the game never settles. CR-01 and WR-02 were reproduced with two temporary tests in a scratch
clone; nothing in the main tree was built, run or changed.

Checked and found in order:

- The restore limits are counted as the inspector counts them: the same three thresholds with the same `>`, one manifest entry
  in the reserved folder, one folder entry per empty folder, no overflow for lengths that were read from real files.
- A recognised archive always carries the extra line in the single and the several-games question. An archive that could only be
  read after the safety copy and turns out stale ends the restore before the journal. Damaged payload fails CRC-32 or SHA-256.
- `release.yml`: `release`, `attest` and `pages` cannot run on a branch ref. Write permissions are on the jobs that need them
  only. No `${{ }}` value is expanded inside a script body. The `github-pages` environment allows `v*` tags (read from the
  repository settings), so the Pages deploy from the tag is not refused. The license file names used by the notices step exist
  with that spelling in the local package cache.
- `CHANGELOG.md` dates 2.0.0 as 2027-01-01 (owner's answer). The exe and the release notes carry that date whenever the tag is
  pushed.

## Critical Issues

### CR-01: A v1 backup recognised as stale is still reused, so "Back up" never settles the game

**File:** `src/SavegameBunker.Core/Backup/BackupEngine.cs:296` (in `TryReuseAsync`), with
`src/SavegameBunker.Core/Backup/StatusEngine.cs:264-281` and `src/SavegameBunker.Core/Restore/RestoreArchiveInspector.cs:393-420`

**Introduced:** this phase (D-04).

**Input:** 1.0.2 restores a version 2 backup A. The game writes one of its files again with the same bytes (a newer time; games
do this with settings files at every start). 1.0.2 backs up: archive B. Open in 2.0.0.

**Wrong result:** `RestoreArchiveInspector` calls B stale, because a save is newer than the list. The status passes B over for
the same reason. `TryReuseAsync` reads B with the unfiltered `ReadManifestAsync`, finds paths, lengths and SHA-256 equal, and
`ArchiveVerifier` accepts B because it never looks at entry times. Observed in the probe:

```
before=Changed press=EnsureBackupReused reused=<B> after=Changed press2=EnsureBackupReused
```

- "Back up" says "Already backed up" and the row stays "Changed since last backup" (with A present) or "Not fully checked"
  (B alone). Pressing again changes nothing. "Back up n games" counts the game as up to date, and the startup reminder asks
  again at every start. Only "Back up anyway" ends it.
- A restore takes B as its safety copy.

No save is lost: B was proven by content to hold the live files. But it breaks the bound of D-04 ("never reused as a safety
copy") and two sentences of SPEC.md: "is never reused as a safety copy" and "'Back up' writes a new archive in each case and
settles it".

**Fix:** let the reuse decision read the list the way the status does.

```csharp
Result<Manifest?> read = await _store.ReadFittingManifestAsync(candidate, ct).ConfigureAwait(false);
```

A mismatch then gives `read.Value == null`, the method returns null and a new archive is written. Update the summary of
`ReadFittingManifestAsync`, which names the status as its only caller. Add the input above as a test (see WR-03).

## Warnings

### WR-01: A restore does not say that its safety copy is too large to restore

**File:** `src/SavegameBunker.Core/Restore/RestoreEngine.cs:166-172` and `:402`;
`src/SavegameBunker.App/ViewModels/RestoreActions.cs:107`

**Introduced:** this phase (the size warning was added to backup results only).

**Input:** a live save folder with more than 100,000 files, more than 100,000 empty folders or more than 32 GiB. Restore a
smaller, older backup of it.

**Wrong result:** `EnsureBackup` returns a safety copy with `OverRestoreLimits` set. The engine keeps only its `Archive`. The
question says the current saves are backed up first, the old folder is proven and deleted, and the result says that the saves
from before are kept as the newest backup. The app then refuses that backup with `ArchiveTooLarge`. SPEC.md says of a backup
over a limit that the result "also says that the app cannot restore it". The files can still be unzipped by hand.

**Fix:** carry `safety.OverRestoreLimits` on `RestoreRestored` and append `Strings.Result_TooLarge` to the restore result and to
the closing line of a restore of several games.

### WR-02: The stale list decides where its v1 backup stands in the list of backups

**File:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs:201-257` (`MadeAt`, `ReadCreatedUtcAsync`)

**Introduced:** the ordering is older than this phase and was not changed. D-04 makes such an archive restorable, so the wrong
order can now pick the backup that "Restore newest backup" restores.

**Input:** name stamps and file times disagree about the order by less than a day (the repeated hour when summer time ends, a
zone change, file times bent by a sync client), and one of the disputed archives is a v1 backup with a stale list. Its
`createdUtc` is that of the old version 2 backup.

**Wrong result:** the archive sorts by the old creation time and lands behind archives that are older than it. Observed: a
legacy v1 backup stamped `02:50` written 20 minutes before a stale one stamped `02:10` is listed first:

```
newest first: 2027-01-10_025000.zip, 2027-01-10_021000.zip (truly newest 2027-01-10_021000.zip)
```

"Restore newest backup" and Ctrl+R then offer the older one (the question shows its date, and the safety copy is taken).

**Fix:** in `ReadCreatedUtcAsync`, when `RestoreArchiveInspector.ListMismatch(zip, manifest, file.FullPath)` is not null, return
null without caching a time, so the file time counts.

### WR-03: The two "never reused" tests pass without any rule that forbids the reuse

**File:** `tests/SavegameBunker.Core.Tests/Backup/ReuseTests.cs:107-139`,
`tests/SavegameBunker.Core.Tests/Restore/RestoreStaleManifestTests.cs:536-554`

**Introduced:** this phase.

**Input:** `A_v1_backup_with_a_stale_list_never_stands_in_for_the_saves` (both cases) and
`A_stale_archive_is_never_reused_as_the_safety_copy_even_when_the_saves_equal_its_files` use `changed-flat.zip`, whose files
differ from its list in content.

**Wrong result:** `ArchiveVerifier` rejects the archive on SHA-256 whatever it is, so both tests pass although
`TryReuseAsync` has no stale rule. They are green while CR-01 exists.

**Fix:** add a case in which the files of the archive equal its list by content and only one entry time is newer, and assert
`EnsureBackupCreated`.

## Info

### IN-01: A very large number of files still fails the backup, although SPEC.md says it is never refused

**File:** `src/SavegameBunker.Core/Backup/Manifest.cs:42` (64 MiB), `src/SavegameBunker.Core/Backup/ArchiveStore.cs:519-528`

**Introduced:** the cap is older; the sentence "it is never refused" is new in this phase.

**Input:** a save folder of several hundred thousand files (at roughly 150 bytes of manifest per file; computed, not run).

**Result:** the manifest passes 64 MiB, verification rejects it and the backup fails.

**Fix:** name this second, higher limit in SPEC.md, "Too large to restore". No code change is needed for the release.

### IN-02: "Re-run failed jobs" of the release fails after one day if `package` failed

**File:** `.github/workflows/release.yml`, job `guide`, `retention-days: 1`

**Introduced:** this phase.

**Input:** on the tag run `package` fails for a passing reason (NuGet, the runner) and the failed jobs are run again more than
24 hours later.

**Result:** `package` cannot download `user-guide`. "Re-run all jobs" works, so the tag is not lost. The other partial failures
are covered: `release` replaces files of an existing release, and `attest` and `pages` can be run again for seven days.

**Fix:** `retention-days: 7`, as for `release-binaries`.

### IN-03: A dry run on a branch and the push CI of that branch cancel each other

**File:** `.github/workflows/test.yml`, `concurrency` (`test-${{ github.ref }}`), called by `release.yml`

**Introduced:** older than this phase.

**Input:** dispatch `release` on `main` while the `test` run of the merge push is still running (the planned CI and dry run
before the tag), or push during a dry run.

**Result:** the older of the two is cancelled.

**Fix:** none in code; wait for the push CI to finish before dispatching the dry run.

---

_Reviewed: 2026-12-29_
_Depth: standard_

## State of the findings (2026-12-29)

| Finding | State |
|---|---|
| CR-01, WR-03 | fixed in `38b4080` |
| WR-01 | fixed in `bca64a3` |
| WR-02 | fixed in `94714dc`, comment in `7fd4c98` |
| IN-01, IN-02 | fixed in `8188d1b` |
| IN-03 | no code change; the push CI ends before a dry run is dispatched |

Two tests failed in the gate of `a370e57` while a second test run loaded the PC. `Restores_in_separate_engines_running_side_by_side_all_succeed`
showed a product defect: the 3 s limit of a path resolve counted the wait for a pool thread, so a healthy folder could count as
unknown and a backup or restore was refused (fixed in `a67c8e1`). The other one was a test that waited while another window could take
the focus (`647ddc3`).
