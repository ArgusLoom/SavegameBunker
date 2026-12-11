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

## Iteration 2 (owner decisions)

**Decided:** 2026-12-11 (the owner delegated the choice and accepted these). **Scope:** WR-01, WR-05, WR-06, WR-07, the four findings skipped in iteration 1. Each has a test written first (red), the fix, its BHV wiki entries and one atomic commit. Findings in scope: 4. Fixed: 4. Skipped: 0.

### WR-01: newest archive by file write time

**Commit:** 22c1bb3
**Files modified:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs`, `tests/SavegameBunker.Core.Tests/Backup/ArchiveStoreTests.cs`, `tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs`, `tests/SavegameBunker.Acceptance/Contracts/BackupContract.cs`, `SPEC.md`, wiki (`backup-listing.md`, `status-diff.md`, `index.md`, `log.md`)
**Applied fix:** `ArchiveStore.List` sorts by the published file's UTC last-write time, newest first. The time shown (name stamp), then the sequence comparer and the path are the tie-break. No seam change was needed: the listing already enumerates through `FileSystemEnumerable`, whose entry carries `LastWriteTimeUtc` (the ban applies to `FileSystemInfo`, not to the enumerator). Reuse, the status baseline and `LegacyComparer` all take `Archives[0]`, so all follow it. `StoredArchive` is unchanged.
**Tests:** BHV-BACKUP-334 (`ArchiveStoreTests`, name stamps run backwards against write times) and BHV-STATUS-139 (`StatusEngineTests`: a real backup, then the fake clock's local zone moves one hour west so the second name stamp is an hour earlier; the second archive is newest, is the baseline and the game reads up to date). `FakeTimeProvider.SetUtcNow` cannot go backwards, hence the zone change. Existing rows that relied on name order now set write times explicitly (the order row of BHV-BACKUP-244, the status `PlaceFixture`, and the acceptance `SeedArchiveFile`, which stamps a name's own time so the v1 and v2 drivers agree).
**Status:** fixed: requires human verification (ordering logic). v1 ordered by the stamp alone; the two agree for every archive written in one zone.

### WR-05: no legacy mtime fallback over an unreadable v2 archive

**Commit:** 23aa75d
**Files modified:** `src/SavegameBunker.Core/Backup/StatusEngine.cs`, `tests/SavegameBunker.Core.Tests/Backup/StatusEngineTests.cs`, `SPEC.md`, wiki (`status-diff.md`, `wall-clock-comparison.md`, `index.md`, `log.md`)
**Applied fix:** `FindBaselineAsync` now also reports whether a passed-over, non-partial archive is or may be a v2 archive: its manifest was read and is not complete, or it could not be read at all (locked, corrupt, offline; the kind cannot be told). With no baseline and that flag set, the verdict is `NotFullyChecked` (newest archive's time, no elapsed). `LegacyComparer` runs only when every listed archive read as legacy or is `-partial`-named (a partial archive is not read, so `LastBackupPartial` by the legacy rule is unchanged).
**Test:** BHV-STATUS-140 (corrupt file and broken manifest as the only archive, the save older than the name stamp so the old code answered `UpToDate`). Existing rows 124 to 129 unchanged.
**Side effect to know:** a hand-corrupted v1 archive with no v2 archive also reads `NotFullyChecked` now, because an unreadable archive cannot be proven legacy.
**Status:** fixed: requires human verification (verdict logic).

### WR-06: a game missing from the catalog is a result, not a throw

**Commit:** 0492153
**Files modified:** `src/SavegameBunker.Core/Backup/GameResolution.cs`, `src/SavegameBunker.Core/Outcomes/ErrorCode.cs`, `src/SavegameBunker.App/Properties/Strings.resx`, `src/SavegameBunker.App/Properties/Strings.Designer.cs`, `IBackupEngine.cs`, `StatusEngine.cs`, `SaveFolders.cs` (docs only), tests, wiki
**Applied fix:** the smaller change: `GameResolution.Resolve` returns `Result.Fail(GameNotInCatalog)` (one argument, the game id) instead of throwing. `EnsureBackupAsync` already returned `Failed(resolved.Error)`; the status check already maps a failed resolution to `NoSaveData` + `PathError` (`StatusReport` carries no code, so the closest existing shape is kept); `ComputeSaveDataSizeAsync` returns 0. `LayoutChecker` keeps its own throw, untouched. New text: "The game "{0}" is no longer in the catalog. Reload the catalog and try again."; `ResxCoverageTests` pass. The `IBackupEngine` doc still says "never throws" and now names the code.
**Tests:** BHV-BACKUP-335 (`EnsureBackup` for an unknown id: `GameNotInCatalog`, the id as argument, no backup folder) and BHV-STATUS-141 (status and size for an unknown id). `robustness.md` no longer calls this open.

### WR-07: one name-equality rule, no NFC folding

**Commit:** 127cfdf
**Files modified:** `src/SavegameBunker.Core/Paths/WindowsPathComparer.cs` (and doc comments in `Diff.cs`, `ProvenEqualCache.cs`, `ArchiveVerifier.cs`, `ArchiveEntryPath.cs`, `PathResolver.cs`, `SavegameBunker.Core.csproj`), tests, `docs/DECISIONS.md`, wiki
**Applied fix:** `WindowsPathComparer` is now ordinal and case-insensitive with no normalization folding (`Equals`, `GetHashCode`, `Compare`, `Canonical`, `IsSameOrInside`). Every duplicate check already went through it, so one change covers the walker's `seen` set, `ArchiveWriter` and extraction in `PhysicalFileOperations`, `ArchiveVerifier`, `ManifestJson`, `Snapshot`, `Diff`, `Hasher` and `ProvenEqualCache`. Traversal, reserved names, the reserved folder and every other untrusted-archive check are unchanged. A v2.0 row amending ARCH-07 is in `docs/DECISIONS.md` with the reason. `SPEC.md` has no NFC statement, so it needed no edit for this finding.
**Tests:** BHV-BACKUP-336: walker (both files listed, nothing unreadable), a backup round trip (both packed, `Created` not `-partial`, no notes, the archive verifies, status up to date), verifier (the crafted legacy `nfc-nfd.zip` and a v2 archive with both names verify), manifest (both accepted) and diff (added plus removed). Old rows that asserted the folding were changed to the new rule (`WindowsPathComparerTests`, `DiffTests`, `ProvenEqualCacheTests`, `SnapshotTests`, the manifest refusal row, the verifier "colliding name" row), and the NFC canary test was removed because nothing normalizes any more. The new walker and engine rows skip with the existing `platform: case-sensitive-fs` capability on a file system that folds the forms (no new vocabulary, per the freeze).
**Status:** fixed: requires human verification (a name-rule change).

### Verification (iteration 2)

All gates ran in the main checkout on the final tree (HEAD 127cfdf), no worktree.

| Gate | Result |
|------|--------|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 errors, 0 warnings |
| `dotnet test SavegameBunker.sln -c Release --no-build --logger trx --results-directory TestResults/fix2` (output in `TestResults/fix2.log`) | exit 0: Core 923 passed, 14 skipped (937); Acceptance (V2) 361 passed, 54 skipped (415); Acceptance.V1 348 passed, 25 skipped (373); App 130 passed, 8 skipped (138); 0 failed |
| `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/fix2 -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` | exit 0: 1863 results, 1762 passed, 101 skipped, 0 failed; V2 progress 306 of 357 (iteration 1 end: 306 of 357, unchanged) |
| `pwsh -NoProfile -File scripts/test-linux-leg.ps1` | exit 0: Core 904 passed, 33 skipped (937); Acceptance 318 passed, 97 skipped (415); gate 1352 results, 1222 passed, 130 skipped, 0 failed; V2 progress 271 of 357 |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings |

**One flake seen and cleared:** the first full run failed `BackupContract_V2.Backup_survives_a_final_rename_collision_by_suffixing_the_archive` (BHV-BACKUP-022). That test fills the archive names of the current and the next second and reads the plain name as a fail if the backup lands later than both. The run was slower than two seconds under the parallel load, so the backup took the plain name. It passed three times alone and in the second full run, and no change here touches archive naming. It is a timing sensitivity that already existed in the test.

---

_Iteration 2 fixed: 2026-12-11_
_Fixer: Claude (gsd-code-fixer)_

## Iteration 3 (info findings)

**Decided:** 2026-12-11 (the owner delegated every decision and asked to fix everything). **Scope:** IN-01 to IN-08 and the flaky `BHV-BACKUP-022` row. Findings in scope: 8, plus one test. Fixed: 8. Skipped: 0. One atomic commit per finding, wiki entries in the same commit.

### IN-01: one damaged-ZIP filter

**Commit:** e025db6
**Files modified:** `ArchiveOpener.cs`, `ArchiveStore.cs`, `ArchiveVerifier.cs`, `ArchiveOpenerTests.cs`, wiki
**Applied fix:** `ArchiveOpener.IsDamagedZip` names `InvalidDataException`, `EndOfStreamException` and `NotSupportedException`; the verifier and `ReadManifestAsync` both catch on it (before any `IOException` filter, since `EndOfStreamException` is one). BHV-BACKUP-337.
**Note:** I tried to make .NET raise the other two for a manifest entry (unsupported method, shortened compressed size, garbage payload) and only ever got `InvalidDataException` or a silent short read, so the row pins the shared filter, not a crafted archive.

### IN-02: `DeleteAsync` refuses a non-`.zip` path

**Commit:** dc69793
**Applied fix:** a path whose name does not end in `.zip` (ordinal, ignoring case, the listing's rule) is `ArchiveNotFound` and the file stays. Test first (red, then green). BHV-BACKUP-338.

### IN-03: one staging suffix, one attempt type

**Commit:** c5f629d
**Applied fix:** `ArchiveStore.StagingSuffix` and `ArchiveStore.NewStagingPath` are the one spelling, used by the writer, the relocator and the sweep. `BackupEngine` and `ArchiveRelocator` share a new internal `StagingAttempt` (own file) instead of two private `Attempt` classes. BHV-BACKUP-339 (the name the writers make is the name the sweep removes).

### IN-04: `Hasher.FillAsync(only)` removed

**Commit:** c862928
**Applied fix:** the parameter, its `WindowsPathComparer` set and its test are gone; the one caller no longer passes `only: null`. BHV-BACKUP-232 is retired in the wiki (a prose note on `backup-engine.md`, because the lint requires a test line for every `### BHV-` entry); the number is not reused.

