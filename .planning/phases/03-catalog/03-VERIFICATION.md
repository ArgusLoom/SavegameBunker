---
phase: 03-catalog
verified: 2026-12-10T23:59:00Z
status: gaps_found
score: 6/9 must-haves verified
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
  - "tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs"
  - "tests/SavegameBunker.Core.Tests/Layout/LayoutCheckerTests.cs"
covered_digest: "v4:sha256:a05bcd231d7dcd278062ee14aef5f3c60cdf5809da6e9a81ba38e349d431012d"
behavior_unverified: 2
overrides_applied: 0
gaps:
  - truth: "A catalog edit from the UI never overwrites an external edit: the writer re-reads and byte-compares with what the session loaded before replacing it (SC4, CAT-05, D-01); the goal clause 'without ever losing a hand edit'"
    status: failed
    reason: "CatalogSession.SaveCoreAsync compares the disk with _baseline once (line 113), then awaits the read-only check and FindOverlapAsync (line 152) before the first write (lines 162-177). FindOverlapAsync resolves the backup root, every archive folder and each changed save folder through BoundedCanonicalizer, which waits up to LayoutChecker.ResolveTimeLimit (3 s) per volume. A hand edit saved in that window is overwritten by ReplaceFileAsync, and the first-write safety copy is cut from the stale in-memory _baseline (line 165), not from the bytes now on disk, so the edit survives nowhere. SPEC.md (line 119), MILESTONE-CONTEXT F3 and accepted risk AR-03-02 accept only 'a few milliseconds' between compare and replace; this path makes the window seconds long on a slow volume and nothing re-checks. No test holds the canonicalizer, edits the file and asserts the refusal (BHV-CATALOG-052/053 inject I/O faults only)."
    artifacts:
      - path: "src/SavegameBunker.Core/Catalog/CatalogSession.cs"
        issue: "Lines 113-185: one D-01 compare, then a slow awaited overlap check, then the safety copy from stale baseline and the replace, with no second compare."
    missing:
      - "Compare with the disk again immediately before the first mutation (after FindOverlapAsync), refuse with CatalogChangedExternally and reload on a mismatch, or run the overlap check before the D-01 compare."
      - "A Core test that blocks the canonicalizer (ScriptedCanonicalizer, as BHV-CATALOG-055 does), edits the file while the overlap check is blocked, and asserts CatalogChangedExternally, the external bytes surviving and no .bak holding stale bytes."
behavior_unverified_items:
  - truth: "SC5 (CAT-06): a second real copy of the app shows 'SavegameBunker is already running with the games list <path>' through StartupErrorBox.ShowWarning and exits with code 0; OnExit clears the marker and closes the guard"
    test: "Start the built app, then start it a second time (with and without a catalog path argument)."
    expected: "The second copy shows a warning box with caption SavegameBunker naming the first copy's catalog, then exits with code 0. The first copy keeps running. Closing the first copy removes open-catalog.txt, and a new start works."
    why_human: "App.OnStartup and OnExit are wired (SingleInstanceGuard.TryAcquire, StartupErrorBox.ShowWarning, Shutdown(0)), and the guard and marker classes are unit tested, but no test starts a second WPF process, so the box text, the exit code and the OnExit order are present and unexercised."
  - truth: "SC2 (CAT-03): 8.3 and SMB-loopback spellings of a folder give the same verdict as the plain path on the real WindowsPathCanonicalizer"
    test: "Run LayoutWindowsFixtureTests (BHV-LAYOUT-017, BHV-LAYOUT-018) on windows-latest CI, or on a host with 8.3 names and an admin share enabled."
    expected: "Both tests run (do not skip) and pass."
    why_human: "On this host both skip (platform: windows-paths 8.3 names disabled; platform: windows-paths smb-loopback admin share unavailable). The loopback admin-share mapping in WindowsPathCanonicalizer has never been exercised; spike 02 could not observe it either."
---

# Phase 3: Catalog Verification Report

**Phase Goal:** The user's catalog loads, seeds and saves without ever losing a hand edit, a layout where a backup folder overlaps a save folder is refused before any file is touched, and a second copy of the app cannot run
**Verified:** 2026-12-10
**Status:** gaps_found
**Re-verification:** No, initial verification

