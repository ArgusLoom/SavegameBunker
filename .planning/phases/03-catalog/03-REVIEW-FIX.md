---
phase: 03-catalog
fixed_at: 2026-12-11T00:00:00Z
review_path: C:/Dev/SavegameBunker/.planning/phases/03-catalog/03-REVIEW.md
iteration: 1
findings_in_scope: 12
fixed: 10
skipped: 2
status: partial
---

# Phase 3: Code Review Fix Report

**Fixed at:** 2026-12-11
**Source review:** `.planning/phases/03-catalog/03-REVIEW.md`
**Iteration:** 1

**Summary:**
- Findings in scope: 12 (fix_scope `all`; the owner dispositions below decided each one)
- Fixed: 10
- Skipped: 2 (WR-05 and IN-04, both by owner decision, not by failure)

Verification ran in the isolated worktree for the Windows build and tests, and in the main checkout for the
Linux leg (see Verification). Commits are on `dev/refactoring` (fast-forwarded from the temp branch; the
worktree, the temp branch and the recovery sentinel are removed).

## Fixed Issues

### CR-01: A hand edit made between the D-01 compare and the write is overwritten (blocker)

**Files modified:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs`, `tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs`, `SPEC.md`, `docs/wiki/behaviors/catalog-save.md`, `docs/wiki/index.md`, `docs/wiki/log.md`
**Commit:** 8942f0c
**Status:** fixed: requires human verification (logic change in the writer order)
**Applied fix:** The D-01 byte compare runs a second time right after `FindOverlapAsync` and before the first mutation. A mismatch or a failed read refuses and reloads exactly as D-01 does (shared `RefuseChangedAsync`). `CompareWithDiskAsync` now returns the bytes it read, and the `.bak` is written from those bytes, never from `_baseline`. New BHV-CATALOG-060: the test blocks the canonicalizer during the overlap check, edits the catalog meanwhile, releases it, and asserts `CatalogChangedExternally`, the external bytes on disk, no `.bak`, no temp. I ran it against the unfixed code first: it failed on the save succeeding. SPEC.md's F3 limit now names the second compare.

### WR-01: SaveAsync writes whatever the caller passes

**Files modified:** `src/SavegameBunker.Core/Catalog/CatalogFile.cs`, `CatalogSession.cs`, `src/SavegameBunker.Core/Outcomes/ErrorCode.cs`, `src/SavegameBunker.App/Properties/Strings.resx`, `Strings.Designer.cs`, `tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs`, wiki pages
**Commit:** c9e5ee3
**Applied fix:** `CatalogFile.FirstInvalidPosition` applies the loader's rules (valid id, non-blank display name and save folder, case-insensitive duplicate id). `SaveCoreAsync` refuses with the new `ErrorCode.CatalogInvalidEntry` (parameters `path`, `position`) after the D-01 and D-06 checks and before the read-only check, the overlap check and any write. No existing code fit, so `Error_CatalogInvalidEntry` is added to `Strings.resx` and the Designer. BHV-CATALOG-061 covers an uppercase id, a reserved name, an empty id, a duplicate id differing in case, a blank display name and a blank save folder, and checks the file, the `.bak` and the session stay untouched.

### WR-02: Cancellation after the file is written throws; a cancelled write leaves its temp

**Files modified:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs`, `tests/SavegameBunker.Core.Tests/Catalog/CatalogFaultTests.cs`, `CatalogWriterTests.cs`, wiki pages
**Commit:** cf5eaab
**Status:** fixed: requires human verification (cancellation semantics)
**Applied fix:** The post-replace `SetLoadedAsync` gets `CancellationToken.None`. `WriteThroughTempAsync` deletes the temp on `OperationCanceledException` and rethrows. The reviewer's third point (a cancelled `LoadCoreAsync` leaves a null baseline next to a non-fatal `Current`) is also fixed: `LoadCoreAsync` restores the previous baseline and resolved path on cancellation and rethrows. Tests, each failing on the unfixed code: BHV-CATALOG-062 (cancel via the fault seam right after the catalog's replace: saved, and the next save is not `CatalogChangedExternally`), BHV-CATALOG-063 (cancel after each counted call before the replace: old catalog, no `.tmp`), BHV-CATALOG-064 (cancelled reload keeps the baseline).

### WR-03: The safety copy is once per session (D-03 amended by the owner)

