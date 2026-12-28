# Phase 9: Cutover - Pattern Map

**Mapped:** 2026-12-28
**Basis:** `4ba0ceb`, `legacy/` (Services are a move of the `v1.0.2` sources). Code read only; nothing was run.
**Focus:** D-04 (decided after RESEARCH.md)

Path prefixes: `Core/` = `src/SavegameBunker.Core/`, `App/` = `src/SavegameBunker.App/`, `CT/` = `tests/SavegameBunker.Core.Tests/`.

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match |
|---|---|---|---|---|
| `Core/Restore/RestoreArchiveInspector.cs` (D-04) | service | file-I/O, transform | its own legacy branch, lines 198-205 | exact |
| `Core/Restore/RestoreEngine.cs` (D-04) | service | file-I/O | legacy verify branch, lines 245-247 | exact |
| `Core/Restore/IRestoreEngine.cs` (`RestorePrompt`, D-04) | model | request-response | `RestorePrompt.ArchiveIsComplete` | exact |
| `Core/Restore/RestoreRecovery.cs` (D-04, check) | service | file-I/O | lines 417-465 | exact |
| `App/ViewModels/RestorePromptText.cs` | utility | transform | `ArchiveIsComplete == false` line, 64-67 | exact |
| `App/Properties/Strings.resx` + `Strings.Designer.cs` | config | - | `Restore_Prompt_Incomplete` (resx 1107-1110) | exact |
| `CT/Restore/RestoreArchiveInspectorTests.cs`, `RestoreLegacyArchiveTests.cs` | test | file-I/O | `V2Zip`, `PlaceLegacy` | exact |
| `tests/SavegameBunker.App.Tests` (prompt line) | test | request-response | `RestoreActionsTests` question test (BHV-UI-170) | exact |
| `tests/SavegameBunker.Acceptance/Contracts/RestoreContract.cs` (D-11) | test | file-I/O | lines 446-472 | role-match |
| `SPEC.md`, `docs/DECISIONS.md`, `docs/wiki/behaviors/restore-limits.md` (+ others below) | docs | - | BHV-RESTORE-080/083 | exact |
| `App/SavegameBunker.App.csproj` | config | build | `legacy/SavegameBunker/SavegameBunker.csproj` | exact |
| `App/app.manifest` (new) | config | build | `legacy/SavegameBunker/app.manifest` (copy) | exact |
| `.github/workflows/release.yml` | config | batch | itself; job split from `pages.yml` | exact |
| `.gitattributes`, `test.yml`, `CiWorkflowTests.cs`, deletions, docs, guides | config/test/docs | - | see RESEARCH.md deletion inventory | - |
| `LICENSE.txt` / `THIRD-PARTY-NOTICES.txt` assembly in `release.yml` | config | batch | none | none |

---

## D-04, part 1: restore path today

### Order in `Core/Restore/RestoreEngine.cs`

| Line | Step |
|---|---|
| 441 | `_inspector.InspectAsync(listed.FullPath, request.Game, ct)` in `PrepareAsync`; `Refused` returns `Result.Fail` before the question |
| 125-132 | `RestorePrompt` built, `confirm(prompt, ct)` |
| 154 | `EnsureBackupAsync` (safety copy) |
| 182 | second inspection, only if the first was `Inconclusive` |
| 225 | `ExtractArchiveAsync` into staging |
| 245-253 | verify staging: manifest (`VerifyAsync`) or central directory (`VerifyLegacyAsync`) |

### Inspector (`Core/Restore/RestoreArchiveInspector.cs`, `InspectEntriesAsync` from line 126)

Line 187 empty check, line 192 `ArchiveStore.ReadManifestEntryAsync`, then:

```csharp
// lines 198-205: no reserved entry = legacy plan from the central directory
if (read.Value is not { } manifest)
{
    return ArchiveInspection.Usable(
        null,
        new ExtractionPlan(
            [.. legacyFiles.Select(file => new ExtractionEntry(file.Name, null, file.Entry.Length))],
            folderNames));
}
// line 207-210: GameId mismatch -> ArchiveGameMismatch
// line 222: ArchiveVerifier.CheckMembership(...)  -> refused with its error
// line 228: return PlanOf(manifest, path);
```