## Goal Achievement

The load, seed, overlap and single-instance halves of the goal are built and tested. The first clause is not fully met: one reachable path in the catalog writer loses a hand edit (CR-01 in 03-REVIEW.md). I read `CatalogSession.SaveCoreAsync` myself and confirm the finding.

### CR-01 weighed against "without ever losing a hand edit"

Confirmed, not taken from the review. Order of work in `SaveCoreAsync`:

1. Line 113: `CompareWithDiskAsync(resolved, baseline)` is the only D-01 check.
2. Lines 126-148: damaged-entry and read-only checks (cheap).
3. Line 152: `await FindOverlapAsync(...)`. When the save adds or changes a game, or the backup root changed, this resolves the root, every archive folder and the save folders through `BoundedCanonicalizer`. Each resolve can wait up to 3 s (`ResolveTimeLimit`), per volume, on a slow or dead share. Spike 02 measured a dead share at 21 s.
4. Line 165: the safety copy writes `baseline`, the stale in-memory bytes.
5. Line 177: `ReplaceFileAsync` replaces the file.

Nothing compares the disk again after step 3. A hand edit saved during step 3 is replaced in step 5, and the `.bak` holds the old baseline, so the edit exists nowhere. That is the outcome the phase exists to prevent.

The owner accepted a residual window (SPEC.md line 119, MILESTONE-CONTEXT F3, AR-03-02 in 03-SECURITY.md) described as "a few milliseconds" between compare and replace. The implementation widens it to the time of an awaited, network-bound overlap check. The accepted-risk premise ("the window is milliseconds") does not hold on this path, so the acceptance does not cover it. The fix is small (a second compare right before the first mutation) and is not scheduled for a later phase. I rate it a BLOCKER on SC4 / CAT-05 / D-01.

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | SC1 (CAT-01, CAT-02): absent catalog seeded, malformed reported and untouched, command-line path else games.json beside the exe, missing or unreachable folder reported and never seeded; Catalog slice passes on V2Driver with none pending | VERIFIED | `V2Driver.Catalog.cs` has 0 `Pending.` markers; `skip-allowance.json` is `["Backup","Status","Scan","Restore"]`; Core tests BHV-CATALOG-054/055/056/057/059 exist and pass (I ran the Catalog and Layout Core.Tests filter: 38 passed, 1 skipped, 0 failed); orchestrator run: Acceptance 206 passed, 0 failed, gate "V2 progress: 151 of 357". CatalogSession.LoadCoreAsync checks `Directory.Exists(folder)` before seeding, so no folder is created. |
| 2 | SC2 (CAT-03): overlap refused on resolved paths at load, on backup-folder change, on game add or change and by `RequireDisjointAsync`; junction, subst, 8.3, SMB-loopback, nonexistent-subfolder, trailing-separator and `..` give the plain verdict; `D:\Backup` not inside `D:\Backups` | PRESENT_BEHAVIOR_UNVERIFIED | Load check (`SetLoadedAsync`), save check (`FindOverlapAsync`) and `RequireDisjointAsync` exist and are wired. BHV-LAYOUT-001..014 (Core) and 015/016 (junction, subst, real canonicalizer) pass here. BHV-LAYOUT-017 (8.3) and 018 (loopback) skip on this host, so two named spellings have no behavioral evidence. See WR-04 under Warnings for a gap in the save-time check. |
| 3 | SC3 (CAT-04): tri-state verdicts; load never blocks or fails on Unknown; an action refuses on it; off-thread resolve with time limit and per-volume cache | VERIFIED | `BoundedCanonicalizer` (Task.Run plus `WaitAsync(limit, clock, ct)`, `_slowVolumes` mark), `LayoutChecker.RequireDisjointAsync` fails with `LayoutUnknown`; BHV-LAYOUT-009/010/011/012/014 pass on a FakeTimeProvider. |
| 4 | SC4 (CAT-05, D-01): a save writes only when the file is byte-identical to what the session loaded or wrote; an external edit between load and save is never overwritten | FAILED | The compare-then-write is not atomic across an awaited overlap check; see CR-01 above. The plain edit-between-load-and-save case works (BHV-CATALOG-022/039/040 pass), the edit-during-the-save case does not. |
| 5 | D-02 to D-07 and the rest of CAT-05: reload after refusal, per-session `.bak` before the first write, `.bak` failure refuses the write, temp-and-rename for both files, damaged entries block, malformed never written, symlink, read-only, held-open, external deletion | VERIFIED | BHV-CATALOG-040..053, 058 exist and pass. 058 proves D-01 runs before D-06. 053 crashes at every call index and asserts old-or-new catalog with the original beside any new one. BHV-CATALOG-049 (symlink) skips on this host for privilege; the Linux leg passed it per 03-02-SUMMARY (not re-run by me). Code order in `SaveCoreAsync` matches D-03 to D-07. Caveat WR-03 (D-03 once-per-session) is a warning, see below. |
| 6 | SC5 guard (CAT-06): `Global\SavegameBunker.<SID>` mutex, second TryAcquire returns null, `UnauthorizedAccessException` counts as running, guard survives GC, Dispose never calls ReleaseMutex | VERIFIED | `SingleInstanceGuard.cs` read in full; App.Tests SingleInstanceGuardTests (BHV-INSTANCE-001..005) pass (App.Tests filter: 7 passed, 2 skipped, 0 failed); marker round trip and clear covered by OpenCatalogMarkerTests (BHV-INSTANCE-006/007). |
| 7 | SC5 notice (CAT-06): the second copy shows "SavegameBunker is already running with the games list <path>" through the one exempt MessageBoxW file and exits with code 0 | PRESENT_BEHAVIOR_UNVERIFIED | `App.OnStartup` acquires the guard before any window, calls `StartupErrorBox.ShowWarning` and `Shutdown(0)`; `MessageBoxW` is declared only in `StartupErrorBox.cs`. No automated test starts a second WPF process. |
| 8 | SPEC.md and docs/DECISIONS.md state D-01..D-07, CAT-02, OD1, OD14, OD22 and OD25 as v2.0 behaviour | VERIFIED | grep finds each ID in both files; SPEC.md line 119 records the F3 limit. |
| 9 | Exit gate: "V2 progress: 151 of 357", ROADMAP and STATE record it, skip allowance no longer names Catalog | VERIFIED | ROADMAP.md line 107 holds the `| 151 | 357 |` row; orchestrator gate output matches; allowance file read above. |

