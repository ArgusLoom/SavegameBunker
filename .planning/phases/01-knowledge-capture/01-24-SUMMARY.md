---
phase: 01-knowledge-capture
plan: 24
subsystem: wiki
tags: [wiki, concepts, sources, knowledge-capture, v1.0.2]

requires:
  - phase: 01-knowledge-capture
    provides: "01-08, 01-10, 01-11, 01-12, 01-15: behaviour pages, invariants and the lint these concept and source pages link to and are checked by"
provides:
  - "docs/wiki/concepts: archive-naming, archive-layout, reparse-points, known-folders, threading-and-progress, wall-clock-comparison, all sourced at v1.0.2"
  - "docs/wiki/sources: one summary page for each of six external references the wiki relies on"
  - "returns/01-24-returns.md: twelve Index lines and two log entries for plan 01-18 to merge"
affects: [01-13, 01-16, 01-18]

actuals:
  tokens: 15700
  tasks: 2
  commits: 2
plan_head_before: 52d98f0dc01f25d9d456f6b95d85486560735549
plan_head_after: 3d7f106aafd583af27827ba8a7f697069f69da2e

tech-stack:
  added: []
  patterns:
    - "Concept pages cite v1 code with full repository paths and line ranges at @v1.0.2 and link only pages already on the main line"
    - "Source pages say when no URL is recorded instead of guessing one"

key-files:
  created:
    - docs/wiki/concepts/archive-naming.md
    - docs/wiki/concepts/archive-layout.md
    - docs/wiki/concepts/reparse-points.md
    - docs/wiki/concepts/known-folders.md
    - docs/wiki/concepts/threading-and-progress.md
    - docs/wiki/concepts/wall-clock-comparison.md
    - docs/wiki/sources/karpathy-llm-wiki.md
    - docs/wiki/sources/okf-frontmatter.md
    - docs/wiki/sources/keystone-wiki.md
    - docs/wiki/sources/dotnet-zip-and-file-apis.md
    - docs/wiki/sources/windows-reparse-points-and-cloud-files.md
    - docs/wiki/sources/ludusavi.md
    - .planning/phases/01-knowledge-capture/returns/01-24-returns.md
  modified: []

key-decisions:
  - "A page that v1 code does not support is described as read from the code, with no v1 test: empty folders are not archived and not recreated by restore, and a save folder that is itself a link is read through by the walk"
  - "Source pages record the research's confidence and say they were written from notes and not re-fetched; OKF and Keystone have no public URL recorded and say so"

requirements-completed: [KNOW-01]

coverage:
  - id: D1
    description: "Six concept pages exist, each sourced at v1.0.2 with line ranges"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "ls docs/wiki/concepts/{archive-naming,archive-layout,reparse-points,known-folders,threading-and-progress,wall-clock-comparison}.md | wc -l prints 6; grep -c '@v1.0.2' docs/wiki/concepts/archive-naming.md prints 26"
        status: pass
    human_judgment: true
    rationale: "That each claim matches v1 behaviour was checked by reading the cited code lines, not by a test; a reviewer should spot-check the two code-reading claims named in key-decisions"
  - id: D2
    description: "Six source pages exist with their URL (or a statement that none is recorded) and what the wiki took from each"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "grep -l '^type: source' docs/wiki/sources/*.md | wc -l prints 6"
        status: pass
    human_judgment: true
    rationale: "The external pages were not fetched (the plan forbids new fetches), so the summaries rest on the research notes"
  - id: D3
    description: "returns/01-24-returns.md holds twelve Index lines and the two log entries, in the form plan 01-18's merge check reads"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "grep -c '^- concepts: ' prints 6; grep -c '^- sources: ' prints 6; check-returns-merged.ps1 -Merger 01-18 parses the file and reports its 14 lines unmerged, as expected before the merge"
        status: pass
    human_judgment: false
  - id: D4
    description: "The lint with -AllowUnindexed reports 0 errors"
    requirement: "KNOW-01"
    verification:
      - kind: other
        ref: "pwsh -NoProfile -File scripts/lint-wiki.ps1 -AllowUnindexed prints 'Wiki lint: 0 error(s), 84 warning(s).' (72 before this plan; the 12 added are 'not linked from index.md' for the new pages, cleared by plan 01-18)"
        status: pass
    human_judgment: false

duration: 12min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 24: Concept and source pages Summary

**Six cross-cutting concept pages (archive naming and layout, reparse points, known folders, threading, wall-clock comparison) and six external-source summaries, with their index and log lines held in a returns file for plan 01-18**

## Performance

