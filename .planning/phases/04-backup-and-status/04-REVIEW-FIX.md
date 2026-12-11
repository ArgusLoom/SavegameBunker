---
phase: 04-backup-and-status
fixed_at: 2026-12-11T00:00:00Z
review_path: C:/Dev/SavegameBunker/.planning/phases/04-backup-and-status/04-REVIEW.md
iteration: 1
findings_in_scope: 7
fixed: 3
skipped: 4
status: partial
---

# Phase 4: Code Review Fix Report

**Fixed at:** 2026-12-11
**Source review:** `.planning/phases/04-backup-and-status/04-REVIEW.md`
**Iteration:** 1

**Summary:**
- Findings in scope: 7 (WR-01 to WR-07; no Critical findings; Info and the necessity finding are out of scope for `critical_warning`)
- Fixed: 3 (WR-02, WR-03, WR-04)
- Skipped: 4 (WR-01, WR-05, WR-06, WR-07: owner decision)

The run was unattended, so a Warning was fixed only where the documents settle the right behaviour. The four skipped
findings each need a product or contract call that the documents do not make (or make the other way round).

## Fixed Issues

### WR-02: `PublishNewAsync` has no sharing-violation retry

**Files modified:** `src/SavegameBunker.Core/IO/PhysicalFileOperations.cs`, `src/SavegameBunker.Core/IO/IFileOperations.cs`, `tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs`
**Commit:** 4d99dba (shared with WR-03: both findings edit the same two members of one file, so one commit)
**Applied fix:** `PublishNewAsync` runs through `RetryOnLockAsync`. An existing target is an `IOException` outside the
transient HResult set, so it still fails at once and the collision ladder is unchanged. `CopyNewAsync` retries the open of
its source only; once bytes are written a repeat would meet its own partial target. The `IFileOperations` doc comments
state both rules.
**Tests:** `PublishNew_on_a_held_source_waits_one_retry_delay_then_moves_without_replacing` and
`CopyNew_on_an_exclusively_held_source_waits_one_retry_delay_then_copies` (Windows file lock, fake clock; they skip
elsewhere with the `platform: file-lock` reason, as the existing retry tests do).

### WR-03: The relocator cannot cancel inside a copy

**Files modified:** same as WR-02
**Commit:** 4d99dba
**Applied fix:** `CopyNewAsync` is now a chunked loop (the same `CopyAsync` the ZIP members use, token observed per
buffer) over a shared-read source and a `FileMode.CreateNew` target. To keep what `File.Copy` did, the source's last
write time and read-only flag carry over to the target. Other attributes do not. The progress-taking overload is
`internal`, so a test can cancel deterministically from the progress callback.
**Tests:** `CopyNew_cancels_inside_the_copy_not_only_before_it_starts` (target is shorter than the source after the
cancel) and `CopyNew_keeps_the_source_bytes_and_last_write_time`. The existing `Existing_target_makes_..._CopyNew_fail`
row still passes.

### WR-04: Relocation reports success when the source root is missing or offline

**Files modified:** `src/SavegameBunker.Core/Backup/ArchiveRelocator.cs`, `tests/SavegameBunker.Core.Tests/Backup/ArchiveRelocatorTests.cs`, `docs/wiki/behaviors/archive-relocation.md`, `docs/wiki/index.md`, `docs/wiki/log.md`
**Commit:** 44b1172
**Applied fix:** After the overlap check and before the listing loop, `RunAsync` fails with
`ErrorCode.BackupRootUnavailable` (argument: the old root) when `_store.IsRootReachable(fromRoot)` is false. The per-game
"no archives" case is unchanged. The `RelocateAsync` doc names the new case.
**Tests and wiki:** new BHV-BACKUP-333 (`An_old_root_that_cannot_be_reached_is_refused_instead_of_reporting_nothing_to_copy`):
failure code and argument, no counted call on the fault seam, new root not created. `lint-wiki.ps1` reports 0 errors and 0 warnings.

## Skipped Issues

### WR-01: "Newest archive" is ordered by local wall-clock stamps

