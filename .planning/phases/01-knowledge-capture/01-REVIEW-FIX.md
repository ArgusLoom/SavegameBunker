---
phase: 01-knowledge-capture
fixed_at: 2026-12-09T00:00:00Z
review_path: .planning/phases/01-knowledge-capture/01-REVIEW.md
iteration: 2
findings_in_scope: 24
fixed: 24
skipped: 0
status: all_fixed
---

# Phase 1: Code Review Fix Report

**Fixed at:** 2026-12-09
**Source review:** .planning/phases/01-knowledge-capture/01-REVIEW.md
**Iteration:** 2

**Summary:**
- Findings in scope: 24 (WR-01 to WR-17 fixed in iteration 1; IN-01 to IN-07, including the necessity finding IN-06, fixed in iteration 2 with fix_scope all)
- Fixed: 24
- Skipped: 0

**Verification ran in:** an isolated git worktree (`.claude/worktrees/rf-01-...`), fast-forwarded into `dev/refactoring` afterwards. Iteration 2, in the worktree: `dotnet build SavegameBunker.sln -warnaserror` 0 warnings, 0 errors; `dotnet test SavegameBunker.sln -c Release` `SavegameBunker.Acceptance` 52 passed, 3 skipped, `SavegameBunker.Acceptance.V1` 347 passed, 25 skipped, `SavegameBunker.Tests` 782 passed, 0 failed (one earlier run of `SavegameBunker.Tests` showed 1 failure in a v1 test that was not identified; the project has no change in this pass, and it passed on two re-runs, so treat it as an intermittent test to watch); `scripts/test-scripts.ps1` 61 passed, 0 failed (53 after iteration 1, 8 new fixture cases); `scripts/lint-wiki.ps1 -ExitGate on` 0 errors (1 pre-existing warning, empty `verified_by` on `no-registry.md`); `check-returns-merged.ps1` for mergers 01-08, 01-17, 01-18 and 01-21 0 unmerged. Iteration 1 numbers, also from the worktree: lint 0 errors, `test-scripts.ps1` 53 passed, build clean, `SavegameBunker.Acceptance` 52 passed and 3 skipped, `SavegameBunker.Acceptance.V1` 347 passed and 25 skipped. Workflow YAML has no parser in this environment, so the three workflow edits of iteration 1 were verified by re-reading only; they have not run on GitHub.

Resume note: an earlier interrupted run left a patch (`.claude/rf-01-partial.patch`). Its fixtures for WR-01, WR-02, WR-16 and WR-17 were applied with `git apply --include`, and its `lint-wiki.ps1` hunks were re-applied by hand against the current source with small adjustments (variable names, a stricter `Get-SourceProblem`, and `.planning/` handling).

## Fixed Issues

### WR-01: lint-wiki accepts a `Test` line that is not a backticked key and never checks it against the code
**Files modified:** `scripts/lint-wiki.ps1`, `scripts/fixtures/lint-wiki/bad-test-line-no-backticks/`, `scripts/fixtures/lint-wiki/bad-test-line-second-key-missing/`
**Commit:** be23a87
**Applied fix:** A non-empty `Test` value with no backticked `Class.Method` is now an error; every backticked key on the line is queued for the test-link check, not only the first. Two fixtures added.
**Status:** fixed: requires human verification (lint logic)

### WR-02: A single-line `[Fact] public ...` contract test evades the Behavior/Slice trait rule
**Files modified:** `scripts/lint-wiki.ps1`, `scripts/fixtures/lint-wiki/bad-single-line-fact-no-traits/`, `scripts/fixtures/lint-wiki/good-single-line-fact/`
**Commit:** d7ea7bc
**Applied fix:** After the attribute scan, leading `[...]` groups are stripped and the remainder falls through to the class and method rules when it holds a declaration. A bad and a good fixture were added.
**Status:** fixed: requires human verification (lint logic)

### WR-03: The skip gate does not constrain `platform:` reasons or tie `decision:` skips to a Decision trait
**Files modified:** `scripts/check-test-skips.ps1`, `scripts/test-vocabulary.psd1`, `scripts/fixtures/check-test-skips/` (good-decision-skip updated; bad-decision-not-tagged and bad-platform-unknown-capability added)
**Commit:** b9cd560
**Applied fix:** `PlatformCapabilities` added to the vocabulary (symlink, junction, deny-acl, file-lock, cloud-placeholder, known-folder) and `platform: <capability> ...` is required. A decision skip must name a method whose contract Decision traits are exactly the skipped IDs (parsed from `-ContractsDir`, default `tests/SavegameBunker.Acceptance/Contracts`). Checked against the real contracts with a crafted TRX: correct pairs accepted, a wrong pair rejected.
**Status:** fixed: requires human verification (gate logic). Limitation: the match is by method name only, and a Decision trait split over a multi-line attribute is not seen.

