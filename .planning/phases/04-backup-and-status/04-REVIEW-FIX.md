---
phase: 04-backup-and-status
fixed_at: 2026-12-11T00:00:00Z
review_path: C:/Dev/SavegameBunker/.planning/phases/04-backup-and-status/04-REVIEW.md
iteration: 1
findings_in_scope: 3
fixed: 3
skipped: 0
status: all_fixed
---

# Phase 4: Code Review Fix Report

**Fixed at:** 2026-12-11
**Source review:** `.planning/phases/04-backup-and-status/04-REVIEW.md` (deep review of the full phase 4 diff)
**Iteration:** 1

**Summary:**
- Findings in scope: 3 (WR-01, WR-02, and IN-02 in scope by owner request)
- Fixed: 3
- Skipped: 0

Scope note: `fix_scope` was `critical_warning`, so WR-01 and WR-02 were in scope. IN-02 (the verifier matches entries
case-insensitively, the extractor case-sensitively) was added **by owner request**, because Phase 5 restore builds
on the extractor. IN-01 and IN-03 to IN-09 were left alone as instructed and remain open in `04-REVIEW.md`.

This report replaces the one from the earlier round; that one stays in git history.

Each fix followed the project rule: a failing test first (seen red), then the fix, then green. Each commit
carries its test, its wiki update (behaviour page, `index.md` where a new id appeared, `log.md`), and a clean
`scripts/lint-wiki.ps1` run.

## Fixed Issues

### WR-01: One archive name near the date limits makes the whole game folder "unreadable"

**Files modified:** `src/SavegameBunker.Core/Domain/ArchiveInstant.cs`,
`tests/SavegameBunker.Core.Tests/Domain/ArchiveInstantTests.cs`,
`tests/SavegameBunker.Core.Tests/Backup/ArchiveStoreTests.cs`, `docs/wiki/behaviors/backup-listing.md`,
`docs/wiki/index.md`, `docs/wiki/log.md`
**Commit:** 79b5db9
**Behaviour id:** BHV-BACKUP-345 (new, `behaviors/backup-listing.md`)
**Applied fix:** `ArchiveInstant.FromLocalStamp` computes `stamp.Ticks - offset.Ticks` first. When that leaves
`0..DateTime.MaxValue.Ticks`, the stamp is read as UTC (offset zero) instead of calling the throwing
`DateTimeOffset` constructor. The first of the reviewer's two options was taken (make the instant total). The
broad `ArgumentException` catch in `ArchiveStore.List` was left as is (surgical scope).
**Tests:** `ArchiveInstantTests.A_stamp_whose_offset_would_leave_the_date_range_is_read_as_utc_instead_of_throwing`
(UTC+1 with the minimum stamp, UTC-5 with `9999-12-31 23:59:59`; both threw before the fix, so the review's
unrun UTC-west case is now covered) and
`ArchiveStoreTests.An_archive_name_at_the_edge_of_the_date_range_does_not_make_the_whole_folder_unreadable`
(a folder with `0001-01-01_000000.zip`, `9999-12-31_235959.zip` and a normal archive lists all three and stays
readable; red before the fix with `Readable == false`).
**Status:** fixed: requires human verification. The reviewer classed it as a logic defect, and the choice of UTC
as the fallback for an edge stamp is a judgement call (it only affects the ordering of such a name).

### WR-02: A manifest time before 1601 passes parse and verification, then throws from extraction

**Files modified:** `src/SavegameBunker.Core/Backup/ManifestJson.cs`,
`tests/SavegameBunker.Core.Tests/Backup/ManifestTests.cs`, `docs/wiki/behaviors/backup-engine.md`,
`docs/wiki/log.md`
**Commit:** c9a2761
**Behaviour id:** BHV-BACKUP-202 (existing entry extended, no new id)
**Applied fix:** `TryParseTime` also requires `utc >= 1601-01-01T00:00:00Z` (`FileTimeFloor`), as the review
suggested. It applies to `createdUtc` and `lastWriteUtc`, because both go through the one parser. The optional
second line of defence in `ExtractArchiveAsync` was not added.
**Tests:** three new refusal rows in the BHV-BACKUP-202 theory (`file time in year 1`,
`file time just before 1601`, `created time just before 1601`; red before the fix) and the fact
`A_file_time_at_the_first_instant_the_file_system_can_hold_is_accepted` (1601-01-01 still parses).

### IN-02: The verifier matches entries case-insensitively, the extractor case-sensitively (owner request)

**Files modified:** `src/SavegameBunker.Core/Backup/ArchiveVerifier.cs`,
`tests/SavegameBunker.Core.Tests/Backup/ArchiveVerifierTests.cs`, `docs/wiki/behaviors/backup-engine.md`,
`docs/wiki/log.md`
**Commit:** 3073499
**Behaviour id:** BHV-BACKUP-269 (existing entry extended, no new id)
**Applied fix:** In `CheckMembership`, each payload entry is looked up under `WindowsPathComparer` as before, and
must now also equal the manifest path ordinally after `\` to `/` normalisation, the same rule
`ExtractArchiveAsync` uses to find a planned entry. The case-insensitive set is kept for the duplicate check and
for membership. A backslash-spelled entry still verifies, because the extractor normalises it the same way.
**Test:** new shape `entry-spelled-in-another-case` in the BHV-BACKUP-269 theory (entry `A.dat`, manifest
`a.dat`; verified before the fix, now `ArchiveCorrupt`).

## Skipped Issues

None.

## Verification

Gates ran in the **isolated worktree** (`.claude/worktrees/rf-04-930-*`, branch `gsd-reviewfix/04-*`), which is
removed after the fast-forward, so the numbers are reproducible from the main checkout on the same commits.

- `dotnet test tests/SavegameBunker.Core.Tests`: 945 passed, 14 skipped, 0 failed (959 total).
- `dotnet test tests/SavegameBunker.Acceptance`: 369 passed, 54 skipped, 0 failed (423 total). No file of that
  project was touched; it was run because it drives the backup and status engine end to end.
- `pwsh -NoProfile -File scripts/lint-wiki.ps1`: 0 errors, 0 warnings, before each of the three commits.
- The WPF App and V1 suites were not run (no App or legacy file changed; they need the Windows leg of CI).

Nothing was pushed. This file is not committed; the orchestrator handles that.

---

_Fixed: 2026-12-11_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