**File:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs:399-405`
**Reason:** skipped: owner decision. The listing order is a product rule that v1 set by the name stamp, and the review's own
fix offers two choices (file last-write time, or `Instant` with a last-write tie-break) that differ for the DST fold. The
documents do not pick one.
**Recommendation:** Order by the published file's last-write time (UTC) and keep the name stamp for display and for legacy
parity only as the tie-break. `Instant` cannot fix the DST fold because it resolves an ambiguous stamp to the earlier
instant. Decide it together with the `Archives[0]` consumers (reuse candidate, status baseline, `LegacyComparer`), and pin it
with a test that sets the clock back by an hour between two backups.
**Original issue:** A zone change or DST fold makes the listing pick an older archive as newest, so status keeps saying "changed" and every Backup press writes another archive.

### WR-05: Status falls back to v1's mtime rule when a v2 manifest cannot be read

**File:** `src/SavegameBunker.Core/Backup/StatusEngine.cs:119-128`
**Reason:** skipped: owner decision. The fix changes which verdict a transient manifest-read failure produces (`Changed`
or `NotFullyChecked`), and A8 and the v1 fallback rule are accepted assumptions the owner has to confirm.
**Recommendation:** Run `LegacyComparer` only when no listed archive carries the reserved manifest folder. When a v2
archive exists but none gave a usable baseline, return `NotFullyChecked` (the honest "could not look") rather than `Changed`,
because the cause is the read and not the save folder. Add a status row where the only v2 archive's manifest read fails.
**Original issue:** After a restore the legacy rule can answer "up to date" for content that differs from the newest archive, and `BackupNeed` gates the bulk run and the startup reminder on it.

### WR-06: `EnsureBackupAsync` and `StatusEngine.CheckAsync` throw for a game missing from the catalog

**File:** `src/SavegameBunker.Core/Backup/GameResolution.cs:64-67`
**Reason:** skipped: owner decision. Two documents disagree: `IBackupEngine` says the call never throws, while plan
04-03 (line 137) records the throw as deliberate ("a caller bug, as in LayoutChecker"). A fix also needs a new `ErrorCode`
with `Strings.resx` and `Strings.Designer.cs` entries.
**Recommendation:** Return a failed result: `EnsureBackup` gives `Failed(<new catalog-entry-missing code>)` and status gives
the existing `NoSaveData` + `PathError` report; keep the throw only in `LayoutChecker`. If the owner prefers the throw, narrow
the `IBackupEngine` doc instead ("never throws for a game that is in the catalog"). Either way the Phase 7 view model must
not pass a stale row id.
**Original issue:** A stale id after a catalog reload reaches an `ArgumentException` inside a command task, which surfaces on the UI thread.

### WR-07: The NFC/NFD name rule silently drops a real file from every backup

**File:** `src/SavegameBunker.Core/Backup/SnapshotWalker.cs:60-62, 122-127`
**Reason:** skipped: owner decision. The behaviour is the written rule ARCH-07 (`WindowsPathComparer`); the review itself says
that to change it, `docs/DECISIONS.md` must record the decision.
**Recommendation:** Use a case-insensitive ordinal comparison without NFC folding for the walker's `seen` set, because NTFS
folds case only. Keep NFC folding in the archive-name checks (`ArchiveVerifier`, `ManifestJson`) where the archive is untrusted.
If ARCH-07 stays as it is, at least report the collision under its own `UnreadableReason`, so the partial archive and the
restore refusal say why. Add a walker row with `é` and `e` + U+0301 side by side.
**Original issue:** Two files whose names differ only in normalization form lose one from every backup; the game is permanently `-partial` and a restore of it can never start.

## Verification

All gates ran in the main checkout (no worktree) on the final tree, after both fix commits.

| Gate | Result |
|------|--------|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 errors, 0 warnings |
| `dotnet test tests/SavegameBunker.Core.Tests -c Release` | 914 passed, 14 skipped, 0 failed (928) |
| `dotnet test tests/SavegameBunker.App.Tests -c Release` | 130 passed, 8 skipped, 0 failed (138) |
| `dotnet test tests/SavegameBunker.Acceptance -c Release` | 361 passed, 54 skipped, 0 failed (415) |
| `pwsh -NoProfile -File scripts/test-linux-leg.ps1` | exit 0; Core 895 passed, 33 skipped, 0 failed (928); gate: 1343 results, 1213 passed, 130 skipped, 0 failed; V2 progress 271 of 357 |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings |
| `pwsh -NoProfile -File scripts/check-test-skips.ps1` over the Windows TRX | FAILS, 3 findings, all pre-existing (below) |

**Pre-existing skip-gate failure on the Windows leg, not caused by these fixes.** Three `SnapshotWalkerTests` rows
(`Two_names_that_differ_only_in_case_...`, and `A_name_the_archive_rules_refuse_...` for `a:b` and `trailing.`) skip on NTFS
with `platform: case-sensitive-fs` and `platform: refused-file-name`. Neither is in `PlatformCapabilities`
(`scripts/test-vocabulary.psd1`), so the gate rejects them. The tests came in with plan 04-03 and are untouched by this
run, so the gate is red at `d75436b` as well. The tooling freeze rules out a new probe or vocabulary entry, and rewording the skip
to an existing capability would misstate it, so it is left for the owner. Gate summary on the Windows TRX: 1481 results, 1405 passed, 73 skipped, 3 failed (the three above).

The Windows run does not include the V1 projects (`Acceptance.V1`, `Tests`), which no changed file touches.

---

_Fixed: 2026-12-11_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_

## Orchestrator follow-up

The skip-gate failure reported above (three `SnapshotWalkerTests` platform skips on NTFS) is closed by
adding `case-sensitive-fs` and `refused-file-name` to `PlatformCapabilities` in
`scripts/test-vocabulary.psd1`: a data-only change, no new check. A CI-equivalent Windows run
(`dotnet test SavegameBunker.sln -c Release --logger trx`, then the gate with `-MinV1Results 1 -MinV2Results 1`)
reports 1854 results, 1753 passed, 101 skipped, 0 failed, and `V2 progress: 306 of 357`. Owner to confirm the
two vocabulary entries.