`legacyFiles` and `folderNames` (collected at lines ~140-180) already exclude the reserved area (`IsInReservedArea`). So the legacy plan of a v1 repack never extracts `.savegamebunker/`. `PhysicalFileOperations.RequireOutsideManifestArea` (Core/IO, line ~602) is the second guard.

### Which mismatch is refused where (important)

The inspector compares **names and empty folders only**, never lengths or hashes (`CheckMembership`, `Core/Backup/ArchiveVerifier.cs:151-197`). A stale manifest therefore fails at different stages:

| Difference between manifest and ZIP | Stage | `ErrorCode` | Question asked? |
|---|---|---|---|
| File added or removed, name respelled, empty folder missing or extra | inspector | `ArchiveCorrupt` (detail text) | no |
| Same names, a length differs | extraction (`PhysicalFileOperations.cs:695` throws `InvalidDataException`; engine maps it) | `ArchiveCorrupt` | yes, safety copy already taken |
| Same names and lengths, content differs | staging verify, line 250 | `VerificationFailed` | yes |
| Unparseable or unsupported manifest, reserved folder without exactly one manifest | inspector (`ArchiveStore.cs:471-511`) | `ArchiveManifestInvalid` | no |

So D-04's "question that says what is different" cannot be built on today's inspector result for the two lower mismatch rows. The inspector decompresses no payload entry (its documented contract, class remarks). Lengths are in the central directory and cost nothing to compare; hashes need a payload read. The planner has to decide this.

**Note on RESEARCH.md:** it says an unchanged v1 repack restores. From code that holds only if the v2 save folder had **no empty folder**: v1 writes no directory entries (part 3), so `CheckMembership` returns "The manifest lists an empty folder the archive does not hold." Not run.

### Typed result to the UI

- Before the journal: `RestoreOutcome.Failed(OperationError)`, class `RestoreFailed(Error, RecoveryPending)`, `IRestoreEngine.cs`.
- `App/Messages.cs:30`: `"Error_" + error.Code`; `ResxCoverageTests` requires a resource per code. `Detail` is not worded.
- `App/ViewModels/RestoreActions.cs:117-139`: dialog title `Restore_Failed_Title`, body `Messages.Describe(failed.Error)`.
- Acceptance mapping: `tests/SavegameBunker.Acceptance/V2/V2Driver.Restore.cs:~180`.
- Texts (`Strings.resx`): `Error_ArchiveCorrupt` (151) "The backup "{0}" is damaged and cannot be read.", `Error_ArchiveManifestInvalid` (155), `Error_VerificationFailed` (143; worded for a *new backup*, "so it was removed", which is also what a restore would show), `Error_ArchiveGameMismatch` (235).

### Prompt data to dialog (pattern to copy for the new line)

`Core/Restore/IRestoreEngine.cs`:

```csharp
public sealed record RestorePrompt(
    GameId Game,
    StoredArchive Archive,
    string SaveFolder,
    string Target,
    DateTime? LiveNewestWriteUtc,
    bool? ArchiveIsComplete);
```

`RestoreEngine.cs:131` fills it with `ready.Inspection.Manifest?.IsComplete`; line 294 repeats it on the result: `restored.WithArchiveCompleteness(inspection.Manifest?.IsComplete)`.

`App/ViewModels/RestorePromptText.cs` (`Lines`, used by `Single` and `Bulk`):

```csharp
lines.Add(prompt.LiveNewestWriteUtc is null ? Strings.Restore_Prompt_NoSaves : Strings.Restore_Prompt_SafetyCopy);
if (prompt.ArchiveIsComplete == false)
{
    lines.Add(Strings.Restore_Prompt_Incomplete);
}
```