- **Duration:** about 12 min (start approximated from the previous plan's last commit time)
- **Completed:** 2026-12-08
- **Tasks:** 2
- **Files:** 13 created (6 concept pages, 6 source pages, 1 returns file)

## Accomplishments

- **archive-naming** (applies_to v1): name format and culture-invariant timestamp, the `-pre-restore`, `-partial` and `-N` suffixes in their fixed order, the 101-name collision ladder (`MaxRenameRetries = 100`), why only a bare timestamp parses and every suffixed name takes the file's last-write time, and v2 notes for OD8, OD12 and OD15.
- **archive-layout** (both): files at the archive root with forward-slash names, no directory entries, entry times clamped to 1980 to 2107, what the walk leaves out, how verification compares names, lengths and SHA-256, and the OD12 `.savegamebunker/` manifest folder.
- **reparse-points** (both): the junction, symlink and OneDrive placeholder table keyed on `LinkTarget`, where v1 applies it, and the two OD17 limits (walk root entered even when it is a link; an unreadable subfolder reads as no files).
- **known-folders** (both): why `%DOCUMENTS%` and `%SAVEDGAMES%` exist, how each is resolved and fails, the closed five-variable list and the longest-match conversion back into a template.
- **threading-and-progress** (v1): `Task.Run` around synchronous services, `AsyncRelayCommand`, `Progress<T>` built on the UI thread, `DialogService` marshalling and why `Confirm` must run off the UI thread, and what a test host without a `SynchronizationContext` changes.
- **wall-clock-comparison** (both): the eight-step verdict rule of `BackupComparer.Compare`, the two times it compares, the in-memory restored-archive hint and its restart weakness, the cases where the clock misleads, and what v2's manifest changes.
- Six `sources/` pages (Karpathy, OKF, Keystone, .NET ZIP APIs, Windows reparse points and cloud files, Ludusavi) with URL or an explicit "none recorded", the date consulted and what the wiki took from each.
- `returns/01-24-returns.md`: six concepts and six sources Index lines, the `create | concept pages` and `create | source summaries` log entries, empty Unmapped rows and Invariant links.

## Task Commits

1. **Task 1: Six concept pages** - `4bee17b` (docs)
2. **Task 2: Source summary pages** - `3d7f106` (docs)

## Decisions Made

- Two claims are stated as read from the code, because no v1 test pins them: v1 never writes directory entries, so an empty subfolder is lost across a restore (the walk and `ArchiveSaveDir` only create entries per file; the verification comment says v1's own archives hold none), and `DirectoryWalk.ForEachFile` checks subfolders for links but starts at the root without checking it. Both are worded as code readings, and the second is placed under OD17, which leaves v1 uninvestigated.
- The sources pages state that they were written from the research notes and not re-fetched, with the research's confidence level, because the plan forbids new fetches and a summary that read as first-hand would overstate what was checked.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Source URLs come from the milestone research files, not only RESEARCH.md and WIKI-SCHEMA.md**
- **Found during:** Task 2
- **Issue:** The plan limits URLs to those listed in `01-RESEARCH.md` or `WIKI-SCHEMA.md`. Those name only the Karpathy gist id, two GitHub documentation pages (not wiki references) and a local Keystone path. The .NET, Windows and Ludusavi pages cannot carry a URL from them.
- **Fix:** Used the URLs already recorded, with confidence ratings, in `.planning/research/PITFALLS.md` and `.planning/research/FEATURES.md`, which `01-RESEARCH.md` lists among the files it read. The Karpathy URL is the gist id from `WIKI-SCHEMA.md` made into its address. No new URL was fetched or invented. OKF and Keystone have no recorded public address, so their pages say so.
- **Files modified:** docs/wiki/sources/*.md
- **Commit:** 3d7f106

**2. [Rule 3 - Blocking] The links from two concept pages to their source pages were added in Task 2, not Task 1**
- **Found during:** Task 1
- **Issue:** `archive-layout.md` and `reparse-points.md` link `sources/` pages that Task 2 creates, so the Task 1 commit alone would have carried broken links and a lint error, against the plan's "0 errors after each task".
- **Fix:** Task 1 committed both pages without the source links and the `../sources/` entries in `sources:`; Task 2 added them. Task 2's commit therefore also touches those two files.
- **Files modified:** docs/wiki/concepts/archive-layout.md, docs/wiki/concepts/reparse-points.md
- **Commit:** 3d7f106

**3. [Rule 3 - Blocking] `CLAUDE.md` is cited as `CLAUDE.md#Lx-Ly@v1.0.2`**
- **Found during:** Task 1
- **Issue:** The lint accepts no bare `CLAUDE.md` in a `sources:` list (the accepted repository documents are `SPEC.md`, `docs/`, `CHANGELOG.md` and `README.md`), so `known-folders.md` and `threading-and-progress.md` failed with two errors.
- **Fix:** Cited the Threading, error-contract and Known Folders lines of `CLAUDE.md` at the frozen tag.
- **Files modified:** docs/wiki/concepts/known-folders.md, docs/wiki/concepts/threading-and-progress.md
- **Commit:** 4bee17b

**Total deviations:** 3 auto-fixed (3 blocking). **Impact:** none on scope; every plan truth holds.

## Authentication Gates

None.

## Issues Encountered

- Pre-existing, not touched: `docs/wiki/concepts/layout-generators.md` (plan 01-03) cites `BackupServiceTests.cs@v1.0.2` and nine other bare file names, 17 lint warnings that become errors at the exit gate (CONVENTIONS and this plan's notes require full repository paths). It also says `LinkedSaveFolder` follows "the same link rules ... for the folder level", while this plan's `reparse-points.md` records that the v1 walk enters a link at the root. A later plan should reconcile the two.
- `CLAUDE.md` says OneDrive Known Folder Move relocates Documents "outside the user profile"; `SPEC.md` says it lands at `%USERPROFILE%\OneDrive\Documents`. `known-folders.md` follows SPEC and does not depend on either.
- Git prints an LF-to-CRLF warning for each new file; the working tree stays clean and no line-ending-only rewrite of another file occurred.

## Known Stubs

None. No stub, skipped test or unrun verify was left, so nothing was added to the broken-windows ledger.

## Threat Flags

None. The plan adds documentation only; T-01-34 is met by using only URLs already recorded in the research, summarising instead of copying, and quoting nothing.

## Next Phase Readiness

Plan 01-18 merges `returns/01-24-returns.md` with the other wave-5 returns. Its pages are already on the main line, so the rows of plans 01-13 and 01-16 that point at `concepts/archive-naming.md` and the other five concept pages resolve once the Index lines are applied. The lint without `-AllowUnindexed` needs those twelve lines before it reports 0 warnings for the new pages.

## Self-Check: PASSED

- 13 created files found on disk; commits `4bee17b` and `3d7f106` are ancestors of HEAD; working tree clean after Task 2.
- `Wiki lint: 0 error(s), 84 warning(s).` with `-AllowUnindexed`.