### WR-04: The skip gate passes when the V1 project produced zero results
**Files modified:** `scripts/check-test-skips.ps1`, `.github/workflows/test.yml`, `scripts/fixtures/check-test-skips/bad-v1-below-minimum/`, `scripts/fixtures/check-test-skips/good-v1-minimum/`
**Commit:** ff21dec
**Applied fix:** New `-MinV1Results` parameter (script default 0 so the existing fixtures keep their meaning); the workflow passes `-MinV1Results 1`.
**Status:** fixed

### WR-05: `hashFiles` guard lets a change that removes or renames the gate pass silently
**Files modified:** `.github/workflows/test.yml`
**Commit:** e867168
**Applied fix:** A new step fails the job when the script is missing and the ref (or PR head) is `dev/refactoring`; the hashFiles guard stays for hotfix branches off main.
**Status:** fixed: requires human verification (workflow condition, not run on GitHub)

### WR-06: wiki-lint path filter misses files the lint reads and links to
**Files modified:** `.github/workflows/wiki-lint.yml`
**Commit:** eef8bfe
**Applied fix:** Both `paths:` lists now cover `docs/**`, `SPEC.md`, `CLAUDE.md`, `README.md`, `CHANGELOG.md`, `src/**` and `.planning/**` (the last because WR-16 makes the lint check `.planning/` sources for existence).
**Status:** fixed

### WR-07: Both workflows lack `timeout-minutes` and `concurrency`
**Files modified:** `.github/workflows/test.yml`, `.github/workflows/wiki-lint.yml`
**Commit:** c14bba3
**Applied fix:** `timeout-minutes` 30 (test) and 10 (wiki-lint); concurrency groups with cancel-in-progress. Deviation from the review: `github.event_name` is the caller's event inside a `workflow_call`, so it cannot detect a call. `test.yml` uses group `test-<ref>` (distinct from release.yml's `release-<ref>`, which would otherwise deadlock the callee on its caller) and cancels only when `github.ref_type == 'branch'`, so a tag (release) run is never cancelled.
**Status:** fixed: requires human verification (workflow semantics, not run on GitHub)

### WR-08: `RobustnessContract.cs` contains a literal NUL byte, so git treats it as binary
**Files modified:** `tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs`
**Commit:** 23cdeb3
**Applied fix:** The raw 0x00 byte replaced with the `"\0"` escape (same string value). The file is text for git again (the WR-14 diff shows as a normal diff).
**Status:** fixed

### WR-09: `CreateJunction` reads stdout before waiting, so its 15-second timeout cannot fire
**Files modified:** `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs`
**Commit:** 60cc1af
**Applied fix:** Both pipes are read with `ReadToEndAsync`, `WaitForExit(15_000)` runs first, the process tree is killed on timeout, then `Task.WaitAll` collects the text.
**Status:** fixed

### WR-10: Layout-generator confinement is lexical only and accepts any `sbk-*` folder
**Files modified:** `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs`, `tests/SavegameBunker.Acceptance/LayoutSelfTests/LayoutGeneratorSelfTests.cs`
**Commit:** 5d7c5eb
**Applied fix:** `EnsureInsideTestRoot` now walks from the path up to its `sbk-*` folder and refuses any existing reparse point. Self-test added (a junction to another TempRoot is refused by `EmptySubfolders` and `DenyRead`). The V1 suite (347 passed) confirms no contract builds a layout through a link.
**Status:** fixed: requires human verification. Not done: the other half of the finding (tying the path to the caller's own `TempRoot`, so another run's `sbk-*` folder is refused) needs a signature change on every generator and caller, which was left out of scope.

### WR-11: `SweepStale` deletes any `sbk-*` folder, and a self-test runs it on the real temp folder
**Files modified:** `tests/SavegameBunker.Acceptance/World/TempRoot.cs`, `tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs`, `docs/wiki/concepts/layout-generators.md`
**Commit:** 165cbf6
**Applied fix:** Only folders named exactly `sbk-` plus 8 lower-case hex digits are candidates. An internal `SweepStale(string temp, TimeSpan)` overload lets the self-test sweep a scratch folder it created, so it no longer runs over the machine's real temp path; the test now also proves a `sbk-notes` lookalike survives. The wiki concept page was updated to match (and for WR-10).
**Status:** fixed

