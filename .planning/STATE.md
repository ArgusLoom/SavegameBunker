---
gsd_state_version: "1.0"
milestone: v2.0
milestone_name: Architecture rebuild
current_phase: 2
current_phase_name: Skeleton and contracts
status: planning
stopped_at: Phase 01 complete, Phase 2 ready to discuss and plan
last_updated: "2026-12-09T11:29:53.876Z"
last_activity: 2026-12-09
last_activity_desc: Phase 01 complete, transitioned to Phase 2
state_head: bba200428527b7319b79f5f679aedbff6fdf0048
progress:
  total_phases: 9
  completed_phases: 1
  total_plans: 24
  completed_plans: 24
  percent: 11
---

# Project State

## Project Reference

See: `.planning/PROJECT.md`

**Core value:** A user can put a game's save data somewhere safe and get it back again, from one window, and can see at a glance whether either action is worth doing right now.
**Current focus:** Phase 2 — Skeleton and contracts (PROJECT.md updated 2026-12-09 after Phase 1)

## Current Position

Phase: 2 — Skeleton and contracts
Plan: 0 of 0 (not planned yet)
Status: Ready to discuss and plan — next: /gsd-discuss-phase 2
Last activity: 2026-12-09 — Phase 01 complete, transitioned to Phase 2

Progress: [█░░░░░░░░░] 11%

## Decisions Made

Full decision history consolidated into `.planning/PROJECT.md`'s Key Decisions table. v2.0's owner
decisions OD1–OD25 live in `.planning/MILESTONE-CONTEXT.md` §6.

v1.0.1 entries (archived with the milestone):
- [Phase 01]: Baseline suite total (629) derived arithmetically from the first full-suite run (630) minus this plan's own first added fact, matching ROADMAP.md's quoted figure exactly
- [Phase 01]: Branch refactor/v1.1-phase-1 created from main at the baseline commit; all phase commits land there, main is never pushed directly
- [Phase 01]: REF-04's rename cap is pinned at the code's real boundary — the ladder tries the bare name plus -1…-100, so 101 occupied names fail and 100 still succeed as -100.zip; only the failure message changed
- [Phase 01]: StatusSweepCoordinator extracted; REF-04b surfaced per-row on the Game cell (D-P04-01)
- [Phase 01]: REF-02's ~700-line ceiling accepted as measured (1,556 total / 761 code-only) — owner decision, no further split

