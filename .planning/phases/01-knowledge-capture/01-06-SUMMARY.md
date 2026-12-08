---
phase: 01-knowledge-capture
plan: 06
subsystem: documentation
tags: [wiki, invariants, schema, know-01]

requires:
  - phase: 01-knowledge-capture
    provides: "wiki skeleton (01-22), lint-wiki.ps1 (01-04) and the returns convention (CONVENTIONS section 7)"
provides:
  - "nine docs/wiki/invariants pages, one per safety promise of SPEC.md and docs/DECISIONS.md"
  - "docs/wiki/about.md: origin of the wiki and every WIKI-SCHEMA rule and Keystone adaptation"
  - "CLAUDE.md '## The Wiki' section"
affects: [01-08, 01-10, 01-13, 01-14, 01-17, 01-18, 01-21]

actuals:
  tokens: 16300
  tasks: 2
  commits: 2
plan_head_before: 118b31a60dcbaf60e890d859ffc6330f255f07de
plan_head_after: ff441ffd97216c07f9b4f2e3068b09df808adfb7

tech-stack:
  added: []
  patterns:
    - "Invariant page: Promise, Why (relative links to SPEC and DECISIONS), Failure modes it guards against, v1 behaviour with full-path @v1.0.2 line citations, v2 change naming the OD IDs"

key-files:
  created:
    - docs/wiki/about.md
    - docs/wiki/invariants/restore-ordering.md
    - docs/wiki/invariants/save-folder-never-half-written.md
    - docs/wiki/invariants/partial-archive-is-named.md
    - docs/wiki/invariants/links-are-never-followed.md
    - docs/wiki/invariants/absent-versus-malformed-catalog.md
    - docs/wiki/invariants/destination-is-the-users-choice.md
    - docs/wiki/invariants/no-silent-failure.md
    - docs/wiki/invariants/untrusted-archive-limits.md
    - docs/wiki/invariants/no-registry.md
    - .planning/phases/01-knowledge-capture/returns/01-06-returns.md
  modified:
    - CLAUDE.md

key-decisions:
  - "The wiki log op set gains `create`, documented as an adaptation in about.md: returns of 01-03, 01-04 and 01-06 already use it and the lint does not pin the set"
  - "Body citations of v1 code use the full repository path; a bare file name with @v1.0.2 is flagged by the lint as a missing file"
  - "destination-is-the-users-choice is applies_to v1 as the plan says; its v2 section states that the volume rule survives OD1"

requirements-completed: [KNOW-01]

duration: ~20 min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 06: Invariant pages and the wiki's operating rules Summary

**Nine lint-clean invariant pages (each with promise, why, failure modes, v1 behaviour cited to `@v1.0.2` lines and the decided v2 change) plus `docs/wiki/about.md` and a `## The Wiki` section in CLAUDE.md, so WIKI-SCHEMA.md is no longer the only copy of the wiki's rules.**

## Performance

- **Duration:** ~20 min
- **Completed:** 2026-12-08
- **Tasks:** 2
- **Files:** 12 (11 created, 1 modified)

## Accomplishments

- Invariants written from SPEC.md, docs/DECISIONS.md and the v1.0.2 services: restore-ordering, save-folder-never-half-written, partial-archive-is-named, links-are-never-followed, absent-versus-malformed-catalog, destination-is-the-users-choice, no-silent-failure, untrusted-archive-limits, no-registry.
- Decision-changed invariants carry a `v2 change` section: OD1 (overlap refusal, volume rule stays), OD8, OD12 (manifest), OD13 (ask first), OD15 (no `-pre-restore`), OD17 (link save folder, unreadable subfolder read as empty), OD20 (readability probe first).
- `about.md` holds origin (Karpathy, OKF, Keystone, OD9), source hierarchy, citation forms, layout, frontmatter, page-type rules, operations, ingest order, the returns-and-merger rule (no `.planning/` path as a dependency), lint rules with the exit-gate switch, writing rules and one sentence of why per Keystone adaptation.
- CLAUDE.md gained only `## The Wiki` (13 added lines, 0 deleted, CRLF kept).
- Returns file lists nine Index lines under `invariants`, the `about.md` line as top level, and one `create` log entry.

## Task Commits

1. **Task 1: invariant pages and returns** - `82c3372` (docs)
2. **Task 2: about.md and CLAUDE.md section** - `ff441ff` (docs)

## Verification

- `scripts/lint-wiki.ps1 -AllowUnindexed`: "Wiki lint: 0 error(s), 84 warning(s)." Warnings for this plan's files are the expected empty `verified_by` and not-yet-indexed pages; the rest are the pending class sections of the unmapped skeleton.
- Task 1 criteria: `ls docs/wiki/invariants/*.md | wc -l` = 9; `grep -l '^type: invariant'` = 9; `grep -c OD1 destination-is-the-users-choice.md` = 2.
- Task 2 criteria: `grep -c '^## The Wiki' CLAUDE.md` = 1; `git diff --numstat` for CLAUDE.md = 13 added, 0 deleted; `grep -c 'docs/wiki/about.md' CLAUDE.md` = 1.
- No invariant page links to `.planning/`; the only `.planning` mentions are `sources` entries (historical source).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Bare file names in body citations**
- **Found during:** Task 1 verification
- **Issue:** The lint reads `Name.cs#Lx-Ly@v1.0.2` in page bodies as a path; bare names were reported as files missing at the tag (deferred warning, an error once the exit gate passes).
- **Fix:** Rewrote every body citation to the full repository path.
- **Files modified:** all nine invariant pages
- **Commit:** 82c3372

**Total deviations:** 1 auto-fixed. **Impact:** none on scope.

## Decision recorded: wiki log op `create`

Open point from 01-03 and 01-04: their returns (and this plan's, as the plan text requires) log with `create`, while `log.md` and WIKI-SCHEMA list only `ingest`, `query`, `lint`, `update`, and the lint does not pin the set. Decision: `create` is a valid op and `about.md` documents it as an adaptation (new pages written from the repository's own artefacts, not from one ingested source). Reason: the entries already exist in returns that this plan may not edit, and renaming them would hide the difference between ingesting a source and writing from the repository.

**Follow-up for the batch merger (01-08):** the header sentence of `docs/wiki/log.md` still lists four ops. Add `create` there when applying the returns; this plan did not edit `log.md`.

## Notes

- Index lines and the log entry are in `returns/01-06-returns.md`; the invariants are not in `index.md` until the merger applies them (lint run with `-AllowUnindexed`). `verified_by` stays `[]` until the port plans' Invariant links are merged.
- WIKI-SCHEMA.md is not deleted here; plan 01-21 does that at the exit gate, now that about.md and CLAUDE.md carry its rules.
- `about.md` names the `wiki-lint` CI workflow by name; it is created by plan 01-23.
- Two OD17 statements are read from the v1 code only (link save folder moved by `Directory.Move`; unreadable subfolder skipped by `HasAnyFile`). The pages say so; no v1 test covers either and v1 is not to be investigated.

## Known Stubs

None.

## Threat Flags

None.

## Self-Check: PASSED

- Files exist: nine invariant pages, docs/wiki/about.md, returns/01-06-returns.md.
- Commits exist: 82c3372, ff441ff.
