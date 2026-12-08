---
phase: 01-knowledge-capture
plan: 19
subsystem: docs
tags: [wiki, pitfalls, cases, fix-history, v1-history]

requires:
  - phase: 01-knowledge-capture
    provides: "behaviour pages and BHV IDs (01-09, 01-13, 01-14), UI pitfalls (01-16), concept pages (01-24), merged index and unmapped list (01-18)"
provides:
  - "docs/wiki/cases/README.md: ledger of all 61 v1 fix commits with the page that now holds each one's knowledge"
  - "eight case pages named by fix date"
  - "eight non-UI pitfall pages, each with a Rebuild checklist and verified_by BHV IDs"
  - "returns/01-19-returns.md with 17 index lines and two log entries for the wave-6 merger"
affects: [01-21]

actuals:
  tokens: 22582
  tasks: 2
  commits: 2
plan_head_before: cbb1a5222fde41ed0b7f2610309fc8d8f928dae9
plan_head_after: ee456a346b120dc68825d0ec8b8cfa786d47b5eb

tech-stack:
  added: []
  patterns:
    - "Ledger and returns generated from one data table, so a row cannot be missing or empty"
    - "Case pages link existing pages first and gain pitfall links once the pitfalls exist"

key-files:
  created:
    - docs/wiki/cases/README.md
    - docs/wiki/cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md
    - docs/wiki/cases/2026-11-20-restore-picker-delete-confirmation-hidden.md
    - docs/wiki/cases/2026-11-18-save-subfolders-silently-left-out.md
    - docs/wiki/cases/2026-11-18-restore-deleted-the-games-own-archives.md
    - docs/wiki/cases/2026-11-18-archive-name-in-the-users-calendar.md
    - docs/wiki/cases/2026-11-17-same-second-collision-deleted-the-verified-archive.md
    - docs/wiki/cases/2026-11-17-incomplete-walk-verified-clean.md
    - docs/wiki/cases/2026-11-17-torn-file-passed-verification.md
    - docs/wiki/pitfalls/onedrive-known-folder-move.md
    - docs/wiki/pitfalls/reparse-points-in-save-folders.md
    - docs/wiki/pitfalls/zip-entry-names.md
    - docs/wiki/pitfalls/same-second-archive-names.md
    - docs/wiki/pitfalls/hand-edited-json.md
    - docs/wiki/pitfalls/files-locked-during-backup.md
    - docs/wiki/pitfalls/overlapping-backup-and-save-folders.md
    - docs/wiki/pitfalls/verification-must-be-independent.md
    - .planning/phases/01-knowledge-capture/returns/01-19-returns.md
  modified: []

key-decisions:
  - "Eight case pages, for defects with user-visible impact or a diagnosis that went long or wrong first; 13 of the 61 fixes are listed as too small, each with a one-line reason"
  - "Two pitfall pages beyond the six named: overlapping backup and save folders (nine review-pass commits) and verification must be independent (six fixes)"
  - "Fixes already distilled into the UI pitfalls of plan 01-16 point at those pages instead of a new one"
  - "Where a commit subject and its diff disagree (030053d), the page states what the code at v1.0.2 does and marks the rest as inference"

requirements-completed: [KNOW-01]

coverage:
  - id: D1
    description: "Every v1 fix commit up to v1.0.2 has a ledger row with a non-empty destination"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "grep -cE ledger-row pattern docs/wiki/cases/README.md prints 61; git log v1.0.2 --grep='^fix' --regexp-ignore-case counts 61; no empty Knowledge now in cell"
        status: pass
    human_judgment: false
  - id: D2
    description: "Eight case pages follow the Keystone template and name a regression guard"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "ls docs/wiki/cases/[0-9]*.md | wc -l prints 8; grep -L 'Regression guard' prints 0 files"
        status: pass
    human_judgment: true
    rationale: "Whether a defect earns a case page is a proportionality judgement the owner confirms at the plan 01-21 review"
  - id: D3
    description: "Eight pitfall pages with Rebuild checklist and verified_by; strict-form lint clean with -AllowUnindexed"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "pwsh scripts/lint-wiki.ps1 -AllowUnindexed prints 'Wiki lint: 0 error(s), 35 warning(s).'; grep -L 'Rebuild checklist' docs/wiki/pitfalls/*.md prints 0 files"
        status: pass
    human_judgment: false

