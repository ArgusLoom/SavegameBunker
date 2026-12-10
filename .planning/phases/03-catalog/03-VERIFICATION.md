---
phase: 03-catalog
verified: 2026-12-11T12:00:00Z
status: human_needed
score: 7/9 must-haves verified
covered_files:
  - ".planning/phases/03-catalog/03-01-PLAN.md"
  - ".planning/phases/03-catalog/03-01-SUMMARY.md"
  - ".planning/phases/03-catalog/03-02-PLAN.md"
  - ".planning/phases/03-catalog/03-02-SUMMARY.md"
  - "src/SavegameBunker.App/App.xaml.cs"
  - "src/SavegameBunker.App/Infrastructure/SingleInstanceGuard.cs"
  - "src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs"
  - "src/SavegameBunker.App/StartupErrorBox.cs"
  - "src/SavegameBunker.Core/Catalog/CatalogData.cs"
  - "src/SavegameBunker.Core/Catalog/CatalogFile.cs"
  - "src/SavegameBunker.Core/Catalog/CatalogLoad.cs"
  - "src/SavegameBunker.Core/Catalog/CatalogSaveResult.cs"
  - "src/SavegameBunker.Core/Catalog/CatalogService.cs"
  - "src/SavegameBunker.Core/Catalog/CatalogSession.cs"
  - "src/SavegameBunker.Core/EngineServices.cs"
  - "src/SavegameBunker.Core/Layout/BoundedCanonicalizer.cs"
  - "src/SavegameBunker.Core/Layout/LayoutChecker.cs"
  - "src/SavegameBunker.Core/Layout/LayoutVerdict.cs"
  - "tests/SavegameBunker.Acceptance/V2/V2Driver.Catalog.cs"
  - "tests/SavegameBunker.App.Tests/LayoutWindowsFixtureTests.cs"
  - "tests/SavegameBunker.App.Tests/SingleInstanceGuardTests.cs"
  - "tests/SavegameBunker.Core.Tests/Catalog/CatalogFaultTests.cs"
  - "tests/SavegameBunker.Core.Tests/Catalog/CatalogLoadTests.cs"
  - "tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs"
  - "tests/SavegameBunker.Core.Tests/Layout/LayoutCheckerTests.cs"
covered_digest: "v4:sha256:18a8714daaea12ee87ae1cf055fdd16c4a3af23fdd411bac69b00eefe46797f8"
behavior_unverified: 2
overrides_applied: 0
re_verification:
  previous_status: gaps_found
  previous_score: 6/9
  gaps_closed:
    - "CR-01: a hand edit saved during the slow overlap check is no longer overwritten (second D-01 compare before the first write, .bak cut from the bytes compared)"
    - "WR-04: a save that adds or changes a game now checks the whole set, so a new archive folder linked into an unchanged game's save folder is refused"
  gaps_remaining: []
  regressions: []
behavior_unverified_items:
  - truth: "SC5 (CAT-06): a second real copy of the app shows 'SavegameBunker is already running with the games list <path>' through StartupErrorBox.ShowWarning and exits with code 0; OnExit clears the marker and closes the guard"
    test: "Start the built app, then start it a second time (with and without a catalog path argument)."
    expected: "The second copy shows a warning box with caption SavegameBunker naming the first copy's catalog, then exits with code 0. The first copy keeps running. Closing the first copy removes open-catalog.txt, and a new start works."
    why_human: "App.OnStartup and OnExit are wired (SingleInstanceGuard.TryAcquire, StartupErrorBox.ShowWarning, Shutdown(0), _recordTask awaited in OnExit, guard disposed in finally), and the guard and marker classes are unit tested, but no test starts a second WPF process, so the box text, the exit code and the OnExit order are present and unexercised."
  - truth: "SC2 (CAT-03): 8.3 and SMB-loopback spellings of a folder give the same verdict as the plain path on the real WindowsPathCanonicalizer"
    test: "Run LayoutWindowsFixtureTests (BHV-LAYOUT-017, BHV-LAYOUT-018) on windows-latest CI, or on a host with 8.3 names and an admin share enabled."
    expected: "Both tests run (do not skip) and pass."
    why_human: "On this host both skip (platform: windows-paths 8.3 names disabled; platform: windows-paths smb-loopback admin share unavailable; I re-ran them and saw the same two skips). The loopback admin-share mapping in WindowsPathCanonicalizer has never been exercised; spike 02 could not observe it either."