v2.0 Phase 1 (Knowledge capture) entries; the main ones are also in PROJECT.md Key Decisions:
- [Phase 01]: Plan 01-01: .gitattributes/.gitignore lines appended LF so CRLF-sensitive grep criteria match; git normalises on commit
- [Phase 01]: Plan 01-01: inventory-v1-tests.ps1 -Format Markdown requires -TrxFile (rows carry recorded results)
- [Phase 01]: Plan 01-22: skip gate <f> failed counts findings (failed results, bad skip reasons, zero-result case); a nonexistent lint -TestsPath skips the trait checks
- [Phase 01]: Plan 01-02: ContractCompletenessTests keeps its rule in a pure FindProblems function tested with internal sample types, and requires the single subclass to be named <Contract>_V1
- [Phase 01]: Plan 01-02: V1MessageMap wraps patterns as anchored invariant-culture regexes with no IgnoreCase; zero or several matching rules throw UnmappedV1MessageException
- [Phase 01]: Plan 01-03: probes run the real operation in a scratch folder and the deny-acl and junction probes call the generators themselves; path-taking generators refuse anything outside <temp>/sbk-*
- [Phase 01]: 01-04: lint-wiki does not pin the log.md op set (heading shape and date only); pending class sections warn once per class; citations checked via one git ls-tree of v1.0.2
- [Phase 01]: check-test-skips: a decision: skip is legal only on a class ending _V1; an unresolvable class counts as other
- [Phase 01]: 01-06: wiki log op set gains 'create' (documented in about.md); body citations of v1 code use full repository paths
- [Phase 01]: 01-07: fixture corpus generated once against v1.0.2 code; catalogs UTF-8 no BOM, LF; ancestor check is a verify-time git command, not a unit test
- [Phase 01]: 01-23: diagnostics step uses if !cancelled() so runner capabilities print even when tests fail; skip gate keeps success()
- [Phase 01]: 01-08: index.md gets a top level section for about.md; failed-resolution tests assert PathFailureKind and assert Subject only where v1 asserted message content; PathCompare.Normalize observed through ToTemplate, IPathsDriver unchanged
- [Phase 01]: BackupOutcome gets an optional Subject (the folder or game a failure names) so ported failure assertions keep their strength without reading prose
- [Phase 01]: Archive kind is asserted through NameKind, not the -partial file-name suffix, because v2 may carry the kind in a manifest (OD12)
- [Phase 01]: The two OD1 failure texts (save folder is also the backup folder) have no BackupRules row; WriteFailed excludes them so plan 01-13 adds rows without ambiguity
- [Phase 01]: 01-11: IScanDriver records unchanged; display-name order tests (BHV-SCAN-003, 012) use ids that sort opposite to display names
- [Phase 01]: 01-12: UI prose blocks record v1 code where it differs from SPEC (Restore stays enabled with an unset backup folder) and record that v1 shows no message after the PCGamingWiki button
- [Phase 01]: 01-12: BHV-UI IDs run 001-036 main window, 037-057 dialogs; plan 01-16 appends from 058
- [Phase 01]: 01-15: Compare returns ComparisonResult (verdict, newest archive time, elapsed) because the ported assertions read NewestTakenAt and Elapsed; StatusOutcome carries LastModified
- [Phase 01]: 01-15: oversized limits, bulk target selections and bulk closing outcomes are pure IStatusDriver members; the bulk outcome shape is read by matching v1 prose through V1MessageMap and fails on unknown text
- [Phase 01]: 01-15: SaveStatus.Error text is not carried through the driver; the PathError kind is the contract
- [Phase 01]: 01-09: ICatalogDriver gains DefaultCatalogPath, FatalMessage, Message, MissingId and NullEntry so ported catalog assertions are not weakened; CatalogProblem.Subject is the label the message leads with
- [Phase 01]: 01-09: Shipped_games_json test listed as impl-detail; the Unreadable fatal kind is pinned with an exclusive FileHold (BHV-CATALOG-036)
- [Phase 01]: 01-13: OD1 overlap tests assert the refusal only (Failed, LayoutOverlap, no archive, byte-identical files); status/size of an overlapping game is not asserted, wording belongs to APP-07
- [Phase 01]: 01-13: V1Driver maps no pruned-subfolders or oversized-archive warning; every test that would meet them is skipped on V1 or lives in RestoreServiceTests
- [Phase 01]: 01-14: archive limits asserted end to end through crafted zips; RestoreOutcome gains Subject/Detail; OD17 restore tests (junction, unreadable subfolder) skip on V1
- [Phase 01]: Plan 01-16: engine-pinning view-model tests are listed as impl-detail naming the gap (BackupService.DeleteArchive for 01-20), not omitted, so every class can read ingested
- [Phase 01]: 01-17: wave-5 pages stay unindexed until 01-18 merges their returns; strict lint cannot reach 0 errors in 01-17 alone
- [Phase 01]: 01-24: claims no v1 test pins (empty folders lost across a restore, walk root entered when it is a link) are worded as code readings; source pages say they were written from research notes and name no URL when none is recorded
- [Phase 01]: 01-18: inventory rows name the engine page first and keep BHV-UI prose links; UIA-047 needs a v2 diagnostic hook and is blocked, not passed, without one
- [Phase 01]: Eight case pages for user-visible or long-diagnosis defects; 13 of 61 fix commits listed as too small with a reason
- [Phase 01]: Two extra pitfalls (overlapping backup and save folders, verification must be independent) for classes with several fixes
- [Phase 01]: Commit 030053d subject claims duplicate zip entry names are tolerated but the diff and v1.0.2 line 689 show otherwise; page records it as inference
- [Phase 01]: 01-20: a game id absent from the catalog is not tested; the neutral outcomes have no code for it (Phase 2 to decide)
- [Phase 01]: 01-20: the three OD1 backup failure texts stay unmapped and fail closed; V1Driver message rules are reviewed in concepts/v1-driver-mapping.md

## Pending Todos

None. Open ideas and accepted limitations are tracked in `.planning/WISHLIST.md`.

## Accumulated Context

### Roadmap Evolution

- 2026-12-08 — Milestone v2.0 roadmap created: nine phases (1–9) fixed by the owner
  (`.planning/MILESTONE-CONTEXT.md` §4), all 85 requirements mapped, none orphaned. One placement
  adjustment: RST-08 (interrupted-restore prompt) sits in Phase 7 with the other UI, while Phase 5
  fixes what the prompt shows; see ROADMAP.md "Placement notes". Phase directories are `01-…` to
  `09-…`; v1.0.1's `01-…`/`02-…` are archived under `.planning/milestones/v1.0.1-phases/`.
- 2026-11-18 — Phase 2 backlog revised after a code check: item 0 added (save subfolders
  pruned when the save folder sits inside the backup root), causes of items 1–3 corrected,
  items 8, 10, 12, 13, 17, 18 and the empty-state part of 20 dropped with reasons.
- 2026-11-18 — Phase 2 added: Audit follow-ups (startup prompt arming race, first-run
  concurrent bulk backup, two load-flaky tests) from the 2026-11-18 audit scan.