`RestoreActions.cs:379-386` (single) and 326-341 (bulk) show the request through `context.AwaitConfirmationAsync`. Buttons: `RestoreId`, `CancelId` (default and dismiss); bulk adds `SkipId`. A core test double builds `RestorePrompt` in `tests/SavegameBunker.App.Tests/Harness/FakeEngine.cs:222`.

A v1 repack keeps the old manifest's `Complete`. Passing it on would state incompleteness about the wrong archive.

---

## D-04, part 2: legacy (manifest-free) path, closest analog

- **Inspect:** plan above; limits, name validation, backslash, collision, file/folder clash and empty checks all run before line 192, so they apply to every archive.
- **Extract:** `ExtractionEntry(name, LastWriteUtc: null, Length: central-directory length)`; `null` keeps the ZIP entry time.
- **Verify** (`Core/Restore/ExtractionVerifier.cs:111-256`): same files and folders both ways, skipping the reserved area (line 162), then per file:

```csharp
if (result.length != entry.Length) { return Fail(stagingRoot, key, "its length differs from the central directory"); }
if (result.crc != entry.Crc32)     { return Fail(stagingRoot, key, "its CRC-32 differs from the central directory"); }
```

- **Engine dispatch** (`RestoreEngine.cs:245-247`) keys on `inspection.Manifest is { }`. A legacy-style verdict (`Manifest == null`) takes CRC verification with no engine change. Recovery dispatches the same way (`RestoreRecovery.cs:450-452`).
- **Safety copy:** unchanged; independent of the chosen archive.
- **Status afterwards:** a restored legacy archive reads `Changed` (BHV-STATUS-146).

---

## D-04, part 3: every other manifest reader, with a stale manifest

"Stale" = parses, right game id, does not match the files.

| Reader | Where | Reads payload? | Behaviour today |
|---|---|---|---|
| Status baseline | `Backup/StatusEngine.cs:~252-275` (`FindBaselineAsync`), 144-175 | no | **Trusts it.** If `IsComplete`, it is the baseline. Live equal to the stale manifest reads `UpToDate` although the archive holds other bytes; otherwise `Changed`, with elapsed time against the archive instant |
| Status older-match | `StatusEngine.cs:~216-245` | no | Trusts it; can report `UpToDate` with a `matched` archive that does not hold those bytes |
| Status skipped count | `StatusEngine.cs:~186-192` | no | Only for `-partial` names |
| Reuse | `Backup/BackupEngine.cs:277-340` (`TryReuseAsync`) | yes, `VerifyAsync` at 324 | Safe: never reused, because full verification fails. Keep `ArchiveVerifier` strict and D-04's "never reused" holds with no change |
| New-backup / relocation verify | `ArchiveVerifier.VerifyEntriesAsync` (80-147) | yes | `ArchiveCorrupt` |
| Restore safety-copy check | `RestoreEngine.cs:562-584` (`IsCoveredAsync`) | no | Reads `safetyRef` only, which was just created or fully verified, so a stale one cannot arrive |
| Recovery, classify safety | `RestoreRecovery.cs:520-545` | yes | `Corrupt` (safety copies only) |
| Recovery, aside re-check | `RestoreRecovery.cs:498-518` | yes | `NotChecked`. A manifest-less result is also `NotChecked` (line 507) |
| Recovery, finish or check staging | `RestoreRecovery.cs:417-465` | inspector + staging verify | Re-inspects `plan.ArchivePath`. **The D-04 verdict must come out the same here without a question**, or an interrupted D-04 restore cannot be finished. The journal (`RestorePlan`) records no verification mode. A test is needed |
| Listing / order | `Backup/ArchiveStore.cs` `MadeAt`, `ReadCreatedUtcAsync` | no | Lists it normally. Only for disputed order with stamp and file time within a day, the **stale `createdUtc`** decides the position, so it can sort too old. "Newest" feeds reuse, status and Ctrl+R |
| Relocation | `Backup/ArchiveRelocator.cs:413-423` | yes, on the staged copy | `VerificationFailed` with cause `ArchiveCorrupt`; the copy is discarded, the archive stays in the old root |
| Delete | `ArchiveStore.DeleteAsync` | no | Unaffected |