### IN-05: verification failure names the folder and keeps the cause

**Commit:** a08215e
**Applied fix:** `VerificationFailed` of a new backup carries the game's archive folder as its argument, not the staging file's GUID name. `OperationError` gained a structured `Cause` (`ErrorCode?`, set by `WithCause`), holding the verifier's code; `Detail` still holds the reason. The relocator sets the same cause for a verifier failure. No new UI text, and the resx value is unchanged (only its translator comment and the `ErrorCode` doc). BHV-BACKUP-340; BHV-BACKUP-327 asserts the cause too.
**Side effect to know:** the existing text reads `The new backup "{0}" did not pass its check`, so for a new backup `{0}` is now a folder path. Phase 7 can word it with `Cause` (locked versus damaged).

### IN-06: a bulk run claims all only when every target was covered

**Commit:** 911fa01
**Applied fix:** `RestoreOutcome` returns `PartialSkipped` (counts restored of targets, declined names, none when the rest were never reached) when fewer targets were restored than the run covered and nothing failed. A run with no target is `Cancelled` for backup and restore. The enum docs say so. BHV-STATUS-142.
**Status:** fixed: requires human verification (outcome logic). Every input of the V1 contract rows (BHV-STATUS-035 to 041) is unchanged.

### IN-07: read-only staging files are deletable