- 2026-11-17 — Milestone v1.0.1 (post-release hardening) started. Phase 1 added: Bugfixing &
  Refactoring — remaining R2 audit defects (rename-cap message, Scan skip-surfacing, service
  never-throw contract) + incremental behavior-locked MainViewModel split (Plans 01→05:
  baseline test pin → pure helpers → bulk-backup coordinator → status-sweep coordinator →
  row-actions service → rest form). Deferred to Future: opt-in games-library update,
  Authenticode signing.

### Open design points for phase plans (v2.0)

Settled inside the named phase's plan or discussion, not before:

- `.planning/config.json` has `parallelization: 4` and `use_worktrees: true` (2026-12-08), so
  Phase 1 can port tests file by file in parallel worktrees.
- Phase 3 plan: whether the Windows leg of `Acceptance` references App for the real
  `IPathCanonicalizer`.
- Phase 4 plan: time tolerance for v2 manifests on exFAT/FAT32 (status hint only; skip decisions
  use full content equality).
- Phase 5 plan: full versus cheap verification of the safety archive at recovery (research
  recommends full).
- Phase 6: the status word, "backed up" versus "protected" (research recommends "backed up").

## Blockers

**Not pursued in v1 (owner, 2026-12-07):** two suspected defects found while planning v2.0 (an
unreadable subfolder can make a save folder look empty, so restore skips the safety backup; a
save folder that is itself a junction is replaced by a real folder on restore). Neither is
reproduced or fixed in v1; v2.0 closes both by design (`.planning/MILESTONE-CONTEXT.md` C2, D5,
OD17).

**Concern (non-blocking, 2026-12-09):** the v1 test
`MainViewModelBusyTests.Two_overlapping_row_backups_keep_the_window_gated_until_the_last_one_finishes`
is intermittent: it failed 1 of 5 local Release runs of the full solution with "Timed out waiting for
the expected view model state" (`TestWait.WaitForAsync`, 3 s default). `tests/SavegameBunker.Tests`
stays byte-identical to `v1.0.2` until Phase 2 deletes it (ARCH-01), so it is not changed; its
behaviour is held by BHV-UI-002. A red CI run with only this failure is a re-run, not a regression.

None open. [Phase 02, Item 11] (restore picker delete confirmation hidden behind the modal
`RestorePickerWindow`) was fixed by `02-16-PLAN.md` (picker-owned `ContentDialogHost` +
`DialogService`) and confirmed with a real mouse click in UAT test 8 (2026-11-24).

## Session

**Last Date:** 2026-12-09
**Stopped At:** Phase 01 complete (verified, validated, secured; 24 of 24 review findings fixed); Phase 2 ready to discuss and plan
**Resume File:** None

## Operator Next Steps

- Phase 1 is complete. Run `/gsd-discuss-phase 2` (or `/gsd-plan-phase 2`) for Skeleton and
  contracts.
- Phase 6 (Design) can start any time after Phase 1, in parallel with Phases 2–5.

## Performance Metrics

v2.0: no plans executed yet. v1.0.1 (archived):

| Plan | Duration | Tasks | Files |
|------|----------|-------|-------|
| Phase 01 P01 | 25min | 2 tasks | 1 files |
| Phase 01 P02 | 40min | 2 tasks | 4 files |
| Phase 01 P03 | 25min | 3 tasks | 6 files |
| Phase 01 P04 | 45min | 3 tasks | 9 files |
| Phase 01 P01 | 7 min | 2 tasks | 14 files |
| Phase 01 P22 | 11 min | 2 tasks | 20 files |
| Phase 01 P02 | 15 min | 3 tasks | 19 files |
| Phase 01 P03 | 9 min | 3 tasks | 12 files |
| Phase 01 P04 | 40 min | 3 tasks | 108 files |
| Phase 01 P05 | 15 min | 2 tasks | 26 files |
| Phase 01 P06 | 20 min | 2 tasks | 12 files |
| Phase 01 P07 | 17 min | 2 tasks | 33 files |
| Phase 01 P23 | 6 min | 2 tasks | 2 files |
| Phase 01 P08 | 9 min | 3 tasks | 8 files |
| Phase 01 P10 | 11 min | 2 tasks | 8 files |
| Phase 01 P11 | 7 min | 2 tasks | 5 files |
| Phase 01 P12 | not captured | 2 tasks | 4 files |
| Phase 01 P15 | 35 min | 2 tasks | 8 files |
| Phase 01 P09 | 6 min | 2 tasks | 7 files |
| Phase 01 P13 | 6 min | 2 tasks | 7 files |
| Phase 01 P14 | 20min | 3 tasks | 8 files |
| Phase 01 P16 | not captured | 3 tasks | 8 files |
| Phase 01 P17 | 12 min | 1 tasks | 6 files |
| Phase 01 P24 | 12 min | 2 tasks | 13 files |
| Phase 01 P18 | 40min | 3 tasks | 12 files |
| Phase 01 P19 | 30min | 2 tasks | 18 files |
| Phase 01 P20 | not captured | 2 tasks | 7 files |
