---
phase: 04-backup-and-status
plan: 04
subsystem: backup-status
tags: [archive-store, legacy-reader, open-retry, manifest-reader, instant, dst, bak-11, bak-12]

requires:
  - phase: 02-core-contracts
    provides: ArchiveName, ArchiveNameComparer, GameId, IFileOperations, PhysicalFileOperations retry constants, WindowsPathComparer
  - phase: 04-backup-and-status
    provides: Manifest and ManifestJson (04-02), UnreadableClassifier, GameResolution and the walk (04-03)
provides:
  - ArchiveStore (List, IsRootReachable, ReadManifestAsync, DeleteAsync) as EngineServices.Archives
  - StoredArchive (a listing entry that can express a renamed .zip) and ArchiveListing
  - ArchiveOpener (bounded retry on sharing violations only, on the injected clock)
  - ArchiveInstant (legacy name stamp to instant with the DST rule)
  - ListArchivesAsync, DeleteArchiveAsync and IsBackupRootReachable run on V2
affects: [04-05 verifier, 04-06 EnsureBackup, 04-07 reuse, 04-08 StatusEngine, 04-09 relocator, phase-05 restore, phase-07 restore picker]

actuals:
  tokens: 16700
  tasks: 3
  commits: 5
plan_head_before: 21d76021d90886aeef8756bdf3a66599e8e1117b
plan_head_after: fed035b841af50371b7d97665bdc51a7920feccf

tech-stack:
  added: []
  patterns:
    - "A listing is one FileSystemEnumerable pass with a ShouldIncludePredicate (regular files ending in .zip), so it opens nothing and a file that vanishes midway cannot fail the whole folder"
    - "A retry helper catches with an exception filter on the attempt number, so the last attempt falls through to the same mapping as any other failure"
    - "Ordering mixes the comparer with a path tie-break only in separate cases (two parsed, one parsed, none parsed), so the order stays total"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/ArchiveStore.cs
    - src/SavegameBunker.Core/Backup/StoredArchive.cs
    - src/SavegameBunker.Core/Backup/ArchiveOpener.cs
    - src/SavegameBunker.Core/Domain/ArchiveInstant.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveStoreTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveOpenerTests.cs
    - tests/SavegameBunker.Core.Tests/Domain/ArchiveInstantTests.cs
  modified:
    - src/SavegameBunker.Core/EngineServices.cs
    - tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs
    - tests/SavegameBunker.Core.Tests/Backup/SnapshotWalkerTests.cs
    - docs/wiki/behaviors/backup-listing.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "StoredArchive, not ArchiveName, is the listing type, because a hand-renamed .zip has no parsed name; Phase 5's RestoreRequest must accept StoredArchive"
  - "A reserved folder in any case spelling, or with trailing dots and spaces on the segment, makes an archive v2; a missing, duplicated, oversized or broken manifest is ArchiveManifestInvalid and never legacy"
  - "ArchiveStore takes the resolved backup root and a GameId, not a catalog, because GameResolution is internal and the driver reaches Core only through public members"
  - "Delete adds no retry; only the seam's own bounded wait applies, and the store maps any IOException to ArchiveLocked as v1 did"
  - "Assumption A6: TimeProvider.LocalTimeZone is the zone for legacy stamps; a machine whose zone changed since the v1 backup shifts that archive's instant by the difference, as v1 did"

requirements-completed: [BAK-11, BAK-12]

duration: about 55 min of work
completed: 2026-12-11
status: complete
---

# Phase 4 Plan 04: Archive store, open retry and legacy instants Summary

**A Core archive store that lists every v1 archive with no migration, reads manifests fail-closed so a broken v2 archive is never taken for a legacy one, retries a locked archive open only on sharing violations on the injected clock, and gives legacy name stamps a defined instant through the DST rule.**

## Performance

- **Duration:** about 55 min of work (08:00 to 08:15 UTC wall clock after the plan started)
- **Tasks:** 3 (1 tracer, 1 TDD, 1 auto)
- **Files:** 7 created, 6 modified

## Accomplishments