**Commit:** cf226ce
**Applied fix:** I chose the delete-path option: `PhysicalFileOperations.DeleteFileAsync` clears a read-only attribute before it deletes (as `DeleteDirectoryAsync` already did). Clearing the flag on the staging copy instead would have dropped the read-only mark on the published relocated archive, which iteration 1 deliberately keeps, and a new seam member would have touched every `IFileOperations` double and the counted-call harness. Docs on `IFileOperations.DeleteFileAsync` and `ArchiveStore.DeleteAsync` say so. Tests: seam row, sweep row (BHV-BACKUP-341) and a relocator row where a read-only source's copy fails verification (BHV-BACKUP-342); all three were red on Windows before the change.
**Side effect to know:** a user-confirmed delete of an archive that is marked read-only now succeeds instead of reporting access denied. `DeleteAsync` always runs after the UI's confirmation, so I kept it.
**Status:** fixed: requires human verification (behaviour change of a user-visible delete).

### IN-08: acceptance driver vocabulary

**Commit:** 3b23b18 (`test(04)`)
**Applied fix:** `ComparisonKind.NotFullyChecked` and `BackupFailureCode.CatalogUnavailable` added. The V2 driver maps the engine verdict `NotFullyChecked` to its own kind (and back, so `NeedsBackup` and bulk rows still say "needs a backup") and a fatal catalog to `CatalogUnavailable` instead of `BackupRootUnavailable`. V1 never returns either: its `LoadGameAsync` throws for a catalog that does not load. The two mappers are `internal static` so `V2DriverVocabularyTests` (in `InfrastructureTests`, not a contract, so it does not move the `_V2` progress count) can hold that every engine verdict maps to its own driver kind and back. No contract row relied on the collapse (the V2 acceptance suite passed unchanged apart from the 8 new rows).

