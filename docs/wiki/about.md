---
type: page
description: "Origin of the wiki, its layout, page rules, operations and lint, and why each rule differs from the Keystone base"
last_verified: 2026-12-29
status: stable
applies_to: both
---

# About this wiki

The wiki is a project knowledge base in `docs/wiki/`, written by the LLM and reviewed like code. It
serves two readers: AI sessions doing the v2 rebuild, and human contributors asking "why does it do
that" or "what went wrong here before". This page is the full rule set. [CLAUDE.md](../../CLAUDE.md)
carries the short version for every session.

## Origin

The shape comes from four sources, combined by an owner decision (OD9, 2026-12-07):

- **Karpathy's LLM-wiki pattern** (a gist on LLM-maintained wikis): raw sources, a wiki and a schema;
  the operations ingest, query and lint; `index.md` as the map and `log.md` as the chronicle.
- **Open Knowledge Format (OKF), partially**: the field names `type` and `description` and the
  lifecycle field `status`, pinned to the v0.3 naming. No full adoption while the specification is
  pre-1.0.
- **Keystone's `docs/wiki/`**, proven in daily use: the source-of-truth hierarchy, the frontmatter set,
  the case template, relative links only, a newest-first log, a lint script plus a CI job, proportional
  documentation and "do not invent details".
- **Additions for this project.** v1's code is replaced by a rebuild. Its knowledge survives in two
  places: executable behaviour in the boundary acceptance suite, and everything else in this wiki. Every
  claim cites the frozen v1 code, and every behaviour has a stable ID that the tests carry.

## What the wiki holds, and what it does not

### Source-of-truth hierarchy, highest first

1. Source code and tests: v2 in `src/` and `tests/`. The reference for v1 is the tag `v1.0.2`; v1's code
   left the tree at the cutover.
2. [SPEC.md](../../SPEC.md).
3. [docs/DECISIONS.md](../DECISIONS.md).
4. `docs/wiki/`, which is secondary and never authoritative.

When the wiki contradicts 1 to 3, the wiki is wrong; fix the wiki. Claims about v1 behaviour are checked
against the frozen tag `v1.0.2`, not against the evolving `src/`. Why: a rebuild moves the code under the
wiki, and only a fixed reference keeps a citation checkable.

### What does not go in the wiki

- Behaviour contracts: they belong in `SPEC.md`. Design rationale belongs in `docs/DECISIONS.md`. Wiki
  pages link to them and never copy them. A behaviour prose block exists only for behaviour that SPEC
  does not state at that level of detail.
- Milestone plans, backlog and wishlist: they belong in `.planning/`. The wiki never depends on
  `.planning/`, because `docs/` is public and must stand alone. A page may cite a `.planning/` file as a
  historical source and nothing more.
- Anything the code does not support ("do not invent details").

## Raw sources

There is no `raw/` folder: the raw layer is already immutable. Cite sources like this:

| Source | Cited as |
|--------|----------|
| v1 code and tests | the full repository path with a line range and the tag, for example `src/SavegameBunker/Services/RestoreService.cs#L96-L234@v1.0.2` (never a bare file name) |
| Commits | a short hash, optionally with the subject |
| Specs and decisions | `SPEC.md#anchor`, `docs/DECISIONS.md#anchor`, other repository documents |
| Planning history | a `.planning/...` path, as a historical source only |
| External references | a page in `docs/wiki/sources/`, registered there and linked from the index (a Keystone rule, kept) |

Tag `v1.0.2` must never be moved or deleted. It is the archive of record for every v1 citation.

## Layout

```
docs/wiki/
  index.md        map of every page, one line each, grouped by folder (read first on every query)
  log.md          chronicle, newest entry first
  about.md        this page
  invariants/     the safety promises; each lists the behaviours that prove it
  behaviors/      test-case catalogues per feature, with stable IDs
  concepts/       cross-cutting mechanics (path resolution, reparse points, archive layout, threading)
  pitfalls/       one page per class of trap, with a rebuild checklist
  cases/          one page per non-trivial v1 defect (Keystone template)
  sources/        summaries of external references
```

