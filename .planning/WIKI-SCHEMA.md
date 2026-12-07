# Wiki schema — draft for v2.0 phase 1

Status: **agreed by the owner on 2026-12-07 (OD9); external review worked in.** In phase 1 the rules move into a "The Wiki" section of `CLAUDE.md` (the schema layer) and
`docs/wiki/about.md`; this file is deleted at the end of phase 1, once those carry the rules.

Sources combined:

- Karpathy's LLM-wiki pattern (gist `karpathy/442a6bf555914893e9891c11519de94f`): raw sources /
  wiki / schema; the operations ingest, query and lint; `index.md` as the map; `log.md` as the
  chronicle.
- Open Knowledge Format (OKF), partially: field names `type` and `description`, and the
  lifecycle field `status`. Pinned to v0.3 naming; no full adoption while the spec is pre-1.0.
- Keystone's `docs/wiki/` (proven in daily use): the source-of-truth hierarchy, the frontmatter
  set, the case template, relative links only, newest-first log, `scripts/lint-wiki.ps1` plus a CI
  job, proportional documentation and "do not invent details".
- Additions for this project: v1's code is replaced by a rebuild. Its knowledge survives in two
  places: executable behaviour in the boundary acceptance suite, everything else in this wiki.
  Every claim cites the frozen v1 code, and every behaviour has a stable ID that the tests carry.

## 1. Purpose and place

A project-specific knowledge base in `docs/wiki/`, maintained by the LLM and reviewed like code.
It serves two readers: AI sessions doing the v2 rebuild, and human contributors asking "why
does it do that / what went wrong here before".

### Source-of-truth hierarchy (highest first)

1. Source code and tests (v1 in `src/` during phase 1, in `legacy/` until the end of phase 5; v2
   from phase 2)
2. `SPEC.md`
3. `docs/DECISIONS.md`
4. `docs/wiki/`, which is secondary and never authoritative

When the wiki contradicts 1–3, the wiki is wrong; fix the wiki. Claims about v1 behaviour
are checked against the frozen tag `v1.0.2`, not against the evolving `src/`.

### What does not go in the wiki

- Behaviour contracts: those belong in `SPEC.md`. Design rationale belongs in `docs/DECISIONS.md`.
  Wiki pages link to them and never copy them. A behaviour prose block (§5) exists only for
  behaviour that SPEC does not state at that level of detail; otherwise it links the SPEC section.
- Milestone plans, backlog and wishlist: those belong in `.planning/`. The wiki never depends on
  `.planning/`, because `docs/` is public and must stand alone; it may cite a `.planning/` file as
  a historical source.
- Anything the code does not support ("do not invent details").

## 2. Raw sources

There is no `raw/` folder. The raw layer is immutable already:

| Source | Cited as |
|--------|----------|
| v1 code and tests | `src/SavegameBunker/Services/RestoreService.cs#L120-L160@v1.0.2` |
| Commits | short hash plus subject, e.g. `2051ffb fix(02): …` |
| Specs and decisions | `SPEC.md#4-restore@v1.0.2`, `docs/DECISIONS.md` |
| Planning history | `.planning/RETROSPECTIVE.md@v1.0.2`, phase or review file path |
| External references | a page in `docs/wiki/sources/` (Keystone rule: every external reference is registered there and linked from the index) |

Tag `v1.0.2` must never be moved or deleted. It is the archive of record for every v1 citation.

## 3. Layout

```
docs/wiki/
  index.md        map of every page, one line each, grouped by folder (read first on every query)
  log.md          chronicle, newest entry first
  about.md        origin of the wiki and the adaptations below
  invariants/     the safety promises; each lists the behaviours that prove it
  behaviors/      test-case catalogues per feature, with stable IDs
  concepts/       cross-cutting mechanics (path resolution, reparse points, archive layout, threading)
  pitfalls/       one page per class of trap, with a rebuild checklist
  cases/          one page per non-trivial v1 defect (Keystone template)
  sources/        summaries of external references (Karpathy, OKF, .NET and WPF docs, Ludusavi …)
```