**Files modified:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs`, `tests/SavegameBunker.Core.Tests/Catalog/CatalogWriterTests.cs`, `SPEC.md`, `docs/DECISIONS.md`, wiki pages
**Commit:** 1d68184
**Status:** fixed: requires human verification (behaviour amendment)
**Applied fix:** The session tracks the bytes of its last successful load or write (`_adopted`). `SetLoadedAsync` takes `adoptsDisk`; a load that adopts bytes differing from `_adopted` clears `_safetyCopyMade`, so the first write after a hand edit writes a fresh `.bak` of it. Decisions I made inside the owner's wording, so the reviewer can confirm them:
- A reload that finds the bytes the session itself wrote does not reset the flag. Otherwise a plain Refresh would make the next write replace the pre-session `.bak` with the app's own output. BHV-CATALOG-066 pins this.
- A seeded template never resets it (D-04: nothing to keep), which also keeps the pre-session `.bak` when a file is deleted externally and re-seeded.
- The reset happens only after the load's last await, so a cancelled load changes nothing.
SPEC.md's safety-copy bullet and `docs/DECISIONS.md` (new row "v2.0 (amends D-03, 2026-12-11)") state the amendment and the reason (never lose a hand edit). BHV-CATALOG-065 (hand edit adopted by a reload gets its own `.bak`) and 066 are new; BHV-CATALOG-042's page text now points at the amendment. Not changed: the seeded template's comment still says "the first change SavegameBunker makes in a session"; editing the template text touches seed bytes and acceptance fixtures, so I left it.

### WR-04: A save does not re-check unchanged games against a newly added archive folder

**Files modified:** `src/SavegameBunker.Core/Catalog/CatalogSession.cs`, `tests/SavegameBunker.Core.Tests/Layout/LayoutCheckerTests.cs`, `docs/wiki/behaviors/layout-overlap.md`, wiki index and log
**Commit:** 73aab57
**Status:** fixed: requires human verification (logic change)
**Applied fix:** When a save adds or changes any game (or the backup root changes), `FindOverlapAsync` checks the whole set against the backup root and all archive folders. It refuses on an overlap of an added or changed game, or of any game that was not already overlapping at the last load, so an overlap the user already had and did not touch still does not block an unrelated save (BHV-LAYOUT-013 still passes). New BHV-LAYOUT-019: the added game's archive folder is a link into an unchanged game's save folder; the save is refused with the file untouched. It failed on the unfixed code. The test uses a symlink or a junction and skips with `platform:` where neither can be made. Known edge: a game that already overlapped at the last load and gains a second, different overlap through the same save is not refused again, because it is already reported.

### IN-01: WindowsIdentity is not disposed

**Files modified:** `src/SavegameBunker.App/Infrastructure/SingleInstanceGuard.cs`, `tests/SavegameBunker.App.Tests/SingleInstanceGuardTests.cs`
**Commit:** 82085ad
**Applied fix:** `using var identity = WindowsIdentity.GetCurrent();` in `MutexNameForCurrentUser` and in the test.

### IN-02: Fire-and-forget marker write can finish after the exit clear; non-timeout errors skip the guard dispose

**Files modified:** `src/SavegameBunker.App/App.xaml.cs`
**Commit:** c52f431
**Applied fix:** `OnStartup` keeps the record task in `_recordTask`. `OnExit` awaits it inside the existing 2 s bounded `Task.Run`, then clears the marker. A `TimeoutException` and any other exception are swallowed as best effort, and the guard is disposed in `finally`. No automated test: `App` is a WPF `Application` and no test starts one (the same gap the verification report lists for CAT-06); the build passes with `-warnaserror`.

### IN-03: The "every path went through GetFullPath" invariant is false for `\\?\` inputs

**Files modified:** `src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs`, `tests/SavegameBunker.App.Tests/LayoutWindowsFixtureTests.cs`, wiki pages
**Commit:** 126438e
**Applied fix:** The smaller correct change: `Canonicalize` returns null (Unknown, fail closed) for a `\\?\` or `\\.\` path with a `.` or `..` segment, and the `ToExtendedLength` comment states what is true. New BHV-LAYOUT-020 (the same path without the dot segment still resolves); it failed on the unfixed code.

### IN-05: ResolveCatalogPath calls Path.GetFullPath unguarded

**Files modified:** `src/SavegameBunker.Core/Catalog/CatalogService.cs`, `tests/SavegameBunker.Core.Tests/Catalog/CatalogLoadTests.cs`, wiki pages
**Commit:** c6678a3
**Applied fix:** `ArgumentException`, `NotSupportedException` and `PathTooLongException` are caught and the argument comes back as given. The session then reports the existing `CatalogUnreadable` through `LoadCoreAsync`'s own guard, so no new code was needed. BHV-CATALOG-067 passes `"bad\0path"` and asserts no throw and a fatal `CatalogUnreadable` load.

### IN-06: BHV-CATALOG-059 asserts wall-clock and process-wide allocation limits

**Files modified:** `tests/SavegameBunker.Core.Tests/Catalog/CatalogLoadTests.cs`, `docs/wiki/behaviors/catalog-load.md`, `docs/wiki/log.md`
**Commits:** 72664a2, d736912
**Applied fix:** The existing fault-injection seam only counts mutations; reads are plain `File` calls, so a read counter does not exist. The deterministic proof I used instead: the 1 GiB file is made unreadable (an exclusive `FileStream` on Windows, mode 000 elsewhere), so a load that read first would end as `CatalogUnreadable` and only the size check can give `CatalogMalformed`. No timer, no `GC` counter. I confirmed it discriminates by disabling the size check: the test failed. Where the user reads a file with no permission bits (root, so the Linux leg) it skips. The first run of the Linux leg rejected my skip text (`platform: file-permission` is not in the gate's vocabulary), so the second commit uses `platform: file-lock`, which the gate knows; the tooling freeze kept me from touching the gate.

## Skipped Issues

### WR-05: Generality without instantiation, a static root that App already provides (necessity)

**File:** `src/SavegameBunker.App/Infrastructure/SingleInstanceGuard.cs:17-20`
**Reason:** Skipped by owner decision. The static root is required by plan 03-02 Task 5 and covered by the GC test BHV-INSTANCE-003. No edit applied; the code and the test stay as they are.
**Original issue:** The private static `_root` duplicates what `App._guard` already keeps alive, and it is a single slot a second guard would overwrite.

### IN-04: Loopback detection knows only localhost, loopback addresses and the NetBIOS machine name

**File:** `src/SavegameBunker.App/Infrastructure/WindowsPathCanonicalizer.cs:112-117`
**Reason:** Skipped by owner decision as an accepted limitation. Resolving a DNS name or LAN address of this machine would add network access (DNS) to a save-path check that is otherwise local. No code changed. The limit is written into `docs/wiki/pitfalls/final-paths-on-windows.md` (new "Accepted limit" section) and logged. Commit 6db4ee1 holds that documentation only.
**Original issue:** A share on this machine reached under its DNS name or a LAN address can come back as a UNC final path that never compares equal to the drive path, so a real overlap can read as Disjoint.

## Verification

- `dotnet build SavegameBunker.sln -warnaserror`: 0 warnings, 0 errors (worktree and main checkout).
- `dotnet test SavegameBunker.sln` (Windows, run in the isolated worktree on the tip before the last skip-text commit): 0 failed. App.Tests 130 passed, 8 skipped. Acceptance 206 passed, 209 skipped. Acceptance.V1 348 passed, 25 skipped. Core.Tests 577 passed, 10 skipped. After the last commit I reran the CatalogLoad tests in the main checkout (6 passed) and rebuilt with `-warnaserror` (clean).
- Linux leg `pwsh -NoProfile -File scripts/test-linux-leg.ps1` (main checkout, after the fast-forward): exit 0. Acceptance 173 passed, 242 skipped. Core.Tests 579 passed, 8 skipped. Skip gate: 1002 results, 752 passed, 250 skipped, 0 failed.
- **V2 progress: 126 of 357 _V2 result(s) pass** (Linux leg; the Windows run of the Acceptance suite passes 206 with none failing, as before these fixes). No Acceptance code changed, so the count is unchanged by this work.
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- Where verification ran: the Windows build and tests ran in the isolated worktree; the Linux leg ran in the main checkout. The leg could not run from the worktree: `scripts/test-linux-leg.ps1` is LF in the main checkout but CRLF in a worktree checkout under `core.autocrlf=true`, and the CRLF copy breaks the embedded container script. I did not touch the script (tooling freeze).

## Notes for the orchestrator

- New tests (all discriminating, each run against the unfixed code first or with the guarded line disabled): BHV-CATALOG-060 to 067 and BHV-LAYOUT-019 and 020. BHV-CATALOG-059 was rewritten. New IDs are in the wiki pages, `docs/wiki/index.md` and `docs/wiki/log.md`.
- SPEC.md and `docs/DECISIONS.md` carry the D-03 amendment (WR-03) and the revised F3 limit (CR-01). The phase's own `03-CONTEXT.md` still says D-03 is "once per session"; I left that planning file alone.
- `.planning/state.json` was already modified before this run and is untouched. `03-REVIEW-DISPOSITION.md` was not edited.
- REVIEW-FIX.md is not committed, as instructed.

---

_Fixed: 2026-12-11_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