Why `invariants/` and `behaviors/` exist when Keystone has neither: in a rebuild the old tests are
deleted once ported, so the wiki is the map from each behaviour ID to the test that now holds it, and the
only home for behaviour no test can hold. `pitfalls/` is separate from `cases/` because a rebuild needs
the distilled checklist ("a read-only DataGrid never commits CellTemplate bindings"), not sixty bug
stories; each pitfall links the cases it was distilled from. `.obsidian/` stays git-ignored; Obsidian is
optional, and plain relative links render on GitHub.

## Frontmatter

Every page except `log.md` starts with YAML frontmatter:

```yaml
---
type: behavior            # required. invariant | behavior | concept | pitfall | case | source | index | page
description: "..."        # required. One line saying what the page answers; used for routing
last_verified: 2026-12-10 # required. Date the page was last checked against its sources (yyyy-MM-dd)
status: stable            # draft | stable | deprecated (default stable)
applies_to: v1            # v1 | v2 | both
sources:                  # required except for index, page and source types
  - src/SavegameBunker/Services/RestoreService.cs#L58-L240@v1.0.2
  - 2051ffb
verified_by:              # invariant and pitfall types: the behaviour IDs that prove the page
  - BHV-RESTORE-003
superseded_by: ../concepts/archive-manifest.md   # required when status is deprecated
---
```

- **`applies_to`**: knowledge that stays true whatever the code looks like (a OneDrive placeholder file is
  reparse-flagged but not a symlink) is `both`; the rebuild reads it as a requirement. Knowledge about how
  v1 was built is `v1`; the rebuild reads it as history. An invariant changed by a decision says what v1
  did and what v2 does, and sets `applies_to` to match.
- **History is never deleted.** A `v1` page is true history and stays `stable`; when v2 replaces its
  mechanism it gains a `superseded_by` link. `status: deprecated` (with `superseded_by`) is only for a page
  whose content is no longer true for v1 or v2.
- Unknown extra keys are allowed (an OKF rule), but the lint knows only the keys above.

## Page-type rules

### behaviors/

**Executable first.** A behaviour a test can hold lives as a test in the boundary acceptance suite
(`tests/SavegameBunker.Acceptance`). It ran against the v1 driver until the cutover, when v1 and its driver
were deleted, and runs against the v2 driver. The test is the specification; the wiki does not restate its
Given/When/Then. One page per feature area. Two kinds of entry:

```markdown
### BHV-RESTORE-003 — Failed final rename puts the old folder back
- **Test:** `RestoreSwap.FinalRenameFailure_PutsOldFolderBack` (acceptance suite)
- **Ported from:** `RestoreServiceTests.FinalRenameFailure_RestoresOldDirectory@v1.0.2`
- **Why it matters:** relative link to the invariant page

### BHV-UI-014 — Window refuses to close while a backup runs
- **Given:** a backup is running
- **When:** the user closes the window
- **Then:** an info message appears; the window stays open
- **Evidence:** a UAT item, a SPEC section or a code range at the tag
- **v2 coverage:** UI acceptance script | view-model test | deferred (reason, date)
```

- IDs are stable and never reused: `BHV-<AREA>-<NNN>`.
- An entry with a **Test** line is an index entry: the title plus links, nothing restated. When a decision
  changes the behaviour, the test asserts the v2 expectation, carries `[Trait("Decision", "OD1")]` and is
  was skipped on the v1 driver; the entry gains a **Replaced v1 behaviour** line saying what v1 did. A note
  such as "skipped on v1 with `decision:OD1`" on an entry records what happened until the cutover.
- An entry with Given, When, Then, Evidence and v2 coverage is a **prose block**, only for behaviour no
  engine test can hold, mostly UI. Prose blocks feed the v2 UI acceptance script.
- `behaviors/feature-inventory.md` lists every user-visible v1 feature, each linked to its behaviour page.
  It is the parity checklist for the rebuild. A feature the owner deferred stays in the list, marked
  `deferred` with the decision date. It and `behaviors/unmapped-v1-tests.md` have type `index`.
- Acceptance and v2 tests carry `[Trait("Behavior", "BHV-RESTORE-003")]`; the lint checks the link in both
  directions.
- Every v1 test is named in a **Ported from** line or listed in `behaviors/unmapped-v1-tests.md` with a
  one-line reason, so nothing is lost silently. Why: once the old suite is gone this is the only record of
  what it covered.