### WR-12: `A_probe_leaves_nothing_behind` is order-dependent and usually vacuous
**Files modified:** `tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs`, `tests/SavegameBunker.Acceptance/LayoutSelfTests/LayoutGeneratorSelfTests.cs`
**Commit:** 57ebec1
**Applied fix:** `Capabilities.RunAllUncached(dir)` runs every probe body without the cache; the self-test calls it, so the cleanup guarantee is checked on every run.
**Status:** fixed

### WR-13: Paths contracts fail hard, instead of skipping, on machines with relocated or missing known folders
**Files modified:** `tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs`
**Commit:** f58eb28
**Applied fix:** `RequireDocuments` and `RequireSavedGames` skip with `platform: known-folder ...` when the folder is null; BHV-PATHS-024 and 025 skip the same way when the folder lies outside the user profile. The `known-folder` capability is in the WR-03 vocabulary.
**Status:** fixed

### WR-14: BHV-ROBUST-019 only detects a write outside the root, it does not confine or clean it
**Files modified:** `tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs`
**Commit:** 2f1effe
**Applied fix:** Assertions sit in a `try`; a drive-relative file that did not exist before must still not exist (instead of comparing timestamps), and a `finally` deletes it if a regression created it.
**Status:** fixed

### WR-15: `V1Driver.BackupAsync` maps every unusable backup root to `BackupRootUnavailable` and discards v1's own text
**Files modified:** `tests/SavegameBunker.Acceptance.V1/V1Driver.cs`
**Commit:** 6933235
**Applied fix:** `LoadGameAsync` maps v1's backup-root error through `PathRules`, so unfamiliar text throws `UnmappedV1MessageException` for backup, listing, size, status and restore alike (the review's second option). No new `BackupFailureCode` was added, because that changes the shared contract surface.
**Status:** fixed: requires human verification

### WR-16: `sources:` forms are prefix matches with no existence check
**Files modified:** `scripts/lint-wiki.ps1`, `scripts/fixtures/lint-wiki/bad-source-bad-hash/`, `scripts/fixtures/lint-wiki/bad-source-missing-file/`, `scripts/fixtures/lint-wiki/good-sources-existing/`
**Commit:** aa87f12
**Applied fix:** Forms are anchored; repository-document and `.planning/` sources must exist, `../sources/` links must resolve, and a hash source must pass `git cat-file -e <hash>^{commit}` (an optional trailing description is allowed, matching existing pages). The whole real wiki still lints with 0 errors.
**Status:** fixed: requires human verification (lint logic)

### WR-17: A relative link written as a Windows drive path bypasses the "leaves the repository" rule
**Files modified:** `scripts/lint-wiki.ps1`, `scripts/fixtures/lint-wiki/bad-link-drive-path/`, `scripts/fixtures/lint-wiki/good-external-links/`
**Commit:** 551934c
**Applied fix:** A link starting with `X:\` or `X:/` is reported as leaving the repository; schemes now need at least two characters. The scheme match stays case-insensitive so `HTTPS://` links still pass (covered by a good fixture), a small deviation from the review's `-cmatch`.
**Status:** fixed

### IN-01: Skip-gate details: `pending:` slice pattern is unanchored and reasons are echoed into workflow commands
**Files modified:** `scripts/check-test-skips.ps1`, `scripts/fixtures/check-test-skips/bad-pending-slice-not-anchored/`, `scripts/fixtures/check-test-skips/bad-pending-missing-op/`, `scripts/fixtures/check-test-skips/bad-reason-multiline/`
**Commit:** 90f8a46
**Applied fix:** A `pending:` reason must now match `^pending: slice=(\w+) op=\w+$` (case-sensitive); the skip reason is trimmed and CR/LF are collapsed to one space before any rule or print, so a multi-line reason stays on one log line and cannot start a second `::command`. Three fixtures added (slice text in the wrong place, missing `op=`, multi-line reason).
**Status:** fixed: requires human verification (gate logic)