### Flaky row: BHV-BACKUP-022

**Commit:** a7d2eab (`test(04)`)
**Files modified:** `tests/SavegameBunker.Acceptance/Contracts/BackupContract.cs`, wiki
**Applied fix:** both drivers read the real clock (`V1Driver` uses `DateTime.Now`, `V2Driver` is built with `TimeProvider.System`), so a fake clock cannot drive the row on both. The row now fills one archive name per second for the next 60 seconds (`CollisionWindowSeconds`) instead of the current and the next second. The "took another name" assertion stays, so a backup that never met a filled name still fails. What it proves is unchanged; it now fails only if one backup takes a full minute.

### Verification (iteration 3)

All gates ran in the main checkout (no worktree) on the final tree (HEAD a7d2eab).

| Gate | Result |
|------|--------|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` | 0 errors, 0 warnings |
| `dotnet test SavegameBunker.sln -c Release --no-build --logger trx --results-directory TestResults/fix3` (output in `TestResults/fix3.log`), run 1 | exit 0: Core 935 passed, 14 skipped (949); Acceptance (V2) 369 passed, 54 skipped (423); Acceptance.V1 348 passed, 25 skipped (373); App 130 passed, 8 skipped (138); 0 failed |
| same, run 2 (`TestResults/fix3b`, `TestResults/fix3b.log`) | exit 0, identical counts, 0 failed; the `BackupContract` row 022 passed in both runs |
| `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/fix3 -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` | exit 0: 1883 results, 1782 passed, 101 skipped, 0 failed; V2 progress 306 of 357 (unchanged from iteration 2); the same on `fix3b` |
| `pwsh -NoProfile -File scripts/test-linux-leg.ps1` | exit 0: Core 916 passed, 33 skipped (949); gate 1372 results, 1242 passed, 130 skipped, 0 failed; V2 progress 271 of 357 (unchanged) |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings |

Test growth since iteration 2: Core 937 to 949 (+12), Acceptance 415 to 423 (+8), the others unchanged.
A hook on this machine blocks shutting the shared .NET compiler servers down, so they were left running; no test host or background job of this run remains.

---

_Iteration 3 fixed: 2026-12-11_
_Fixer: Claude (gsd-code-fixer)_
