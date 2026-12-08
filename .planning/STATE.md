---
gsd_state_version: "1.0"
milestone: v2.0
milestone_name: Architecture rebuild
current_phase: 1
current_phase_name: Knowledge capture
status: planning
stopped_at: v2.0 roadmap created — ready to discuss Phase 1
last_updated: "2026-12-08T03:43:09.904Z"
last_activity: 2026-12-08
last_activity_desc: Roadmap created for milestone v2.0 (9 phases, 85/85 requirements mapped)
state_head: 2f05f20cf6ffb0993979cf17b264c5db98e904a8
progress:
  total_phases: 9
  completed_phases: 0
  total_plans: 24
  completed_plans: 0
---

# Project State

## Project Reference

See: `.planning/PROJECT.md`

**Core value:** A user can put a game's save data somewhere safe and get it back again, from one window, and can see at a glance whether either action is worth doing right now.
**Current focus:** Phase 1 — Knowledge capture

## Current Position

Phase: 1 (Knowledge capture) — READY TO EXECUTE
Plan: — (Phase 1 not yet planned)
Status: Roadmap created, ready to discuss Phase 1
Last activity: 2026-12-08 — Roadmap created for milestone v2.0 (9 phases, 85/85 requirements mapped)

Progress: [░░░░░░░░░░] 0%

## Decisions Made

Full decision history consolidated into `.planning/PROJECT.md`'s Key Decisions table. v2.0's owner
decisions OD1–OD25 live in `.planning/MILESTONE-CONTEXT.md` §6.

v1.0.1 entries (archived with the milestone):
- [Phase 01]: Baseline suite total (629) derived arithmetically from the first full-suite run (630) minus this plan's own first added fact, matching ROADMAP.md's quoted figure exactly
- [Phase 01]: Branch refactor/v1.1-phase-1 created from main at the baseline commit; all phase commits land there, main is never pushed directly
- [Phase 01]: REF-04's rename cap is pinned at the code's real boundary — the ladder tries the bare name plus -1…-100, so 101 occupied names fail and 100 still succeed as -100.zip; only the failure message changed
- [Phase 01]: StatusSweepCoordinator extracted; REF-04b surfaced per-row on the Game cell (D-P04-01)
- [Phase 01]: REF-02's ~700-line ceiling accepted as measured (1,556 total / 761 code-only) — owner decision, no further split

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

None open. [Phase 02, Item 11] (restore picker delete confirmation hidden behind the modal
`RestorePickerWindow`) was fixed by `02-16-PLAN.md` (picker-owned `ContentDialogHost` +
`DialogService`) and confirmed with a real mouse click in UAT test 8 (2026-11-24).

## Session

**Last Date:** 2026-12-07T23:30:00.000Z
**Stopped At:** v2.0 roadmap created — ready to discuss Phase 1
**Resume File:** None

## Operator Next Steps

- Roadmap and traceability are in place. Run `/gsd-discuss-phase 1` (or `/gsd-plan-phase 1`) for
  Knowledge capture.
- Phase 6 (Design) can start any time after Phase 1, in parallel with Phases 2–5.

## Performance Metrics

v2.0: no plans executed yet. v1.0.1 (archived):

| Plan | Duration | Tasks | Files |
|------|----------|-------|-------|
| Phase 01 P01 | 25min | 2 tasks | 1 files |
| Phase 01 P02 | 40min | 2 tasks | 4 files |
| Phase 01 P03 | 25min | 3 tasks | 6 files |
| Phase 01 P04 | 45min | 3 tasks | 9 files |