human_verification:
  - test: "Second copy of the app (CAT-06). Start the built app twice, with and without a catalog path argument."
    expected: "The second copy shows a warning box (caption SavegameBunker) naming the first copy's games list and exits with code 0; the first keeps running; after the first closes, open-catalog.txt is gone and a new start works."
    why_human: "No test starts a second WPF process."
  - test: "8.3 and loopback spellings (CAT-03). Confirm BHV-LAYOUT-017 and BHV-LAYOUT-018 run and pass on a windows-latest CI run."
    expected: "Both run (not skipped) and pass."
    why_human: "Host capability; they skip here."
---

# Phase 3: Catalog Verification Report

**Phase Goal:** The user's catalog loads, seeds and saves without ever losing a hand edit, a layout where a backup folder overlaps a save folder is refused before any file is touched, and a second copy of the app cannot run
**Verified:** 2026-12-11
**Status:** human_needed
**Re-verification:** Yes, after gap closure (previous status gaps_found, 6/9)

## Goal Achievement

Both gaps from the previous report are closed in the code, and the tests that pin them discriminate. No FAILED truth remains. The phase is not `passed` only because two truths are present and wired but have no automated behavioral evidence on this host: the second-copy notice and exit (no test starts a second WPF process), and the 8.3 and SMB-loopback spellings (host skips).

### Re-check of the previous gaps (read in code, not taken from REVIEW-FIX.md)

**CR-01 (blocker on SC4, CAT-05, D-01): closed.** `CatalogSession.SaveCoreAsync` now has this order:

1. D-07 fatal check, then `CompareWithDiskAsync` (D-01, line 121) and `RefuseChangedAsync` on a difference.
2. Damaged-entry check (D-06), `FirstInvalidPosition` check (WR-01), read-only check.
3. `FindOverlapAsync` (line 168), the slow awaited step.
4. A second `CompareWithDiskAsync` (line 180) after the slow step and before any mutation. A mismatch refuses with `CatalogChangedExternally` and reloads; a read failure refuses.
5. The safety copy is written from `onDisk`, the bytes the second compare read (line 195), not from `_baseline`.
6. The catalog is written through temp and replace; `SetLoadedAsync` then runs with `CancellationToken.None`.

What remains is the window between the second compare and the replace (the `.bak` write, the temp write and the rename). That is milliseconds of local I/O with no awaited network resolve, which is the window SPEC.md line 119 and AR-03-02 describe. SPEC.md was revised to say exactly this (second compare named, `.bak` holds the bytes on disk when the compare passed). The accepted-risk premise now holds.

**Test discrimination, BHV-CATALOG-060** (`CatalogWriterTests.cs` lines 44-87): a `ScriptedCanonicalizer` blocks the first resolve after the session is armed, which is the overlap check's resolve. The test waits for `entered`, asserts the save task is not complete, rewrites the catalog while the check is blocked, then releases. It asserts `CatalogChangedExternally`, the external bytes on disk, `["games.json"]` only (no `.bak`, no temp) and the reloaded session content. Without the second compare, the first compare has already passed, so the save would replace the file and the test would fail on `IsSaved`. It discriminates. It also asserts no `.bak` holding stale bytes.

