---
phase: 04-backup-and-status
plan: 05
subsystem: backup-status
tags: [archive-writer, archive-verifier, manifest-from-packed-bytes, utf-8-entry-names, zip64, compression-spike, bak-01, bak-02, bak-04]

requires:
  - phase: 02-core-contracts
    provides: IFileOperations and PhysicalFileOperations.CreateArchiveAsync, ArchivePayload, ArchiveEntryPath, WindowsPathComparer, Cancellable
  - phase: 04-backup-and-status
    provides: Manifest and ManifestJson (04-02), the walk and UnreadableClassifier (04-03), ArchiveOpener and ArchiveStore (04-04)
provides:
  - SkippedEntry and the two-argument ArchivePayload.BuildManifest (packed, skipped) on the file seam
  - Explicit UTF-8 entry names without a BOM on archive create and extract
  - ArchiveWriter.WriteStagingAsync returning StagingResult (Written, AllUnreadable, Failed)
  - ArchiveVerifier.VerifyAsync returning Result of VerifiedArchive (v2 by SHA-256 and exact membership, legacy by names and lengths)
  - Compression measurement (spike 03) and the verdict on assumption A2
affects: [04-06 EnsureBackup, 04-07 reuse, 04-08 StatusEngine, 04-09 relocator, phase-05 restore]

actuals:
  tokens: 21700
  tasks: 3
  commits: 3
plan_head_before: c9e71aa05ed60f481f65d3fb65577df7d5ae7abe
plan_head_after: c0c2f639687affd290fa7c3be230cadb848c506a

tech-stack:
  added: []
  patterns:
    - "The writer stages a hidden .<guid>.zip.tmp and removes it under CancellationToken.None through Cancellable.RunAsync, with a keep flag so the helper's always-run cleanup spares the one Written outcome"
    - "The seam guards only the open of a source, so a refused file leaves no half entry; any failure after CreateEntry still fails the call"
    - "The verifier bounds every entry read by the length the manifest (or a legacy header) declares, so a hostile stream cannot stall it"

key-files:
  created:
    - src/SavegameBunker.Core/Backup/ArchiveWriter.cs
    - src/SavegameBunker.Core/Backup/ArchiveVerifier.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveWriterTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/ArchiveVerifierTests.cs
    - tests/SavegameBunker.Core.Tests/Backup/LargeArchiveTests.cs
    - .planning/spikes/03-compression-level/Spike.csproj
    - .planning/spikes/03-compression-level/Directory.Build.props
    - .planning/spikes/03-compression-level/Directory.Build.targets
    - .planning/spikes/03-compression-level/Program.cs
    - .planning/spikes/03-compression-level/README.md
    - .planning/spikes/03-compression-level/spike-output.txt
  modified:
    - src/SavegameBunker.Core/IO/ArchiveContracts.cs
    - src/SavegameBunker.Core/IO/PhysicalFileOperations.cs
    - src/SavegameBunker.Core/Backup/ArchiveStore.cs
    - tests/SavegameBunker.Core.Tests/IO/FileOperationsSeamTests.cs
    - tests/SavegameBunker.Core.Tests/IO/PhysicalFileOperationsTests.cs
    - docs/wiki/behaviors/backup-engine.md
    - docs/wiki/sources/dotnet-zip-and-file-apis.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "A name the walk keeps raw but ArchiveEntryPath refuses (trailing dot or space, device name, an invalid character, a spelling that is not canonical, and . for an unreadable root) is written into the manifest's skipped list as the single marker .savegamebunker/unrepresentable with reason other, once. The manifest has no field outside its path lists (a new field would be a version bump, C1), and completeness must stay false, so a marker is the one representation that parses and says something was left out. The raw names still reach the user through the walk and AllUnreadable."
  - "A valid raw name that merely collides under the Windows comparison with another entry (A.dat beside a.dat) is kept as it is: the parser checks each skipped path on its own and does not compare it with the file list."
  - "The verifier reports its reasons in OperationError.Detail and not as a second parameter. ArchiveCorrupt declares one parameter (path), App's ResxCoverageTests ties that to Strings.resx, and Detail is the pattern ArchiveManifestInvalid already uses."
  - "Verification throws OperationCanceledException on a cancel instead of returning Result.Cancelled, as the plan's row says. The writer does the same after its cleanup; 04-06 wraps both in its own Cancellable."
  - "ArchiveStore.ReadManifestEntryAsync went from private to internal so the verifier applies the exact fail-closed manifest rule to the archive it already has open; no second reader exists."
  - "Exact membership includes empty folders: a directory entry the manifest does not list, or a listed empty folder the archive lacks, is Corrupt."
  - "Compression stays Optimal (assumption A2): Fastest meets the owner's rule only on the set that does not compress."