Status and listing trusting a stale manifest, and relocation refusing it, exist today and are not restore. D-04 words only restore; "never counts as verified against its manifest" may or may not be read to cover status. Raise it in the plan.

---

## D-04, part 4: v1.0.2 repack against v2 archive

### What v1 writes

`legacy/SavegameBunker/Services/BackupService.cs` `ArchiveSaveDir` (~840-910):

```csharp
using var zip = ZipFile.Open(tempPath, ZipArchiveMode.Create);
foreach (var (relative, length) in EnumerateRelativeFiles(saveDir, excludedDirs, skipped, onExcluded, skipRootArchives))
{
    var entry = zip.CreateEntry(relative, CompressionLevel.Optimal);
    var lastWrite = File.GetLastWriteTime(fullPath);   // clamped to 1980 outside 1980-2107
    entry.LastWriteTime = lastWrite;
```

- Order from `DirectoryWalk.ForEachFile`: files of a folder in enumeration order, then subfolders depth-first. No sort.
- Files only, no directory entries. `.savegamebunker` is not filtered; `manifest.json` is packed as an ordinary file, byte for byte.
- v1 restore is `ZipFile.ExtractToDirectory` (`RestoreService.cs:144`): files get the ZIP DOS time; directory entries become folders (which the next v1 backup drops).
- v1 also packs the folder into its `-pre-restore` safety backups, so the stale manifest travels there too.

### What v2 writes

`ArchiveWriter.cs:~82-96`, `PhysicalFileOperations.cs:~272-303, 651`: files sorted ordinal; then empty-folder entries (`NoCompression`, time = manifest stamp); manifest **last** (`Optimal`, time = the same stamp as `createdUtc`, converted by `ToZipTime` to local DOS time). File entry time = `ToZipTime(source time)`.

### Properties that could separate a v1 repack from a damaged or tampered v2 archive

| Property | v2 archive, also when damaged | v1 repack | Separates? |
|---|---|---|---|
| Manifest entry time against its own `createdUtc` | equal at 2 s DOS resolution (same stamp) | **equal too**: v1 restore and backup preserve the DOS time | **No** |
| Manifest bytes | original | byte-identical original | No (identical manifest in a sibling v2 archive may still exist, but it may be deleted or moved) |
| Compression of files and manifest | `Optimal` | `Optimal` | No |
| Entry names, `/`, UTF-8 | same | same | No (header flag bits for non-ASCII names not measured; not visible through `ZipArchive`) |
| Empty-folder entries | present when manifest lists them | **never** | Partly: any directory entry means "not a v1 repack". Absence proves nothing when the manifest lists none |
| Manifest position | always last | last only if no subfolder is walked after `.savegamebunker`; most names sort after `.`, so usually not last when subfolders exist | Partly: not-last means v2 did not write it. Last proves nothing |
| File order | ordinal, manifest order | root files first, then subfolders, NTFS order | Partly: non-ordinal means not v2's writer. Flat ASCII folders can look identical |
| Entry time of each file against manifest `lastWriteUtc` | all match (2 s), also after payload bit rot | unchanged files match; files changed since the restore are newer | Separates real play from bit rot. Does not separate deliberate tampering, which can set any time. Time-zone or DST dependent |
| File set against manifest | equal unless tampered or truncated | differs when saves were added or removed | Not alone: that is exactly what a tampered archive looks like |
| Name stamp against `createdUtc` | stamp is taken after write and verify, so minutes later; arbitrary for hand renames | at least one restore plus one change later, often days | Heuristic only: long backups, renames, zone changes |
| Extra entries under `.savegamebunker/` | none | only if the folder held some | No |
| `-partial` in name against `complete` | agree | can disagree (v1 names by its own reads; manifest keeps the old flag) | Weak, rare |