**WR-04 (CAT-03): closed.** `FindOverlapAsync` (lines 489-524) computes the touched set. When it is non-empty it checks every game against the backup root and all archive folders. It refuses on a touched game's overlap or on a game that was not already overlapping at the last load. BHV-LAYOUT-019 (`LayoutCheckerTests.cs` lines 370-392) builds a link `<backup>/foo` into the unchanged game `alpha`'s save folder, loads (disjoint), adds `foo`, and asserts `LayoutSaveFolderContainsBackup`, the archive-folder path in the error, and the file untouched. The old code looked only at `foo` and would have saved. BHV-LAYOUT-013 (an existing overlap does not block an unrelated save) is still in the file at line 356-367 and passes. Known edge, stated in REVIEW-FIX.md and accepted: a game that already overlapped and gains a second different overlap through the same save is not refused again.

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | SC1 (CAT-01, CAT-02): absent catalog seeded, malformed reported and untouched, command-line path else games.json beside the exe, missing or unreachable folder reported and never seeded; Catalog slice passes on V2Driver with none pending | VERIFIED | `V2Driver.Catalog.cs` has no `Pending.` marker; Core catalog tests BHV-CATALOG-054..057 and 067 pass in my run. `LoadFreshAsync` checks `Directory.Exists(folder)` before seeding. BHV-CATALOG-059 (rewritten) holds the 1 GiB file under an exclusive lock, so only the size check can produce `CatalogMalformed`; a read would give `CatalogUnreadable`. It has no timer or allocation counter and discriminates (the fixer disabled the size check and it failed). BHV-CATALOG-067: `"bad\0path"` does not throw and loads as `CatalogUnreadable`. |
| 2 | SC2 (CAT-03): overlap refused on resolved paths at load, on backup-folder change, on game add or change and by `RequireDisjointAsync`; junction, subst, 8.3, SMB-loopback, nonexistent-subfolder, trailing-separator and `..` give the plain verdict; `D:\Backup` not inside `D:\Backups` | PRESENT_BEHAVIOR_UNVERIFIED | Load check, save check (now whole-set when anything is added or changed, BHV-LAYOUT-019) and `RequireDisjointAsync` exist and are wired; BHV-LAYOUT-001..016, 019 and 020 pass. 8.3 (017) and loopback (018) skip here (re-run by me: 8 passed, 2 skipped), so two named spellings still have no behavioral evidence. IN-03 fix: a `\\?\` or `\\.\` path with a dot segment resolves to Unknown (fail closed), pinned by BHV-LAYOUT-020. |
| 3 | SC3 (CAT-04): tri-state verdicts; load never blocks or fails on Unknown; an action refuses on it; off-thread resolve with time limit and per-volume cache | VERIFIED | Unchanged since the last verification; BHV-LAYOUT-009..012, 014 pass in the Core run (47 passed, 1 skipped). |
| 4 | SC4 (CAT-05, D-01): a save writes only when the file is byte-identical to what the session loaded or wrote; an external edit between load and save, or during the save's slow check, is never overwritten | VERIFIED | Second D-01 compare after `FindOverlapAsync` (lines 177-189); `.bak` cut from the compared bytes. BHV-CATALOG-039/040 (plain edit) and BHV-CATALOG-060 (edit during the overlap check) pass. The only residual is the local-I/O window the SPEC accepts. |
| 5 | D-02 to D-07 and the rest of CAT-05: reload after refusal, `.bak` before the first write of each adopted version, `.bak` failure refuses the write, temp-and-rename for both files, damaged entries block, malformed never written, symlink, read-only, held-open, external deletion, a game the next load would drop is refused (WR-01), cancellation leaves no torn state (WR-02) | VERIFIED | BHV-CATALOG-041..053, 058 pass. New: 061 (six invalid shapes refused, file, `.bak` and session untouched, a valid save still works after), 062 (cancel after the catalog replace: saved, next save not refused), 063 (cancel after each earlier call: old catalog, no `.tmp`), 064 (cancelled reload keeps the baseline), 065 (hand edit adopted by a reload gets its own `.bak`: `.bak` equals the hand-edit bytes, which differ from the pre-session file), 066 (a reload that finds the session's own bytes leaves the `.bak` holding the pre-session file). 065 and 066 fail against opposite wrong implementations (never reset, always reset), so they bracket the D-03 amendment. BHV-CATALOG-049 (symlink) skips here for privilege. |
| 6 | SC5 guard (CAT-06): `Global\SavegameBunker.<SID>` mutex, second TryAcquire returns null, `UnauthorizedAccessException` counts as running, guard survives GC, Dispose never calls ReleaseMutex | VERIFIED | BHV-INSTANCE-001..007 pass (App.Tests filter: all non-skipped pass). `WindowsIdentity` is now disposed (IN-01). WR-05 (static `_root`) was skipped by owner decision; code and GC test BHV-INSTANCE-003 are unchanged. |
| 7 | SC5 notice (CAT-06): the second copy shows "SavegameBunker is already running with the games list <path>" through the one exempt MessageBoxW file and exits with code 0 | PRESENT_BEHAVIOR_UNVERIFIED | `App.OnStartup` (read in full) acquires the guard before any window, calls `StartupErrorBox.ShowWarning`, then `Shutdown(0)`. `OnExit` awaits `_recordTask` then clears the marker inside a 2 s bounded `Task.Run`, swallows timeout and other errors, and disposes the guard in `finally` (IN-02). A turned-away copy holds no guard and never touches the marker. No automated test starts a second WPF process. |
| 8 | SPEC.md and docs/DECISIONS.md state D-01..D-07, CAT-02, OD1, OD14, OD22 and OD25 as v2.0 behaviour | VERIFIED | Previously verified. SPEC.md now also states the D-03 amendment (safety copy per adopted on-disk version) and the revised F3 limit; the seeded template comment matches (CatalogFile.cs diff). `03-CONTEXT.md` D-03 carries an "amended 2026-12-11" entry (line 31). |
| 9 | Exit gate: "V2 progress: 151 of 357", ROADMAP and STATE record it, skip allowance no longer names Catalog | VERIFIED | Unchanged. `git diff 0e6084e..HEAD -- scripts build` is empty. The fixer's Linux-leg count of 126 is the Linux-only figure from a different leg and does not conflict with the Windows-run 151 in ROADMAP; no Acceptance code changed (`V2Driver.Catalog.cs` is not in the diff stat). |

**Score:** 7/9 truths verified (2 present, behavior-unverified; 0 failed)

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `Core/Catalog/CatalogSession.cs` | The one catalog writer | VERIFIED | Read in full; the CR-01 order defect is gone. |
| `Core/Catalog/CatalogService.cs` | Open, path choice, backup root, marker | VERIFIED | `ResolveCatalogPath` now returns the argument as given when it is not a path (IN-05). |
| `Core/Catalog/CatalogFile.cs` | Parse, validate, serialize, seed, `FirstInvalidPosition` | VERIFIED | `FirstInvalidPosition` applies the loader's rules (valid id, non-blank name and folder, case-insensitive duplicate). |
| `Core/Layout/*` | Tri-state check, time limit, slow-volume mark | VERIFIED | Unchanged. |
| `Core/Outcomes/ErrorCode.cs`, `App/Properties/Strings.resx` | New `CatalogInvalidEntry` code and its text | VERIFIED | Added in c9e5ee3; text lives only in `Strings.resx`. |
| `App/Infrastructure/SingleInstanceGuard.cs`, `WindowsPathCanonicalizer.cs` | Guard; canonicalizer with the verbatim-dot-segment guard | VERIFIED | Diffs read. |
| `App/App.xaml.cs` | Startup guard, notice, exit order | VERIFIED (behavior unexercised) | See truth 7. |
| `docs/wiki/behaviors/*`, `index.md`, `log.md` | BHV pages for 060..067, LAYOUT-019/020 | VERIFIED | `scripts/lint-wiki.ps1`: 0 errors, 0 warnings (I ran it). |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| V2Driver.Catalog.cs | CatalogService | `Catalog.OpenAsync` | WIRED | Unchanged. |
| CatalogSession | IFileOperations | `WriteDurableAsync`, `ReplaceFileAsync`, `PublishNewAsync` | WIRED | `WriteThroughTempAsync` for both `.bak` and catalog. |
| CatalogSession | LayoutChecker | `CheckSomeAsync` at load and at save | WIRED | Used in `SetLoadedAsync` and `FindOverlapAsync`. |
| CatalogSession.SaveCoreAsync | CompareWithDiskAsync (second call) | after `FindOverlapAsync`, before the first mutation | WIRED | Lines 168 then 180, then 195 and 207. |
| App.xaml.cs | SingleInstanceGuard, StartupErrorBox | `TryAcquire`, `ShowWarning` | WIRED | Read in full. |
| EngineServices | CatalogService | `Catalog = ` | WIRED | Unchanged. |

### Data-Flow Trace (Level 4)

| Artifact | Data Variable | Source | Produces Real Data | Status |
|----------|---------------|--------|--------------------|--------|
| CatalogSession.Current | Data, Problems, Layout | `File.ReadAllBytesAsync` of the resolved path, `CatalogFile.Parse`, `LayoutChecker.CheckSomeAsync` | Yes | FLOWING |
| `.bak` content | `onDisk` | bytes read by the second compare, equal to the baseline at that moment | Yes | FLOWING |
| App second-copy text | `open` | `ReadOpenCatalogMarker` reading the file written by `RecordOpenCatalogAsync` | Yes | FLOWING |

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Core catalog and layout tests, including BHV-CATALOG-060..067 and BHV-LAYOUT-019 | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~Core.Tests.Catalog\|FullyQualifiedName~Core.Tests.Layout"` | Passed 47, Skipped 1 (symlink privilege), Failed 0. The new tests are not among the skipped. | PASS |
| App fixtures, guard and marker tests, including BHV-LAYOUT-020 | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "...LayoutWindowsFixtureTests\|...SingleInstanceGuardTests\|...OpenCatalogMarker"` | Passed 8, Skipped 2 (8.3, loopback), Failed 0 | PASS |
| Wiki lint | `pwsh -NoProfile -File scripts/lint-wiki.ps1` | 0 errors, 0 warnings | PASS |
| Full solution | Orchestrator evidence, `dotnet build -warnaserror` exit 0, `dotnet test SavegameBunker.sln` 0 failed (Acceptance 206/209 skipped, App.Tests 130/8, Acceptance.V1 348/25, Core.Tests 577/10) | Not re-run by me | PASS (reported) |

### Probe Execution

Step 7c: neither plan declares a `probe-*.sh`. SKIPPED.

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|-------------|-------------|--------|----------|
| CAT-01 | 03-01, 03-02 | Seed absent, report malformed, v1 path choice | SATISFIED | Truth 1 |
| CAT-02 | 03-01, 03-02 | Missing or unreachable folder reported, never seeded or substituted | SATISFIED | Truth 1, BHV-CATALOG-054/055/059 |
| CAT-03 | 03-01, 03-02 | Overlap refused on resolved paths at load, save and before actions | SATISFIED in code, NEEDS HUMAN for 8.3 and loopback | Truth 2; WR-04 gap closed (BHV-LAYOUT-019) |
| CAT-04 | 03-01, 03-02 | Tri-state, time limit, per-volume cache | SATISFIED | Truth 3 |
| CAT-05 | 03-01, 03-02 | Edits never overwrite an external edit; temp file; link resolved once | SATISFIED | Truths 4 and 5 (BHV-CATALOG-060 closes CR-01) |
| CAT-06 | 03-02 | Second copy told and exits; `Global\` mutex | NEEDS HUMAN | Truth 6 verified; truth 7 unexercised |

All six IDs appear in the plan frontmatter (03-01: CAT-01..05, 03-02: CAT-01..06) and in REQUIREMENTS.md (lines 56-61). No orphaned requirement. REQUIREMENTS.md currently shows the six boxes unchecked and the traceability rows as "Gaps Found" (lines 189-194, set by commit 2d50089). They are not marked Complete here. The orchestrator should set CAT-01, CAT-02, CAT-04 and CAT-05 to Complete now, and CAT-03 and CAT-06 once the human items below are accepted.

### Prohibitions

| Prohibition | Tier | Result |
|-------------|------|--------|
| No write when disk bytes differ from baseline; no merge, no re-apply (D-01, D-02) | test | Holds, including during the overlap check (BHV-CATALOG-039/040/060). |
| No folder creation or seeding into a missing folder; no write over malformed (CAT-02, D-07) | test | Holds (BHV-CATALOG-047/054/057/059). |
| Load never fails, blocks or drops a game on Unknown (CAT-04) | test | Holds (BHV-LAYOUT-009/014). |
| Acceptance never references App | test | Holds (no ProjectReference; `V2Driver.Catalog.cs` unchanged). |
| No new guard, lint, gate script or analyzer fixture (tooling freeze) | judgment | NON-AUTHORITATIVE LLM verdict: holds. `git diff 0e6084e..HEAD -- scripts build` lists no file. `unverified-prohibition: human review recommended`. |
| No test assertion weakened to make a platform pass (plan 02) | judgment | NON-AUTHORITATIVE LLM verdict: holds. BHV-CATALOG-059 was rewritten to a stricter, deterministic form (a read would change the outcome); the fixer's skip text had to use the gate's `platform: file-lock` vocabulary rather than changing the gate. `unverified-prohibition: human review recommended`. |

### Anti-Patterns Found

None. No TBD, FIXME, XXX, TODO, HACK or PLACEHOLDER in the changed catalog, layout, guard or App startup files.

### Skipped review items (owner decisions, not gaps)

- **WR-05** (static `_root` in `SingleInstanceGuard`): kept; required by plan 03-02 Task 5 and pinned by BHV-INSTANCE-003.
- **IN-04** (loopback detection knows localhost, loopback addresses and the NetBIOS machine name only): accepted limitation; a DNS name or LAN address of this machine can read as Disjoint. Recorded in `docs/wiki/pitfalls/final-paths-on-windows.md`. It is a documented residual under CAT-03, not a defect in the shipped scope.
- Residual edge in WR-04's fix: a game that already overlapped at the last load and gains a second, different overlap in the same save is not refused again, because it is already reported. Recorded in REVIEW-FIX.md.

### Human Verification Required

1. **Second copy of the app (CAT-06).** Start the built app twice, with and without a catalog path argument. Expected: the second copy shows a warning box (caption SavegameBunker) naming the first copy's games list and exits with code 0; the first keeps running; after the first closes, `open-catalog.txt` is gone and a new start works. Why human: no test starts a second WPF process.
2. **8.3 and loopback spellings (CAT-03).** Confirm BHV-LAYOUT-017 and BHV-LAYOUT-018 run and pass on a windows-latest CI run. Why human: they skip on this host (8.3 names disabled, admin share unavailable); the loopback mapping is unexercised.

### Gaps Summary

No gaps. CR-01 and WR-04 are closed in code and pinned by tests that fail without their fix (BHV-CATALOG-060, BHV-LAYOUT-019). The remaining review items are fixed or skipped by owner decision with the reasoning recorded. The status is `human_needed` solely because of the two present-but-unexercised items above; both are host or process limits, not missing implementation.

Deferred items: none.

---

_Verified: 2026-12-11_
_Verifier: Claude (gsd-verifier)_