**Score:** 6/9 truths verified (2 present, behavior-unverified; 1 failed)

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `Core/Catalog/CatalogSession.cs` | The one catalog writer | VERIFIED (with CR-01) | Exists, substantive, wired from V2Driver and App; writer order has the CR-01 defect. |
| `Core/Catalog/CatalogService.cs` | Open, path choice, backup root, marker | VERIFIED | `OpenAsync`, `ResolveCatalogPath`, `ResolveBackupRoot`, three marker members. |
| `Core/Catalog/CatalogFile.cs` | Parse, validate, serialize, seed, `MaxCatalogBytes` | VERIFIED | `verify.artifacts` passed 7/7 for plan 01, 4/4 for plan 02. |
| `Core/Layout/LayoutChecker.cs`, `BoundedCanonicalizer.cs`, `LayoutVerdict.cs` | Tri-state check, time limit, slow-volume mark | VERIFIED | Read in full. |
| `V2Driver.Catalog.cs` | Catalog slice, none pending | VERIFIED | 0 pending markers. |
| `App/Infrastructure/SingleInstanceGuard.cs` | Rooted per-user mutex guard | VERIFIED | Read in full. |
| `.planning/spikes/02-catalog-paths-and-mutex/README.md` | Spike verdict | VERIFIED | `## Verdict` present. |
| `docs/wiki/behaviors/layout-overlap.md`, `single-instance.md` | BHV pages | VERIFIED | Exist; BHV-CATALOG-039..059 each has one test and one wiki entry. |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| V2Driver.Catalog.cs | CatalogService | `Catalog.OpenAsync` | WIRED | `verify.key-links` plan 01: 5/5 |
| CatalogSession | IFileOperations | `ReplaceFileAsync` | WIRED | |
| CatalogSession | LayoutChecker | `CheckSomeAsync` | WIRED | |
| LayoutChecker | BoundedCanonicalizer | `CanonicalizeAsync` | WIRED | |
| EngineServices | CatalogService | `Catalog = ` | WIRED | |
| App.xaml.cs | SingleInstanceGuard | `TryAcquire` | WIRED | `verify.key-links` plan 02: 3/3 |
| App.xaml.cs | StartupErrorBox | `ShowWarning` | WIRED | |
| LayoutWindowsFixtureTests | LayoutChecker | `CreateEngine().Layout` | WIRED | |