No property proves origin. Tampering that imitates a v1 archive is possible in every row, and simply removing the reserved folder already makes any archive restore as legacy. The realistic line is accidental damage against v1 repack. Also: a damaged v2 archive whose bytes rot keeps a correct central-directory CRC that no longer matches the data, so the legacy CRC check (part 2) still refuses bit rot even if it is mistaken for a v1 repack. It does not catch a truncated-and-rewritten or edited ZIP, which has consistent CRCs.

Order and position are observable as `ZipArchive.Entries` order (central-directory order).

---

## D-04, part 5: what pins the refusal, and test helpers

### Tests

| Test | Pins |
|---|---|
| `CT/Restore/RestoreArchiveInspectorTests.cs:149` `A_manifest_that_lists_a_file_the_zip_lacks_is_refused` | BHV-RESTORE-083 |
| same, `:158` `A_zip_file_the_manifest_does_not_list_is_refused` | BHV-RESTORE-083 |
| same, `:167` unsupported version | stays refused |
| `CT/Restore/RestoreEngineTests.cs:~573` `An_entry_damaged_after_its_manifest_is_a_corrupt_archive_and_no_exception_escapes` | BHV-RESTORE-132 |
| same, `:~620` staging time / byte check | BHV-RESTORE-134 |
| `CT/Restore/RestoreFailureTests.cs:328`, `RestoreRecoveryBehaviorTests.cs:335` | `VerificationFailed` |
| `CT/Backup/ArchiveVerifierTests.cs`, `ArchiveStoreTests.cs:~490-535, 720-732`, `ManifestTests.cs` | verifier and reader stay strict |
| `CT/Backup/ReuseTests.cs` (BHV-BACKUP-304, 305) | never reused |

The two inspector tests use a `V2Zip` whose manifest entry time is the DOS default (now), not the `Stamp` in `createdUtc`, and which writes the manifest last. They are the natural "refused neighbours"; check that they stay refused under whatever rule is chosen.

### Wiki and specification

- `docs/wiki/behaviors/restore-limits.md:121` BHV-RESTORE-083 (change); `:105` BHV-RESTORE-080 (legacy analog)
- `docs/wiki/behaviors/backup-engine.md:26` BHV-BACKUP-202, `:166` 271, `:290` 304, `:294` 305
- `docs/wiki/behaviors/backup-listing.md:135` BHV-BACKUP-253 ("never read as legacy")
- `docs/wiki/behaviors/restore-swap.md:195` BHV-RESTORE-070 area (staging check against manifest)
- `docs/wiki/behaviors/ui-shell.md:313` BHV-UI-170 (question line order)
- `docs/wiki/invariants/untrusted-archive-limits.md`
- `SPEC.md:333` ("a v1 reader still sees the same files"), `:501-503` (refused before the question), `:517-519` (extraction and verification), `:~705-712`
- `docs/DECISIONS.md:44, 69, 70`
- "Fails closed, never legacy" wording: `docs/wiki/invariants/untrusted-archive-limits.md:72-77`, `.planning/MILESTONE-CONTEXT.md:243`
- Highest ids seen: BHV-RESTORE-155, BHV-UI-329 (take the next free id and run `scripts/lint-wiki.ps1`)

### Helpers that craft such archives

| Helper | Where | Use |
|---|---|---|
| `V2Zip(fileName, files, manifestFiles, emptyFolders, game, mutateManifest)` | `CT/Restore/RestoreArchiveInspectorTests.cs:~367-410` | holds-versus-claims mismatch; no entry times, manifest last |
| `ZipOf(fileName, names, dataOf)` | same, `:~348` | legacy ZIP |
| `PlaceLegacy(engine, fileName, entries, level)` | `CT/Restore/RestoreLegacyArchiveTests.cs:63` | legacy ZIP in the game's archive folder |
| `Craft(..., manifestFirst, directories)`, `CraftRaw` | `CT/Backup/ArchiveVerifierTests.cs:~351-405` | controls manifest position |
| `ArchivedAsync`, `DamageDeflatedEntry` | `CT/Restore/RestoreEngineTests.cs` | real v2 archive, then damaged |
| `RestoreWorld.RestoreAsync`, `TreeOf`, `RestoreSiblings`, `JournalFiles` | `CT/Restore/RestoreWorld.cs` | engine-level assertions |