### invariants/

One page per safety promise. Each states the promise, why it exists (linking SPEC and DECISIONS), the
failure modes it guards against, the v1 behaviour, the decided v2 change where there is one, and
`verified_by` for all behaviour IDs that together prove it.

### pitfalls/

Template: **Trap**, then **Symptom**, **Why it happens** (the mechanism), **What works**, **Rebuild
checklist** (one to three checks to apply in v2), **Distilled from** (links to cases or commits).

### cases/

Keystone's template, unchanged: Status, Severity, Found, Fixed in, Area; then Symptom, Root cause, How it
was found, Reproduction, Fix, Regression guard, How to spot this class of problem, Related. Name:
`YYYY-MM-DD-short-slug.md`, dated by the fix. Proportional: only for a defect with user-visible impact, or
one whose diagnosis took more than about an hour or was wrong at first.

## Operations

Every operation logs to `log.md`, newest entry first, as `## [YYYY-MM-DD] <op> | <subject>`. The ops are
`ingest`, `query`, `lint`, `update`, `create`, `merge` and `review`.

`create` is an adaptation: it names a new page written from the repository's own artefacts (the
acceptance suite's tooling, the invariants) rather than from one ingested source area. Why: the pages
written in phase 1 use it, the lint does not pin the set of ops, and renaming those entries to `ingest`
would erase the difference between reading a source and writing from the repository.

`merge` and `review` are adaptations of the same kind. `merge` names the entry in which a batch merger
applies the returns files of parallel agents (see Parallel work below). `review` names a pass that reads
existing code or pages against a source and corrects what it finds, without ingesting a new source area
(phase 1 used it for the review of the V1Driver message mapping). Why: folding either into `ingest` or
`update` would hide who wrote the entry and what kind of work it records.

- **Ingest**: one source area per session, supervised. Read the source, then create or update the affected
  pages, update `index.md` and add a log entry naming the source and the pages touched.
- **Query**: answer from `index.md` first, then the pages, then the cited source lines for anything
  load-bearing (a page is a map, not a copy). A synthesis worth keeping is filed back as a page; only then
  is the query logged.
- **Lint**: the script on every change, plus a periodic semantic pass by the LLM for contradictions, stale
  claims, concepts mentioned without a page and prose blocks whose v2 coverage is still undecided.