- Tracer: `ArchiveStore.List` and `IsRootReachable` run end to end on V2 over the v1 fixtures. BHV-BACKUP-024 to 033, 101 and 104 pass on V2; 105 stays pending until `BackupAsync` exists.
- A listing is one directory pass that opens no archive and creates nothing. Only regular files named `*.zip` directly in `<backupRoot>/<id>` are listed (`.zip.tmp`, `.zip.bak`, a folder named `y.zip` are not). A missing folder, or a null or blank root, is readable and empty; a folder that cannot be listed is `Readable: false`.
- A renamed `.zip` is listed on its local last-write time with no parsed name. Order is newest first by the time shown, then `ArchiveNameComparer` for two parsed names (so `-10` ranks above `-2`), then a parsed name over an unparsed one, then path descending for two unparsed ones.
- `ArchiveOpener` retries only a sharing or lock violation, `RetryDelay` apart on the injected clock, up to `MaxAttempts`, then gives `ArchiveLocked`. Every other failure is attempted once and maps to the same code each time: missing file or folder to `ArchiveNotFound`, 0x8007016A to `ArchiveCloudUnavailable`, anything else to `ArchiveUnreadable`. A cancel during the delay throws `OperationCanceledException`.
- `ReadManifestAsync` returns null for a legacy archive, the parsed `Manifest` for a v2 archive, `ArchiveManifestInvalid` for a reserved folder with no manifest, two manifests, a header length over `Manifest.MaxBytes`, broken JSON or the wrong format, and `ArchiveCorrupt` for a file that is not a zip. The entry copy is bounded at `MaxBytes` plus one whatever the header claims. Entry names are read as UTF-8 without a byte order mark.
- `ArchiveInstant.FromLocalStamp` resolves an ambiguous fall-back stamp to the earlier instant (the larger offset) and moves a spring-forward gap stamp forward one hour.
- `DeleteAsync` removes exactly one file through the seam. A missing, blank, null or folder path is `ArchiveNotFound`; a held archive is `ArchiveLocked` and stays.
- `ListArchivesAsync`, `DeleteArchiveAsync` and `IsBackupRootReachable` run on the V2 driver. Only `BackupAsync` stays pending in `V2Driver.Backup.cs`.

## Task Commits

1. **Task 1: Tracer, listing end to end on V2** - `2ea7367` (feat)
2. **Task 2: Opener, manifest reader, instant** - RED `65da1a0` (test), GREEN `8c2dfdc` (feat)
3. **Task 3: Delete on V2, wiki** - `18f6716` (feat), wiki `fed035b` (docs)

**Plan metadata:** the docs commits that carry this SUMMARY, STATE.md and ROADMAP.md.

## Gate results

- Core.Tests: 752 passed, 14 skipped, 0 failed on Windows (704 passed at 04-03, so +48). The Windows-only rows (deny ACL, held archive, held delete) ran and passed.
- Linux leg (SDK container), Core.Tests `Backup` and `Domain` namespaces: 278 passed, 8 skipped, 0 failed. The store, opener and instant classes alone: 43 passed, 2 skipped (deny ACL and held archive, both `platform:`).
- Acceptance `_V2` run: 212 passed, 146 skipped, 0 failed. **V2 progress: 211 of 357 `_V2` results pass** (198 at 04-03, so +13: BHV-BACKUP-024 to 033, 101, 104, and the BHV-ROBUST rows that need no backup). The skip allowance is unchanged.
- `lint-wiki`: 0 errors, 0 warnings. `dotnet build -c Release`: 0 warnings, 0 errors.
- App.Tests and the V1 suite were not re-run: no App or legacy file changed, and the build of the whole solution is clean.

## BHV IDs used

BHV-BACKUP-240 to 259 on `docs/wiki/behaviors/backup-listing.md`, under a "v2 store" heading. 240 forms listed, 241 adjacency and empty, 242 unlistable folder, 243 held archive listed, 244 order, 245 instant, 246 retry then success, 247 locked after the bound, 248 one attempt and one code, 249 cloud versus lock, 250 cancel during the delay, 251 legacy reads null, 252 v2 manifest, 253 broken reserved folder refused, 254 not a zip, 255 reserved folder spelling, 256 missing archive and cancel, 257 delete refusals, 258 held delete, 259 delete removes one file. The reserved range is now used up; 260 to 319 stay free for 04-05 onward.

## Assumption A6 (legacy time zone)

`TimeProvider.LocalTimeZone` is the zone a legacy name stamp is read in. On a machine whose zone changed since the v1 backup, a legacy archive's instant shifts by the zone difference. That is accepted: v1 had the same property, and the name carries no offset to do better.

## Phase 5 note (RestoreRequest)

`StoredArchive` is the type a restore must accept, because a renamed `.zip` has no `ArchiveName`. Phase 5 changes `RestoreRequest` to take it. This plan edits no Phase 5 file.

## Hand-offs

- 04-05 (verifier, writer): `ArchiveOpener.OpenAsync` is the open to use for any archive read; `ArchiveStore.ReadManifestAsync` already returns the manifest. `ReadEntryNamesAsync` was not added, as the plan said to add it only if the verifier needs it.
- 04-06 to 04-08: "the newest complete v2 archive" is `List(...)`, then `ReadManifestAsync` per candidate newest first; a legacy archive (null manifest) is never a reuse candidate. The instant of a v2 archive is the manifest's `createdUtc`, of a legacy one `StoredArchive.Instant`.
- 04-09: the relocator moves whole archive folders, so it can reuse `List` for the source.

## Decisions Made

