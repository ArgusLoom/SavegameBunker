---
phase: 04-backup-and-status
plan: 10
subsystem: phase-exit-docs
tags: [phase-exit, spec, decisions, wiki, owner-assumptions, bak-01, bak-04, bak-06, bak-08, bak-09, bak-10]
status: complete

requires:
  - phase: 04-backup-and-status
    provides: "the whole Phase 4 engine (04-01 to 04-09): manifest, walker, store, writer and verifier, create path, reuse, status, scan, relocator"
provides:
  - Phase 4 exit measured on Windows and Linux and recorded in STATE.md and the ROADMAP progress-metric table
  - SPEC.md sections 2 and 3 and the known-limits verification bullet describing the v2 behaviour, reasoning inline
  - docs/DECISIONS.md v2.0 rows for OD8, OD12, OD15, OD18, OD24 and the planner defaults A1, A2, A8, D-R1
  - one list of owner assumptions to confirm (STATE.md) and the Phase 5 note about StoredArchive
affects: [phase-05 restore (the only slice still pending), phase-06, phase-07, owner review]

actuals:
  tokens: 7600
  tasks: 2
  commits: 3
plan_head_before: b58e72f7f4cfd18deafa6e9780a54128ede3cb20
plan_head_after: 7fcbe4eb72e780a228cb32bd5befd0bd02b88262

tech-stack:
  added: []
  patterns: []

key-files:
  created: []
  modified:
    - SPEC.md
    - docs/DECISIONS.md
    - docs/wiki/concepts/archive-layout.md
    - docs/wiki/invariants/partial-archive-is-named.md
    - docs/wiki/invariants/no-silent-failure.md
    - docs/wiki/pitfalls/verification-must-be-independent.md
    - docs/wiki/log.md
    - .planning/STATE.md
    - .planning/ROADMAP.md
    - tests/SavegameBunker.Acceptance/Contracts/ScanContract.cs
    - tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs

key-decisions:
  - "The exit figure 306 of 357 is the one the Windows gate printed; the Linux leg prints 271 of 357 because its symlink, junction, ACL and file-lock rows skip there. Neither number was edited."
  - "SPEC says v2 restore-side verification is specified with restore in Phase 5; until then it keeps the name-and-length check, so the known-limits sentence stays honest."

requirements-completed: [BAK-01, BAK-04, BAK-06, BAK-08, BAK-09, BAK-10]

duration: about 40 min including two full exit chains
completed: 2026-12-11
---

# Phase 4 Plan 10: Phase 4 exit, SPEC and DECISIONS Summary

**Phase 4 exits with Backup, Status and Scan passing on V2 (306 of 357 on the Windows gate, 0 failed), the public SPEC and the decision log describe what was built, and the owner has one list of 13 planner defaults to confirm.**

## Exit figures

| Check | Result |
|-------|--------|
| `dotnet build SavegameBunker.sln -c Release` | 0 warnings, 0 errors |
| Core tests (Windows) | 909 passed, 14 skipped, 0 failed |
| App tests | 130 passed, 8 skipped, 0 failed |
| V1 suite | 348 passed, 25 skipped, 0 failed (unchanged) |
| `_V2` acceptance run, Windows | 307 passed, 51 skipped, 0 failed |
| Skip gate (`TestResults/04-10-gate.txt`) | `V2 progress: 306 of 357 _V2 result(s) pass.` The 51 skips are 48 Restore (pending, allowed) and 3 platform skips |
| Linux leg (`scripts/test-linux-leg.ps1`) | Core 892 passed, 31 skipped, 0 failed; acceptance 318 passed, 97 skipped, 0 failed; gate exit 0; `V2 progress: 271 of 357` (the symlink, junction, ACL and file-lock rows skip on Linux) |
| `scripts/skip-allowance.json` | `{ "pendingAllowedSlices": ["Restore"] }` |
| `lint-wiki` | 0 errors, 0 warnings |

The orchestrator's advisory expected 306 of 357 and the gate printed exactly that, so no figure needed an explanation beyond the platform skips above.

## Accomplishments

- **Exit measured (Task 1, 0ea4e3f).** STATE.md carries the position (Phase 4 executed, ready for verification and then Phase 5), the 306 of 357 line with the platform-skip explanation, the settled time-tolerance open point (A1), the owner-assumption list and the Phase 5 note. The ROADMAP progress-metric table has the Phase 4 row `| 2026-12-11 | 306 | 357 | Phase 4 exit ... |`.
- **SPEC and DECISIONS (Task 2, 7fcbe4e).** SPEC section 2 gains the v2 status paragraph (manifest compare, exact time, never opens a file, "not fully checked", session proof). Section 3 gains the v2 block: manifest at a reserved path, staging with flush and rename without overwrite, SHA-256 verification against the manifest, "Already backed up" with "Back up anyway", online-only files hashed, no `-pre-restore` names, `-partial` and access denied never empty, the relocator. The stale known-limits sentence ("never a checksum") is rewritten: v2 archives verify by SHA-256, legacy archives still by names and lengths, restore-side is specified with restore in Phase 5, and what stays uncovered is kept. DECISIONS has seven v2.0 rows.
- **Wiki.** `archive-layout` links `archive-manifest`; the two invariants list the v2 behaviour IDs that prove them (BHV-BACKUP-262, 263, 268, 271, 281, 286, 287, 292, 294, 295, 296, 306) with a v2 paragraph; `verification-must-be-independent` has the v2 verifier checklist line; `log.md` has the `phase 4 exit` entry.