duration: 30min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 19: v1 fix history, cases and non-UI pitfalls Summary

**All 61 v1 fix commits at v1.0.2 are accounted for in a ledger, eight defects are full case pages, and eight pitfall pages turn the rest into rebuild checklists tied to BHV IDs.**

## Performance

- **Duration:** about 30 min
- **Completed:** 2026-12-08
- **Tasks:** 2
- **Files:** 18 created, none modified

## Accomplishments

- `cases/README.md`: 61 rows, newest first, each with commit, date, subject and a destination. 48 rows point at a case, a pitfall,
  an invariant or a BHV ID; 13 say `too small:` with a reason (screenshot and demo scripts, the release workflow, wording and
  styling fixes, one unreachable guard).
- Cases: OneDrive folders skipped as links (2026-11-25); restore picker delete confirmation hidden behind the modal picker
  (2026-11-20); save subfolders silently left out and restore deleting the game's own archives (both 2026-11-18); archive
  name in the user's calendar (2026-11-18); same-second collision that deleted the verified archive, incomplete walk verified
  clean, torn file passed verification (all 2026-11-17).
- Pitfalls: `onedrive-known-folder-move`, `reparse-points-in-save-folders`, `zip-entry-names`, `same-second-archive-names`,
  `hand-edited-json`, `files-locked-during-backup`, plus `overlapping-backup-and-save-folders` and
  `verification-must-be-independent`. Each has three or fewer checklist items and a `verified_by` list of existing BHV IDs.
- One finding for the rebuild, recorded in `zip-entry-names.md`: the subject of `030053d` says duplicate zip entry names
  are tolerated first-wins, but its diff only changes skipped-subtree handling and `BackupService.cs` line 689 at v1.0.2 still
  builds a case-insensitive dictionary that throws on a duplicate. No v1 test feeds a duplicate. The page says what is
  tested and what is inference.

## Task Commits

1. **Task 1: Fix-commit ledger and case pages** - `bdb56c6` (docs)
2. **Task 2: Non-UI pitfall pages** - `ee456a3` (docs)

**Plan metadata:** committed separately (docs: complete plan).

## Deviations from Plan

None - plan executed exactly as written. Two choices inside the plan's latitude: eight case pages (the plan asks for three or
more "as warranted") and two pitfall pages beyond the six named, as the plan allows for a class with two or more fixes.

## Issues Encountered

- Task 1 ran before any pitfall page existed, so its ledger and case pages first linked only existing pages and BHV IDs;
  Task 2 repointed 38 ledger rows and added pitfall links to seven case pages.
- The review texts of the numbered passes (1 to 16) are not in the repository, only their commit messages. Cases built on them
  say so and record "no user report" where none exists, instead of inventing a found-by story.
- Git prints an LF-to-CRLF warning on wiki files (`.gitattributes` text rules); the tree is clean after each commit.

## For the merger (plan 01-21)

- `returns/01-19-returns.md` has Index lines under folders `cases` and `pitfalls`; `index.md` may need a `## cases` section if none
  exists yet. It has two log entries (`ingest | v1 fix history@v1.0.2`, `create | pitfalls from v1 history`) and no unmapped rows or invariant links.
- `cases/README.md` is type `index` and is itself an index line.

## Known Stubs

None.

## Threat Flags

None. The pages cite repository-relative paths and hashes only; a search for user names, machine names and absolute local
paths found none (T-01-37). Ledger row count was checked against `git log` at the tag (T-01-38).

## Self-Check: PASSED

- All 18 created files exist.
- Commits `bdb56c6` and `ee456a3` are ancestors of HEAD.
- Ledger rows 61 of 61; cases 8 (at least 3); no case without `Regression guard`; no pitfall without `Rebuild checklist`.
- `pwsh -NoProfile -File scripts/lint-wiki.ps1 -AllowUnindexed` prints `Wiki lint: 0 error(s), 35 warning(s).` (the warnings are
  unindexed pages, to be indexed by the merger, and the 18 older ones from earlier plans).
- Tag `v1.0.2` untouched (`git rev-parse v1.0.2^{}` = 2eebb47).