requirements-completed: [BAK-02]

duration: about 55 min of work
completed: 2026-12-11
status: complete
---

# Phase 4 Plan 05: Archive writer and verifier Summary

**The file seam skips a source it cannot open instead of failing the backup and writes UTF-8 entry names; a writer stages an archive whose manifest is built from the packed bytes; a verifier reads every entry to the end and holds a v2 archive to exact membership and its SHA-256, and a legacy one to its names and lengths.**

## Performance

- **Duration:** about 55 min of work, ending 08:38 UTC
- **Tasks:** 3 (1 tracer, 1 TDD, 1 auto)
- **Files:** 11 created, 9 modified

## Accomplishments

- **Seam.** `SkippedEntry(ArchiveEntryPath, UnreadableReason)` is new, and `BuildManifest` takes `(packed, skipped)`. `PackAsync` guards only the open of the source: an `IOException` or `UnauthorizedAccessException` there returns a skip classified by `UnreadableClassifier`, before `CreateEntry`, so no half entry exists. A source deleted between payload and pack takes the same path (seam test). Entry names are written and read with a static UTF-8 encoding without a BOM in both `CreateArchiveAsync` and `ExtractArchiveAsync`; no `entryNameEncoding: null` is left.
- **Writer.** `WriteStagingAsync(archiveFolder, walk, gameId, saveDirTemplate, progress, ct)` stages `.{guid:N}.zip.tmp` with the files at the root in ordinal path order and the manifest built inside the seam call. A manifest file carries the packed length and hash and the walk's last-write time. After the pack the writer re-stats each file: a different length or time, or a packed length different from the walk length, puts the path in `changedWhileRead`. Seam skips join the walk's unreadable list as `skipped`. Zero files packed with at least one unreadable path gives `AllUnreadable` and no file; an I/O error gives `Failed(WriteFailed)`; a cancel deletes the staging file under `CancellationToken.None` and rethrows.
- **Verifier.** Opens through `ArchiveOpener`, parses the manifest fail-closed, validates and de-duplicates every entry name under `WindowsPathComparer`, checks membership both ways (files and empty folders), then reads each payload entry to the end with the async API and compares length and SHA-256. A legacy archive (no reserved folder) has every entry read to the end and compared with its declared length. Every read error maps to `ArchiveCorrupt`, a broken manifest to `ArchiveManifestInvalid`, an open failure to the opener's code. A cancel throws with the stream closed.
- **Tests.** 39 rows in three classes (the tracer's among them) plus one seam row (BHV-BACKUP-260 to 277), including the stale-walk, locked-source, all-locked, encoding, empty, hostile-name, corruption, order, legacy-fixture, cancel and 65,536-entry rows.
- **Spike.** `.planning/spikes/03-compression-level/` measures Optimal against Fastest; the verdict keeps Optimal.

## Task Commits

1. **Task 1: Tracer, stage an archive from packed bytes and verify it** - `75bf2f2` (feat)
2. **Task 2: Writer and verifier edge rows and the 65,536-entry archive** - `b0877c2` (test)
3. **Task 3: Compression spike and wiki entries** - `c0c2f63` (docs)

**Plan metadata:** the docs commit that carries this SUMMARY, STATE.md, ROADMAP.md and REQUIREMENTS.md.

## Measured results the plan asked to record

**Bit 11.** Reading the raw local file headers of a written archive, general-purpose bit 11 (the UTF-8 flag) is set on **every** entry, including the ASCII manifest entry, when the seam passes an explicit UTF-8 encoding. The names `café/é.dat` (BMP) and a name with a surrogate pair (U+1F600) round trip through write, verify and a raw read. A second row clears bit 11 in every local and central header of a valid archive and the verifier still matches the names, so a result never depends on the machine's code page. No header used a data descriptor (the test asserts bit 3 is clear), so the parser's walk over the headers was exact.

**65,536 entries (A4).** `ZipArchive` wrote a Zip64 end-of-central-directory record on its own (the test finds the `PK 06 06` record) and the archive verified, so A4 holds and there is no cap and no blocking finding. Times:

| Leg | Generate the tree | Walk and write | Verify | Test total |
|-----|-------------------|----------------|--------|------------|
| Windows (dev host, Defender on) | 20.4 s | 13.3 s | 2.1 s | 51 s |
| Linux (SDK container) | 8.0 s | 6.0 s | 1.2 s | about 16 s for all 39 rows of the three classes |

The Linux leg is far below the 60 s line, so the test does not skip there.

**Compression (A2).** Three generated, save-shaped sets (no real saves were measured; the host has none to use and the spike does not read personal folders). Medians of three runs:

| Set | Level | Archive MB | Pack ms | Verify ms |
|-----|-------|------------|---------|-----------|
| A, 3,000 small text files, 11.1 MB | Optimal | 2.6 | 338 | 42 |
| A | Fastest | 3.8 | 230 | 29 |
| B, structured binary, 40.0 MB | Optimal | 27.2 | 899 | 112 |
| B | Fastest | 32.1 | 344 | 109 |
| C, mostly incompressible, 45.0 MB | Optimal | 45.0 | 1146 | 17 |
| C | Fastest | 47.5 | 548 | 130 |

Fastest packs 1.47x, 2.61x and 2.09x as fast, with archives 45.9 %, 18.0 % and 5.4 % larger. It meets the rule (at least about twice as fast for under about 15 % larger) only on set C. **Optimal stays;** the seam is unchanged. The owner may re-run `dotnet run -c Release -- "<save folder>"` in the spike folder on real saves; a result that meets the rule would reopen A2 and be a field on `ArchivePayload`, with its own plan.

## Gate results

- Core.Tests on Windows: 792 passed, 14 skipped, 0 failed (754 after the tracer commit, 38 more from Task 2). The skips are the pre-existing `platform:` ones.
- Linux leg (SDK container), the writer, verifier and large classes: 37 passed, 2 skipped (the two lock rows, `platform: file-lock ...`), 0 failed. Skip gate clean.
- Acceptance project (V2 and V1 contracts on Windows): 266 passed, 149 skipped, 0 failed. No acceptance result changed: the seam change touches no driver.
- `lint-wiki`: 0 errors, 0 warnings. `dotnet build SavegameBunker.sln -c Release`: 0 warnings, 0 errors. The spike builds on its own.
- Ban-list and fixture guards (`ApiBanFixtureTests`, `BanListGuardTests`): pass. No banned API was introduced; the writer re-stats with `FileInfo.Length` and `File.GetLastWriteTimeUtc`, both on the reviewed read-only list.
- App.Tests and the V1 suite were not re-run: no App or legacy file changed.

## BHV IDs used

BHV-BACKUP-260 to 277 on `docs/wiki/behaviors/backup-engine.md`. 260 tracer, 261 stale walk, 262 skipped source (writer and seam), 263 all unreadable, 264 UTF-8 names and bit 11, 265 empty folder and zero-byte file, 266 unrepresentable marker, 267 cancel while packing, 268 write failure, 269 membership, 270 hash and length, 271 damaged input, 272 entry order, 273 unflagged names, 274 only empty folders, 275 legacy, 276 progress and cancel, 277 65,536 entries. 278 to 319 stay free for 04-06 onward.

## Decisions Made

See the frontmatter. The one the orchestrator asked for: the raw-name mapping (marker `.savegamebunker/unrepresentable`), with a test row (BHV-BACKUP-266) that feeds a hand-built snapshot holding `dir/CON`, `trailing.`, `.`, `A.dat` and `denied`, and checks the manifest holds the marker once plus `A.dat` and `denied`, parses with `ManifestJson.Parse`, and verifies.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] ArchiveStore.ReadManifestEntryAsync had to be reachable**
- **Found during:** Task 1
- **Issue:** the plan wants the manifest "parsed fail-closed before any payload entry is read" through `ManifestJson`, and the reserved-folder rule (missing, duplicate and oversized manifest, never legacy) lives in a private member of `ArchiveStore`. Re-implementing it would give two readers that can drift.
- **Fix:** the member is now `internal static` with a comment; the verifier calls it on the archive it already opened. `ArchiveStore.cs` is not in the plan's file list.
- **Files modified:** `src/SavegameBunker.Core/Backup/ArchiveStore.cs`
- **Commit:** 75bf2f2