A faithful v1 repack can be built in Core tests as: real v2 backup, then re-zip the extracted tree with a `.savegamebunker/manifest.json` in v1 order, files only, entry times preserved. Running v1 itself is not an option after `legacy/` is deleted.

Accepted-case assertion shape (BHV-RESTORE-132 style):

```csharp
RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);
Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
Assert.Empty(_world.RestoreSiblings());
Assert.Empty(_world.JournalFiles());
Assert.Equal(0, run.SwapBegins);
```

---

## Other files

### `App/SavegameBunker.App.csproj`

**Analog:** `legacy/SavegameBunker/SavegameBunker.csproj`. Copy `<AssemblyName>SavegameBunker</AssemblyName>`, `<ApplicationManifest>app.manifest</ApplicationManifest>`, the documentation suppression (RESEARCH: use `PublishDocumentationFiles`, plural) and:

```xml
<PropertyGroup Condition="'$(PublishSingleFile)' == 'true'">
  <SelfContained>true</SelfContained>
  <RuntimeIdentifier>win-x64</RuntimeIdentifier>
  <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
</PropertyGroup>
```

Replace the comment "phase 8 names the shipped exe". The `BuildDate` attribute is already there. Pack URIs to rename: see RESEARCH "Publish gap".

### `.github/workflows/release.yml`

Repoint the cache key, the `csproj_version` grep and the publish path (all name `legacy/SavegameBunker/SavegameBunker.csproj`). Keep the step style (`set -euo pipefail`, `test -f` / `test ! -f` assertions, SHA-pinned actions, `persist-credentials: false`). For moving `pip install` out of the `contents: write` job, copy the `build` / `deploy` split of `pages.yml`.

### D-11 acceptance test in `RestoreContract.cs`

**Analog:** lines 446-472:

```csharp
[Fact]
[Trait("Behavior", "BHV-RESTORE-017")]
[Trait("Slice", "Restore")]
public async Task A_verification_mismatch_names_the_archive_path_and_detail_and_removes_the_temp_dir()
{
    var driver = CreateDriver();
    using var world = TestWorld.Create();
    var game = WithSaveFile(world);
    ...
    var snapshot = Snapshot(game.SaveDir);
    var outcome = await RestoreAsync(driver, game, crafted);
    AssertFailed(outcome, RestoreFailureCode.VerificationFailed);
    Assert.Equal(snapshot, Snapshot(game.SaveDir));
    AssertNothingBesideTheSaveFolder(game.SaveDir);
}
```

After the `legacy/` deletion only `V2Driver` runs it.

## Shared Patterns

- **Outcomes:** `OperationError.Of(ErrorCode.X, path).WithDetail(...)`; Core words nothing; every code needs `Error_<Code>` in resx.
- **Failure before the swap:** `FailCleanAsync(attempt, error)` (`RestoreEngine.cs`).
- **Texts:** `Strings.resx` plus checked-in `Strings.Designer.cs`; unworded text is a marked draft listed in UI-SPEC section 16.
- **Same commit:** code, test, BHV entry, SPEC, DECISIONS (D-04).

## No Analog Found

| File | Reason |
|---|---|
| `THIRD-PARTY-NOTICES.txt` assembly, wpf notices text | no notices are packed today |
| Recognition of a v1 repack | no code classifies an archive's origin; the design is open |

## Metadata

**Searched:** `src/`, `tests/`, `legacy/SavegameBunker/Services`, `docs/wiki/behaviors`, workflows.
**Not checked:** nothing was executed; ZIP header flag bits; `pages.yml` deploy behaviour beyond reading.