See the frontmatter. Besides it: the store takes `string? backupRoot` and a `GameId` (the plan's signature), and the driver resolves the root with the public `CatalogService.ResolveBackupRoot`; an unusable catalog, game or root answers `ArchiveListing(false, [])`, as v1's driver does.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] The driver cannot call GameResolution**
- **Found during:** Task 1
- **Issue:** the plan says to "resolve with GameResolution", which is `internal` and has no visibility to the acceptance project (04-03 reached it through the public `SaveFolders` facade).
- **Fix:** the driver loads the catalog, checks the game id against it, and resolves the backup root with the public `CatalogService.ResolveBackupRoot`, then calls `ArchiveStore.List(root, id)`. The store keeps the plan's `List(string? backupRoot, GameId game)` signature.
- **Files modified:** `tests/SavegameBunker.Acceptance/V2/V2Driver.Backup.cs`
- **Commit:** 2ea7367

**2. [Rule 3 - Blocking] `ReadManifestAsync` cref in the StoredArchive doc**
- **Found during:** Task 1
- **Issue:** the member does not exist until Task 2, and CS1574 is an error.
- **Fix:** the doc names it in `<c>` and the cref was not restored afterwards, to keep the doc stable.
- **Commit:** 2ea7367

### Plan interpretation

- The tracer committed a naive `ArchiveInstant` (`GetUtcOffset` only), so Task 2's TDD cycle has a real RED for the ambiguous and gap rows; the DST rule landed in `8c2dfdc`. Between the two commits the instant of a stamp in the two edge hours was off by an hour, which no listing test observes.
- `ArchiveListing` lives in `ArchiveStore.cs`; the plan named no file for it.
- Delete returns `Result<string>` carrying the deleted path, and takes `string?` so a null path is `ArchiveNotFound`, not an exception.
- `ArchiveOpener.ToError` is shared with the store, so a read failure after the open maps through the same table.
- The reserved-folder test also trims trailing dots and spaces from the first segment, because Windows strips them and would extract such an entry into the reserved folder. The plan did not ask for it; it is on the fail-closed side.
- `SnapshotWalkerTests.DenyRead` went from `private` to `internal` so the store test reuses the deny-ACL helper instead of copying it.
- Two named orders are chosen where v1 and the comparer disagree: a `-partial` and a bare name with the same stamp order by the comparer (partial first, newest-first), and a parsed name ranks above an unparsed one with the same time. Both only matter for identical stamps.

**Total deviations:** 2 auto-fixed (both blocking). **Impact:** none on scope.

## TDD Gate Compliance

- Task 1 was a tracer (`feat(04-04)` 2ea7367), verified by its automated gate (build, CompositionTests and ConventionTests 7 of 7, `BackupContract_V2` and `BackupLayoutContract_V2` 21 passed and 47 skipped, skip gate clean) before the commit. Mode is `end-of-phase` with an automated-only verify, so no checkpoint was raised.
- Task 2: RED `65da1a0`, GREEN `8c2dfdc`. The RED commit carries compile scaffolds (an opener with one attempt and one code, a `ReadManifestAsync` that always answers `ArchiveCorrupt`) and the tracer's naive instant. RED run: 32 of 45 failed, each on its assertion: the retry, exhaustion, cancel and cloud rows on an `Assert.False(IsCompleted)` or code mismatch (ArchiveUnreadable for the expected Locked, NotFound or Cloud), every manifest row on `ArchiveCorrupt` against the expected null, manifest or `ArchiveManifestInvalid`, and the ambiguous and gap instant rows on offset and wall time. The rows already green in RED were expected: listing (the tracer), the standard and daylight instant, the denied and generic I/O opener rows. No row failed on a build, discovery or fixture fault.
- RED evidence: `gsd_run check tdd-red-evidence` supports no .NET report format (TRX), so no classifier record was produced; the semantic assessment above was made by hand from the test log.
- Task 3 is `type="auto"` and carries no RED commit; its Core delete rows were written with the implementation.
- `workflow.tdd_mode` is not enabled in `.planning/config.json`.

## Issues Encountered

None blocking. Test logs written to the repo root during the tracer were moved out before the commit; nothing was left untracked.

## Known Stubs

None.

## Threat Flags

None beyond the plan's register. T-04-10 (legacy fallback) is covered by BHV-BACKUP-253 and 255, T-04-11 (manifest size) by the declared-length row of 253 and the bounded copy, T-04-12 (retry) by 246 to 250, T-04-13 (delete path) accepted as v1 parity and covered by 257 to 259. T-04-SC: no package added.

## Next Phase Readiness

Ready for 04-05. BAK-11 is declared only by this plan and BAK-12 only by 04-03 and this plan, so both are complete.

## Self-Check: PASSED

- Files found: ArchiveStore.cs, StoredArchive.cs, ArchiveOpener.cs, ArchiveInstant.cs, ArchiveStoreTests.cs, ArchiveOpenerTests.cs, ArchiveInstantTests.cs.
- Commits found: 2ea7367, 65da1a0, 8c2dfdc, 18f6716, fed035b.