### Plan interpretation

- **"A reason parameter" is `OperationError.Detail`.** `ArchiveCorrupt` has one declared parameter (path). Adding one would change App's `Strings.resx` and `ResxCoverageTests`. Rows assert the detail is not blank.
- **Verification cancel throws.** The plan's row says it raises `OperationCanceledException`, so `VerifyAsync` does not return `Result.Cancelled`. The writer rethrows after cleanup. The helper's `onCancelled` throws, because `StagingResult` has no cancelled case.
- **A `keep` flag guards the cleanup.** `Cancellable.RunAsync` runs its cleanup after a normal return as well, so the one `Written` outcome sets `keep` and the cleanup returns at once. Cleanup swallows I/O errors from the delete; a hidden `*.zip.tmp` is never listed as an archive, and the engine sweeps leftovers.
- **Manifest times.** `CreatedUtc` and `ManifestLastWriteUtc` both use one clock reading taken at the start of the call, not two.
- **A walk file whose name the archive refuses** throws `ArgumentException` in the writer: the walker cannot produce it, so it is a caller bug, not a user error.
- **The verifier's directory rule** (an unlisted directory entry, or a listed empty folder that is missing, is Corrupt) is stricter than the plan's list and on the fail-closed side.
- **The Linux skip line** ("platform: 65,536-entry fixture runs on the Windows leg only") was not needed.
- **Spike data is synthetic** (the plan allowed it when no real saves exist). The README says so and gives the owner the command for real folders.