Why `invariants/` and `behaviors/` exist (Keystone has neither): in a rebuild the old tests are
deleted once ported, so the wiki is the map from each behaviour ID to the test that now holds it,
and the only home for behaviour no test can hold. `pitfalls/` is separate from
`cases/` because a rebuild needs the distilled checklist ("a read-only DataGrid never commits
CellTemplate bindings"), not sixty bug stories; each pitfall links the cases it was distilled from.

`.obsidian/` stays git-ignored. Obsidian is optional; plain relative links render on GitHub.

## 4. Frontmatter

Every page except `log.md` starts with YAML frontmatter.

```yaml
---
type: behavior            # required (OKF). invariant | behavior | concept | pitfall | case | source | index | page
description: "…"          # required (OKF). One line saying what the page answers; used for routing
last_verified: 2026-12-10 # required (Keystone). Date the page was last checked against its sources
status: stable            # OKF lifecycle: draft | stable | deprecated (default stable)
applies_to: v1            # project-specific: v1 | v2 | both
sources:                  # required except for index, page and source types. Where each claim comes from
  - src/SavegameBunker/Services/RestoreService.cs#L58-L240@v1.0.2
  - 2051ffb
verified_by:              # invariant and pitfall types: behaviour IDs that prove the page
  - BHV-RESTORE-003
superseded_by: ../concepts/archive-manifest.md   # required when status is deprecated; relative path like every link
---
```

- **`applies_to`**: knowledge that stays true whatever the code looks like (a OneDrive placeholder
  file is reparse-flagged but not a symlink) is `both`. Knowledge about how v1 was built is `v1`.
  The rebuild reads `both` pages as requirements and `v1` pages as history.
- **History is never deleted.** A page with `applies_to: v1` is true history and stays `stable`;
  when v2 replaces its mechanism (name-encoded archive kind becomes a manifest), it gains a
  `superseded_by` link. `status: deprecated` (with `superseded_by`) is only for a page whose
  content is no longer true for v1 or v2, for example a concept page that v2 rewrote.
- Unknown extra keys are allowed (an OKF rule), but the lint knows only the keys above.

## 5. Page-type rules

### behaviors/

**Executable first.** A behaviour that a test can hold lives as a test in the boundary acceptance
suite (`tests/SavegameBunker.Acceptance`). It runs against `V1Driver` from phase 1 to the end of
phase 5 and against `V2Driver` from phase 2 on; tag `v1.0.2` remains the citation reference after
`V1Driver` is gone. The test *is* the specification; the wiki does not restate its
Given/When/Then.

One page per feature area (`backup-walk.md`, `backup-verification.md`, `restore-swap.md`,
`catalog-load.md`, `path-resolution.md`, `status-comparison.md`, `bulk-runs.md`, `ui-gating.md`, …).
Two kinds of entry:

```markdown
### BHV-RESTORE-003 — Failed final rename puts the old folder back
- **Test:** `RestoreSwap.FinalRenameFailure_PutsOldFolderBack` (acceptance suite)
- **Ported from:** `RestoreServiceTests.FinalRenameFailure_RestoresOldDirectory@v1.0.2`
- **Why it matters:** link to the invariant page

### BHV-UI-014 — Window refuses to close while a backup runs
- **Given:** a backup is running
- **When:** the user closes the window
- **Then:** an info message appears; the window stays open
- **Evidence:** none in v1 tests — SPEC §UI, UAT 02-UAT.md#7
- **v2 coverage:** UI acceptance script item | view-model test | deferred (reason)
```

- IDs are stable and never reused: `BHV-<AREA>-<NNN>`.
- An entry with a **Test** line is an index entry: the title plus links, nothing restated. When
  a decision changes the behaviour, the test is updated to the v2 expectation and tagged
  `[Trait("Decision", "OD1")]` and skipped against `V1Driver`; the entry gains a **Replaced v1
  behaviour** line saying what v1 did and linking the decision.
- An entry with Given/When/Then is a **prose block**. It is only for behaviour no engine test can
  hold, mostly UI. Its source is a UAT item, a SPEC section or a code line at `@v1.0.2`. Prose
  blocks feed the v2 UI acceptance script.
- `behaviors/feature-inventory.md` (type `index`) lists every user-visible v1 feature, from
  toolbar buttons and shortcuts to dialogs, startup prompts and scaling, each linked to its
  behaviour page. It is the parity checklist for the rebuild. An entry the owner deferred (High
  Contrast, Alt access keys) stays in the list, marked `deferred` with the decision date.
- `behaviors/unmapped-v1-tests.md` and `behaviors/feature-inventory.md` have type `index`.
- Acceptance and v2 tests carry `[Trait("Behavior", "BHV-RESTORE-003")]`. The lint checks the
  link in both directions.
- Every v1 test is named in a **Ported from** line, or listed in
  `behaviors/unmapped-v1-tests.md` with a one-line reason ("tests an implementation detail: …"),
  so that nothing is lost silently.

### invariants/

One page per safety promise (restore ordering, never a half-written save folder, no partial
archive left behind, backup never follows a junction, absent catalog is not the same as a
malformed one, …). Each page states the promise, why it exists (linking DECISIONS/SPEC), the
failure modes it guards against, and `verified_by` all behaviour IDs that together prove it.

### pitfalls/

Template: **Trap**, then **Symptom**, **Why it happens** (mechanism), **What works**, **Rebuild
checklist** (1–3 checks to apply in v2), **Distilled from** (links to cases or commits).

### cases/

Keystone's template, unchanged: Status, Severity, Found, Fixed in, Area; then Symptom, Root
cause, How it was found, Reproduction, Fix, Regression guard, How to spot this class of problem,
Related. Name: `YYYY-MM-DD-short-slug.md`, dated by the fix. Proportional: only for a defect with
user-visible impact, or one whose diagnosis took more than about an hour or was wrong first.

## 6. Operations

All operations log to `log.md`, newest entry first:
`## [YYYY-MM-DD] <op> | <subject>`, where `<op>` is one of `ingest`, `query`, `lint` or `update`.

- **Ingest**: one source area per session, supervised (Karpathy). Read the source, then create or
  update the affected pages, update `index.md`, and add a log entry naming the source and the
  pages touched.
- **Query**: answer from `index.md` first, then the pages, then the cited source lines for
  anything load-bearing (a wiki page is a map, not a copy). A synthesis worth keeping is filed
  back as a page; only then is the query logged.
- **Lint**: the script (§7) on every change, plus a periodic semantic pass by the LLM:
  contradictions, stale claims, concepts mentioned without a page, and prose blocks whose
  v2 coverage is still undecided.
- **Update**: when v2 changes behaviour or a contract, update the affected pages in the same change
  (Keystone's proportional rule: only when behaviour or a contract changes).

### Phase-1 ingest order

Step 1 comes first. Steps 2–5 can then run in parallel, one agent per test file or source area in
its own worktree; steps 6–8 can run in parallel with them; step 9 comes last. Parallel agents do
not write `log.md` or `index.md` themselves: each returns its log lines and index entries, and
the coordinating session merges them once per batch.

1. `SPEC.md` and `docs/DECISIONS.md` → `invariants/`, skeleton of `behaviors/`
2. Engine tests at `v1.0.2`, file by file: port each behaviour-pinning test into the acceptance
   suite and add its index entry to `behaviors/`, or list it in `unmapped-v1-tests.md` with a
   reason (the largest step; one log entry per test file; files can run in parallel)
3. View-model tests at `v1.0.2`, file by file: not ported. Each is listed in
   `unmapped-v1-tests.md` with the page that now holds its knowledge (a pitfall, a prose block,
   or a feature-inventory entry)
4. Services, then view models at `v1.0.2` → `concepts/`, and the knowledge from about 3,600
   comment lines
5. Views (XAML) and UAT files (`.planning/phases/*/*-UAT.md` and their git history), with the
   exact shipped strings → untested UI behaviour blocks, `behaviors/feature-inventory.md`
6. `fix` commits → `cases/` (proportional: most become a pitfall line, few need a case)
7. `.planning/RETROSPECTIVE.md`, reviews and `.planning/codebase/CONCERNS.md` → `pitfalls/`
8. External references actually relied on (WPF-UI, .NET ZIP APIs, Known Folders, Karpathy, OKF) →
   `sources/`
9. Full lint plus a semantic pass. Exit gate: no errors, every v1 test mapped, every
   feature-inventory entry linked to a behaviour page.

## 7. Lint (`scripts/lint-wiki.ps1`)

Based on Keystone's script, extended. Runs locally with `pwsh` and in CI on `ubuntu-latest` for
every change under `docs/wiki/` or `tests/` (test changes can break behaviour links). It runs on its own, never as part of the xUnit suite, so tests
never depend on documentation.

Errors (exit 1):

- missing frontmatter; missing `type`, `description` or `last_verified`; a bad date
- `sources` missing or empty where §4 requires it
- `status` outside the enum; `deprecated` without `superseded_by`
- `[[wikilinks]]` outside code (Keystone)
- **broken relative links** (Keystone does not check these)
- duplicate behaviour IDs; an entry with neither a **Test** line nor a complete prose block
  (Given/When/Then/Evidence/v2 coverage)
- a page not listed in `index.md` (orphan)
- a v1 test that is neither named in a **Ported from** line nor listed in
  `behaviors/unmapped-v1-tests.md`. The list of v1 tests is the set of test methods marked
  `[Fact]` or `[Theory]` in `tests/` at tag `v1.0.2`, read with `git grep`/`git show`, so the CI
  checkout needs the tags (`fetch-depth: 0`)

Warnings (exit 0) that become errors once phase 1 has passed its exit gate. Test links are
resolved by a static search of `tests/`, not by running the suite:

- a **Test** line naming a test that does not exist, or a test whose `Trait` names another ID
- a `Trait` naming a behaviour ID that does not exist
- a `@v1.0.2` citation whose file does not exist at that tag (`git cat-file -e v1.0.2:<path>`)

Warning only, always:

- `last_verified` older than 180 days (Keystone)

## 8. Writing rules

- English, like everything on disk in this repository.
- Relative markdown links only, never `[[wikilinks]]`.
- Every load-bearing sentence is traceable to an entry in `sources`. If the code does not support
  a claim, the claim does not go in.
- Link instead of copying from SPEC or DECISIONS. Duplicated text is the first thing to go stale.
- A page answers one question. Split it when the `description` needs "and".
- Exact numbers (limits, counts, sizes) are cited to the constant in code, not restated from
  memory.