### IN-02: Several lint enum checks are case-insensitive and `last_verified` accepts future dates
**Files modified:** `scripts/lint-wiki.ps1`, `scripts/fixtures/lint-wiki/bad-type-enum-case/`, `scripts/fixtures/lint-wiki/bad-status-enum-case/`, `scripts/fixtures/lint-wiki/bad-applies-to-enum-case/`, `scripts/fixtures/lint-wiki/good-last-verified-future-warns/`
**Commit:** 8e5fb51
**Applied fix:** `type`, `status` and `applies_to` use `-cnotin`. A `last_verified` date more than one day after today (UTC) is a warning; the day of slack, a deviation from the review's plain `-gt $today`, keeps a local date ahead of UTC from warning. The real wiki already linted clean under the stricter rules, so no wiki page needed correcting. Four fixtures added.
**Status:** fixed: requires human verification (lint logic)

### IN-03: A page counts as indexed when `index.md` links it from a code fence or inline code
**Files modified:** `scripts/lint-wiki.ps1`, `scripts/fixtures/lint-wiki/bad-index-link-in-code/`
**Commit:** 08f06ab
**Applied fix:** The index scan now reads `index.md` line by line and skips fenced blocks and inline code spans before collecting links, the same stripping the body scan uses. One fixture added (a page linked only from a fence and from backticks is reported as not linked).
**Status:** fixed: requires human verification (lint logic)

### IN-04: Comment in `ContractCompletenessTests` contradicts the code
**Files modified:** `tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs`
**Commit:** 90936f7
**Applied fix:** The comment now says why xUnit never runs the samples: the public ones are abstract and their `_V1` subclasses are internal. The first option of the review (reword), so no type changed visibility.
**Status:** fixed

### IN-05: A few assertions pass when the behaviour under test did not happen
**Files modified:** `tests/SavegameBunker.Acceptance/Contracts/StatusContract.cs`, `tests/SavegameBunker.Acceptance/Contracts/BackupContract.cs`, `docs/wiki/behaviors/status-comparison.md`, `docs/wiki/behaviors/backup-archive.md`
**Commit:** cf3c78e
**Applied fix:** BHV-STATUS-004: a span is required (non-null and not negative) for a "changed since backup" verdict and must be null for every other verdict. v1 reports this scenario as a partial-backup verdict with no span, so the review's "require Elapsed to have a value" would have failed on v1; the kind-dependent form closes the vacuous case instead. BHV-BACKUP-013: the refusal branch now requires a failure outcome and no second archive. BHV-BACKUP-022: the added archive must not carry the plain timestamp name, so a backup that never met the filled names no longer passes (a backup slower than two seconds now fails instead of passing silently). The three BHV entries state the stricter assertion. Not changed: BHV-BACKUP-111 (`BackupLayoutContract.cs`), which the review names but gives no fix for; its "at least 4 reports for 5 MB" bound is left as is. Verified with the StatusContract, BackupContract and ContractCompleteness tests on v1 (89 passed, 2 skipped, 0 failed).
**Status:** fixed: requires human verification (assertion logic)

### IN-06: Generality without instantiation: `LayoutGenerator.TransientSharingViolation`
**Files modified:** `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs`, `docs/wiki/concepts/layout-generators.md`
**Commit:** 2835105
**Applied fix:** Per owner guidance the generator is kept, not deleted. `layout-generators.md` records it as kept for UD-3 (later retry work), in the layout table row and as a Known gaps entry. The `CancellationTokenSource` is now disposed in the hold's release callback (after `Cancel`, with the token captured beforehand) and the event is disposed by the worker thread once it has released the hold. Both self-tests of the generator pass.
**Status:** fixed: requires human verification (this is a necessity finding resolved as "keep", and the dispose ordering is concurrency-sensitive)

### IN-07: `check-returns-merged.ps1` compares by substring and by "anywhere in the file"
**Files modified:** `.planning/phases/01-knowledge-capture/check-returns-merged.ps1`
**Commit:** 0af0e8d
**Applied fix:** An Invariant link ID is matched as a whole token, so `BHV-RESTORE-04` is no longer satisfied by `BHV-RESTORE-040`. An Index bullet must now be a line of the `## <folder>` section of `index.md` it names; a missing section is its own finding. Log headings are still looked up anywhere in `log.md`, which has no folder sections. All four mergers still pass (`-Merger 01-08`, `01-17`, `01-18`, `01-21`: 0 unmerged); a renamed index heading was confirmed to produce findings.
**Status:** fixed: requires human verification (verification script logic)

---

_Fixed: 2026-12-09_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 2_