### Data-Flow Trace (Level 4)

| Artifact | Data Variable | Source | Produces Real Data | Status |
|----------|---------------|--------|--------------------|--------|
| CatalogSession.Current | Data, Problems, Layout | `File.ReadAllBytesAsync` of the resolved path, `CatalogFile.Parse`, `LayoutChecker.CheckSomeAsync` | Yes | FLOWING |
| App second-copy text | `open` | `ReadOpenCatalogMarker` reading `open-catalog.txt` written by `RecordOpenCatalogAsync` | Yes | FLOWING |

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Catalog writer, load, fault and layout Core tests | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "...Core.Tests.Catalog\|...Core.Tests.Layout"` | Passed 38, Skipped 1 (symlink privilege), Failed 0 | PASS |
| App layout fixtures and guard tests | `dotnet test tests/SavegameBunker.App.Tests -c Release --filter "LayoutWindowsFixtureTests\|SingleInstanceGuardTests"` | Passed 7, Skipped 2 (8.3, loopback), Failed 0 | PASS |
| Full solution | Orchestrator run, `dotnet test SavegameBunker.sln` | 0 failed; Acceptance 206/209 skipped, App.Tests 129/8, Acceptance.V1 348/25, Core.Tests 568/10 | PASS (not re-run by me) |

### Probe Execution

Step 7c: no `probe-*.sh` is declared by either plan. SKIPPED.

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|-------------|-------------|--------|----------|
| CAT-01 | 03-01, 03-02 | Seed absent, report malformed, v1 path choice | SATISFIED | Truth 1 |
| CAT-02 | 03-01, 03-02 | Missing or unreachable folder reported, never seeded or substituted | SATISFIED | Truth 1, BHV-CATALOG-054/055 |
| CAT-03 | 03-01, 03-02 | Overlap refused on resolved paths at load, save and before actions | NEEDS HUMAN | Truth 2: 8.3 and loopback unexercised; WR-04 gap at save time |
| CAT-04 | 03-01, 03-02 | Tri-state, time limit, per-volume cache | SATISFIED | Truth 3 |
| CAT-05 | 03-01, 03-02 | Edits never overwrite an external edit; temp file; link resolved once | BLOCKED | Truth 4 (CR-01) |
| CAT-06 | 03-02 | Second copy told and exits; `Global\` mutex | NEEDS HUMAN | Truth 6 verified, Truth 7 unexercised |

All six IDs appear in the plan frontmatter (03-01: CAT-01..05, 03-02: CAT-01..06) and in REQUIREMENTS.md (lines 56-61, traceability lines 189-194, all currently marked Complete). No orphaned requirement. CAT-05 and parts of CAT-03 and CAT-06 are marked Complete in REQUIREMENTS.md ahead of this verification; that marking should be revisited after gap closure.

### Prohibitions

| Prohibition | Tier | Result |
|-------------|------|--------|
| No write when disk bytes differ from baseline; no merge, no re-apply (D-01, D-02) | test | Holds for load-to-save edits (BHV-CATALOG-039/040). Violated in the compare-to-replace window (CR-01). Counts toward the gap. |
| No folder creation or seeding into a missing folder; no write over malformed (CAT-02, D-07) | test | Holds (BHV-CATALOG-047/054). |
| Load never fails, blocks or drops a game on Unknown (CAT-04) | test | Holds (BHV-LAYOUT-009/014). |
| Acceptance never references App | test | Holds: ProjectReference count is 0. |
| No new guard, lint, gate script or analyzer fixture (tooling freeze) | judgment | NON-AUTHORITATIVE LLM verdict: holds. `git diff 5e62c40..HEAD -- scripts build` shows only `scripts/skip-allowance.json` (Catalog removed); no new file under `scripts/` or `build/`. `unverified-prohibition: human review recommended`. |
| No test assertion weakened to make a platform pass (plan 02) | judgment | NON-AUTHORITATIVE LLM verdict: no evidence of weakening; the two host skips use the `platform:` vocabulary. `unverified-prohibition: human review recommended`. |

### Anti-Patterns Found

None. No TBD, FIXME, XXX, TODO, HACK or PLACEHOLDER in the Catalog, Layout, SingleInstanceGuard or App startup files.

### Warnings (from 03-REVIEW.md, checked against the code)

These do not by themselves block the goal; the owner should triage them in 03-REVIEW-DISPOSITION.md (all currently `open`).

- **WR-03 (goal-relevant, needs an owner decision).** `_safetyCopyMade` is never reset (CatalogSession.cs lines 33-35, 162-174). Sequence confirmed in code: first save makes the `.bak`; the user then hand-edits the file (for example adds comments); the next app save is refused and reloaded (D-02); the repeated save rewrites the file without those comments; the `.bak` still holds the pre-session file. The mid-session hand edit's comments are lost. This is D-03 as written, so it is a spec limitation, not an implementation defect, but it contradicts the goal clause for that sequence. Either take a new safety copy when the bytes to be replaced differ from the session's last write, or record the limit in SPEC.md and DECISIONS.md.
- **WR-04 (CAT-03).** `FindOverlapAsync` checks only added or changed games. Adding a game adds a new archive folder `<root>/<id>` on the backup side; if that folder is a link into an unchanged game's save folder, the save succeeds and the overlap shows only at the next load or action. Confirmed in code (lines 418-424).
- **WR-01.** `SaveAsync` validates nothing but null. A caller can write an invalid or duplicate id, which the next load drops, after which D-06 refuses every save. `LayoutGamesOf` also skips invalid ids, so they bypass the save-time overlap check. No caller exists yet (Phase 7), so this is latent.
- **WR-02.** Cancellation after the replace throws out of `SaveAsync` (`SetLoadedAsync` receives the token) and leaves `_baseline` stale, so the next save reports `CatalogChangedExternally` for the app's own write; a cancelled `WriteThroughTempAsync` leaves its temp file.
- **WR-05 (necessity).** The static `_root` in `SingleInstanceGuard` duplicates what `App._guard` already provides. Owner may keep it; the GC test pins it.
- Info items IN-01 to IN-06 are not goal-affecting. IN-05 (unguarded `Path.GetFullPath` in `ResolveCatalogPath`, reached before the startup try/catch's normal route) and IN-04 (loopback aliases other than localhost, loopback addresses and the machine name fail open) are the two worth triage.

### Human Verification Required

1. **Second copy of the app (CAT-06).** Start the built app twice. Expected: the second copy shows a warning box (caption SavegameBunker) naming the first copy's games list and exits with code 0; the first keeps running; after the first closes, `open-catalog.txt` is gone and a new start works. Why human: no test starts a second WPF process.
2. **8.3 and loopback spellings (CAT-03).** Confirm BHV-LAYOUT-017 and BHV-LAYOUT-018 run and pass on a windows-latest CI run (they skip here). Why human: host capability; the loopback mapping is unexercised.

### Gaps Summary

One blocking gap: CR-01. The writer's single byte comparison is separated from the replace by an awaited, network-bound overlap check, and the safety copy is cut from the in-memory baseline rather than from verified disk bytes, so a hand edit saved in that window is overwritten and not recoverable. This contradicts the phase goal's first clause and the narrower "milliseconds" limit the owner accepted. Close it with a second compare immediately before the first mutation plus a test that blocks the canonicalizer while the file is edited.

Two items are present and wired but unexercised here: the second-copy notice and exit, and the 8.3 and loopback spellings. The remaining work (WR-01 to WR-05, IN-01 to IN-06) is warning or info level and can be triaged in the disposition file, with WR-03 and WR-04 the ones that touch the goal.

Deferred items: none. No later milestone phase covers the catalog writer's compare-to-replace window.

---

_Verified: 2026-12-10_
_Verifier: Claude (gsd-verifier)_