**Total deviations:** 1 auto-fixed (blocking). **Impact:** none on scope.

## TDD Gate Compliance

- Task 1 is a tracer (`feat(04-05)` 75bf2f2). It carries the whole writer and verifier happy path, so Task 2's rows exercise code that already existed.
- Task 2 therefore has a **test commit only** (`b0877c2`), and no `feat` commit follows it: a GREEN commit would have been empty. This is the plan's own structure (a tracer first, `tdd="true"` second) and not a skipped gate. RED run: 38 of 39 rows passed on first run; the one failure (`refused-name` of the membership theory) failed because the row crafted a manifest that listed `CON`, which the manifest parser rightly refuses with `ArchiveManifestInvalid`. The row was wrong, not the verifier; it now lists only `a.dat`.
- **Substitute for a RED proof (mutation check).** Two single-line mutations were applied and reverted: skipping the SHA-256 comparison in the verifier failed `A_payload_whose_bytes_differ_from_the_manifest_hash_at_the_same_length_is_corrupt`, and dropping the changed-while-read test in the writer failed the stale-walk row. Both rows therefore assert the behaviour they name. (One extra full-suite run during this check used a stale build and showed those two failures; a rebuild went green, 792 passed.)
- RED evidence: `gsd_run check tdd-red-evidence` supports no .NET report format (TRX), so no classifier record was produced; the semantic assessment above was made by hand from the test logs.
- `workflow.tdd_mode` is not enabled in `.planning/config.json`.

## Issues Encountered

None blocking. The tracer commit was made with the Core suite green (754 passed). A full-suite run after the mutation check failed two rows on a stale test binary and was rerun green; the Task 2 commit was made at that moment, and the code in it was not affected (the test files were unchanged by the rerun).

## Known Stubs

None.

## Threat Flags

None beyond the plan's register. T-04-14 (membership) is BHV-BACKUP-269 and 275; T-04-15 (silent corruption) 270 and 271; T-04-16 (hostile zip) 270, 271 and the bounded read; T-04-17 (spike output) the README and `spike-output.txt` hold no path, checked by grep; T-04-SC no package added.

## Hand-offs

- **04-06 (EnsureBackup):** call `WriteStagingAsync` with an existing archive folder (the writer creates none, and a missing folder is `Failed(WriteFailed)`), verify the staging path with `ArchiveVerifier.VerifyAsync`, then publish with `PublishNewAsync`; delete the staging file on any other outcome. `AllUnreadable` maps to `ErrorCode.AllUnreadable`, `Failed` carries its own error. Sweep leftover `.*.zip.tmp` files. Both calls throw `OperationCanceledException` on a cancel, so wrap them in `Cancellable`.
- **04-07 (reuse):** `VerifyAsync` returns `VerifiedArchive.Manifest` (null for legacy), which is the manifest to compare; a payload that no longer matches is `ArchiveCorrupt`, never "already backed up".
- **Phase 5:** `ExtractArchiveAsync` now reads names as UTF-8 as well; a manifest `skipped` entry named `.savegamebunker/unrepresentable` means "something with an unwritable name was left out", never a real path.

## Self-Check: PASSED

- Files found: ArchiveWriter.cs, ArchiveVerifier.cs, ArchiveWriterTests.cs, ArchiveVerifierTests.cs, LargeArchiveTests.cs, the five spike files and `spike-output.txt`.
- Commits found: 75bf2f2, b0877c2, c0c2f63.