## Owner assumptions and decisions to confirm (all pending owner confirmation)

All are reversible and recorded in STATE.md under "Owner assumptions to confirm (Phase 4)". A5 and A9 were absorbed into plans 04-03 and 04-02; A10 is the exit figure.

1. **A1, exact time** (pending owner confirmation): manifest times compare exactly; alternative is a tolerance for exFAT/FAT32.
2. **A2, compression** (pending owner confirmation): stays Optimal, measured on synthetic data; Fastest met the rule only on incompressible data.
3. **A3, cloud HResult set** (pending owner confirmation): only 0x8007016A is CloudUnavailable; the manual offline-OneDrive check in 04-VALIDATION.md has not run.
4. **A4, Zip64** (pending owner confirmation): 65,536 entries write and verify (Windows 51 s, Linux about 16 s).
5. **A6, local zone for legacy stamps** (pending owner confirmation): ambiguous stamp takes the earlier instant, a gap stamp moves forward one hour.
6. **A7, scan and unreadable folders** (pending owner confirmation): a folder whose files are all unreadable is not offered.
7. **A8, not fully checked needs a backup** (pending owner confirmation): a bulk run never skips such a game.
8. **A11, empty folders in Diff** (pending owner confirmation): one on one side only is Added or Removed.
9. **D-P1, progress** (pending owner confirmation): byte step per phase plus a phase-end report in `ProgressThrottle`.
10. **D-R1, reuse candidate** (pending owner confirmation): only the newest archive, and only a complete v2 one.
11. **BAK-07 reading** (pending owner confirmation): "Back up anyway" skips only the reuse decision and still verifies.
12. **Relocator root check** (pending owner confirmation): roots compared as absolute paths, not through links; Phase 7 can pre-check on resolved paths.
13. **Sweep on the reuse path** (pending owner confirmation): the stale `*.zip.tmp` sweep runs before the reuse decision.

## Deviations from Plan

**1. [Rule 1 - Bug, closed inline by the orchestrator] Two acceptance rows failed on the Linux leg**
- **Found during:** Task 1, first run of `scripts/test-linux-leg.ps1`.
- **Issue:** `ScanContract_V2.A_table_entry_whose_resolved_path_matches_a_catalog_entrys_resolved_path_is_already_known` (BHV-SCAN-015) builds its catalog path with backslashes, which on Linux are a filename character, so the path never matched; `RobustnessContract_V2.Deleting_an_archive_another_program_holds_open_fails_and_keeps_the_file` (BHV-ROBUST-013) asserts that a held file cannot be deleted, which is false on Linux, where `Capabilities.FileLock` still reported the capability as present. Both rows had been pending before the Backup and Scan slices went live, so Phase 3 never ran them on Linux.
- **Fix:** Test guards only, no product code, in the orchestrator's commit 77f31f0 "test(04-10): skip two Windows-only acceptance rows on Linux": BHV-SCAN-015 skips through `Capabilities.WindowsPaths()` and BHV-ROBUST-013 through `Capabilities.WindowsOnly("file-lock", ...)`, because the skip gate accepts only its known capability vocabulary. This plan's "no code changes" prohibition was honoured by halting first; the orchestrator closed the gap, and the exit chain was then re-run in full.
- **Files modified:** `tests/SavegameBunker.Acceptance/Contracts/ScanContract.cs`, `tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs`.
- **Verification:** the full exit chain above, including the Linux leg, on the re-run.
- **Commit:** 77f31f0 (by the orchestrator, counted in `commits: 3`).

**Total deviations:** 1 (a test guard, closed by the orchestrator). **Impact:** none on the figure; the Windows run is unchanged and both rows still run on Windows.

## Known Stubs

None added. No source file was created or changed by this plan.

## Threat Flags

None. Documentation and verification only. T-04-32 held: the figure was read from the gate output file and never edited. T-04-33 held: no user path or machine detail was written into SPEC, DECISIONS or the wiki. T-04-SC: no package was installed.

## Issues Encountered

None beyond the Linux gap above. The Linux leg takes about 3 minutes, so the exit chain was run in the background and polled.

## Next Phase Readiness

Phase 4 is ready for verification (`/gsd-verify-work 4`) and then Phase 5 (Restore, 48 pending `_V2` rows). Phase 5 must make `RestoreRequest` accept a `StoredArchive` (or its path), because a renamed `.zip` has no `ArchiveName` (RESEARCH F4). Phase 5 also specifies restore-side verification, which the SPEC known-limits bullet now points at.

## Self-Check: PASSED

- Files modified exist: SPEC.md, docs/DECISIONS.md, the four wiki pages and log.md, STATE.md and ROADMAP.md (all present in the working tree and in commits 0ea4e3f and 7fcbe4e).
- Commits 77f31f0, 0ea4e3f and 7fcbe4e are ancestors of HEAD.
- Task 2 checks: no `never a checksum` in SPEC.md; `manifest.json` and `Already backed up` present; OD8, OD12, OD15, OD18 and OD24 present in DECISIONS.md; `lint-wiki` 0 errors.
- Task 1 checks: `| 306 | 357 |` in ROADMAP.md and `306 of 357` in STATE.md; the gate file prints `V2 progress: 306 of 357`.