- **Update**: when v2 changes a behaviour or a contract, update the affected pages in the same change
  (Keystone's proportional rule: only when behaviour or a contract changes).

### Ingest order for the knowledge capture

The first step comes first; the next four can then run in parallel, one agent per source area; the
following three can run alongside them; the last comes after all of them.

1. `SPEC.md` and `docs/DECISIONS.md` into `invariants/` and the skeleton of `behaviors/`.
2. The engine tests at `v1.0.2`, file by file: port each behaviour-pinning test into the acceptance suite
   and add its index entry, or list it in `unmapped-v1-tests.md` with a reason. One log entry per file.
3. The view-model tests at `v1.0.2`: not ported. Each is listed in `unmapped-v1-tests.md` with the page
   that now holds its knowledge (a pitfall, a prose block or a feature-inventory entry).
4. Services, then view models at `v1.0.2` into `concepts/`, plus the knowledge in the code comments.
5. Views (XAML) and the UAT files with their exact shipped strings into untested UI behaviour blocks and
   the feature inventory.
6. `fix` commits into `cases/` (proportional: most become a pitfall line, few need a case).
7. The retrospective, review files and the concerns list into `pitfalls/`.
8. External references actually relied on (WPF-UI, the .NET ZIP APIs, Known Folders, Karpathy, OKF) into
   `sources/`.
9. A full lint plus a semantic pass. Exit gate: no errors, every v1 test mapped, every feature-inventory
   entry linked to a behaviour page.

### Parallel work: returns and one merger

Parallel agents never write `index.md`, `log.md`, `behaviors/unmapped-v1-tests.md` or the `verified_by`
lists of the invariant pages, because concurrent edits to those files collide. Each agent instead writes a
returns file kept with its plan, with four sections that may be empty: **Index lines** (the exact line for
`index.md`, with its folder), **Log lines** (complete log entries), **Unmapped rows** (per class, whether
its section is set to ingested, then the table rows) and **Invariant links** (invariant page and the
behaviour IDs that prove it). A coordinating merger applies the returns once per batch and checks that
every line landed verbatim. A merger indexes and logs its own pages directly and runs the lint without
`-AllowUnindexed`; every other agent runs the lint with it. The pages an agent writes are committed with
its work; only their index, log, unmapped and `verified_by` lines wait for the merger.

## Lint

`scripts/lint-wiki.ps1` is based on Keystone's script and extended. It runs locally with
`pwsh -NoProfile -File scripts/lint-wiki.ps1` and in CI on `ubuntu-latest` (the `wiki-lint` workflow) for
every change under `docs/wiki/`, `tests/` or `scripts/`, because a test change can break a behaviour link.
It runs on its own, never inside the xUnit suite, so that tests never depend on documentation. The CI
checkout needs the tags (`fetch-depth: 0` with tags), because the script reads `v1.0.2` with `git`.

Always an error (exit 1):

- missing frontmatter, a missing `type`, `description` or `last_verified`, or a bad date;
- `sources` missing or empty where required, or an entry in none of the accepted forms;
- `status` outside the enum, or `deprecated` without `superseded_by`;
- a `[[wikilink]]` outside code, or a broken relative link (Keystone does not check these);
- a duplicate behaviour ID, or an entry with neither a **Test** line nor a complete prose block;
- a page not listed in `index.md` (an orphan; only a warning with `-AllowUnindexed`);
- log entries out of order or a log heading of the wrong shape;
- a `Decision` trait outside the accepted list or outside the contract folder, and a contract test
  without both a `Behavior` and a `Slice` trait;
- a v1 test that is neither named in a **Ported from** line nor listed in `unmapped-v1-tests.md`. The list
  of v1 tests is the set of `[Fact]` and `[Theory]` methods in `tests/` at tag `v1.0.2`, read with `git`.

Deferred rules are warnings until phase 1 passes its exit gate and errors afterwards: a **Test** line that
names a missing test or a test with another trait, a `Behavior` trait naming an ID the wiki does not
define, an `@v1.0.2` citation whose file does not exist at the tag, a class section still `Status:
pending` and an active feature-inventory entry that no UI acceptance item covers. The switch is
`ExitGatePassed` in `scripts/test-vocabulary.psd1`, read by `-ExitGate auto` (default); `-ExitGate on` and
`off` force it. The list of accepted decision IDs lives only in that same file.

Always only a warning: a `last_verified` older than 180 days (Keystone's rule), and an invariant page with
an empty `verified_by`.

## Writing rules

- English, like everything on disk in this repository.
- Relative markdown links only, never `[[wikilinks]]`.
- Every load-bearing sentence is traceable to an entry in `sources`. If the code does not support a claim,
  the claim does not go in.
- Link instead of copying from SPEC or DECISIONS. Duplicated text is the first thing to go stale.
- A page answers one question. Split it when its `description` needs "and".
- Exact numbers (limits, counts, sizes) are cited to the constant in code, not restated from memory.

## Adaptations from Keystone, and why

- **`invariants/` and `behaviors/` folders:** a rebuild deletes the old tests once ported, so the wiki must
  map behaviour IDs to tests and hold the safety promises on their own.
- **`pitfalls/` apart from `cases/`:** the rebuild needs a distilled checklist, not a pile of bug stories.
- **Stable behaviour IDs carried by test traits:** it lets the lint prove in both directions that no
  behaviour exists only in prose or only in a test.
- **`applies_to` and `verified_by` keys:** a rebuild has to tell requirements from history, and an invariant
  is only as good as the tests that prove it.
- **Citations pinned to the tag `v1.0.2`:** the evolving `src/` cannot be a stable reference.
- **Relative link checking and the orphan check:** Keystone does not check them, and a map with dead links
  is worse than none.
- **Unmapped-test list with a reason per test:** nothing from the old suite may vanish without a record.
- **Returns and one merger for parallel agents:** the shared files cannot take concurrent edits.
- **Deferred rules that harden at an exit gate:** every wave before the last would otherwise fail CI.
- **The `create` op:** see Operations above.
