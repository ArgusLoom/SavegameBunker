---
phase: 01-knowledge-capture
fixed_at: 2026-12-09T00:00:00Z
review_path: .planning/phases/01-knowledge-capture/01-REVIEW.md
iteration: 2
findings_in_scope: 4
fixed: 4
skipped: 0
status: all_fixed
---

# Phase 1: Code Review Fix Report

**Fixed at:** 2026-12-09
**Source review:** .planning/phases/01-knowledge-capture/01-REVIEW.md
**Iteration:** 2

**Summary:**
- Findings in scope: 4
- Fixed: 4
- Skipped: 0

Verification ran in the isolated review-fix worktree (`.claude/worktrees/rf-01-*`), on the commits below, before the fast-forward of `dev/refactoring`: `dotnet build SavegameBunker.sln -warnaserror` (0 warnings, 0 errors), `dotnet test SavegameBunker.sln -c Release` (Acceptance 54 passed / 3 skipped, Acceptance.V1 348 passed / 25 skipped, Tests 782 passed, 0 failed; the intermittent `MainViewModelBusyTests` v1 test did not fail), `scripts/test-scripts.ps1` (64 passed, 0 failed), `scripts/lint-wiki.ps1 -ExitGate on` (0 errors, 1 known warning). The worktree is removed after the fast-forward, so these numbers are reproducible from the main checkout on the same commits.

## Fixed Issues

### WR-01: ContractCompletenessTests accepts a non-public `_V1` subclass, which xUnit never runs, and the gate floor of 1 cannot catch it

**Files modified:** `tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs`
**Commit:** aaa3783
**Applied fix:** `FindProblems` now reports a contract whose only subclass is not publicly visible. It tests `Type.IsVisible`, the same notion xUnit's discovery uses, so a subclass nested in a non-public type is caught as well as a top-level `internal` one. A new sample (`SampleHidden` with an internal `SampleHidden_V1`) and the test `A_contract_whose_only_subclass_is_not_public_is_reported` prove it. The "complete contract has no problems" test now uses the real `ScanContract` / `ScanContract_V1` pair, because a visible sample subclass would itself be discovered and run by xUnit; the unused `SampleFull` types were removed. The optional CI-floor change was not applied: the new check closes the hole at its source. Completeness tests: 7/7 green.

### WR-02: lint-wiki still misses a contract test whose `Trait` attribute comes before `Fact`/`Theory`

**Files modified:** `scripts/lint-wiki.ps1`, `scripts/fixtures/lint-wiki/bad-trait-first-fact-no-behavior/` (new), `scripts/fixtures/lint-wiki/bad-trait-first-group-no-behavior/` (new), `scripts/fixtures/lint-wiki/good-trait-first-fact/` (new)
**Commit:** 5fdd831
**Applied fix:** `IsTest` is now set when `Fact` or `Theory` is an attribute name anywhere on the attribute line, after string literals are blanked so a trait value such as `"Fact"` cannot make a non-test one. Two bad fixtures cover `[Trait(...)] [Fact] public void ...` and `[Trait(...), Fact]` on its own line; a good fixture covers a combined list with both traits plus a helper whose trait value is the word `Fact`. The existing single-line fixtures still pass. Script self-tests: 64 passed, 0 failed. The attempt to run the bad fixtures against the pre-fix script (to show they failed before) was denied by the sandbox, so that part rests on the reviewer's reproduction.

### WR-03: `TempRoot.SweepStale` is never called, so the documented mitigation for T-01-07 does not exist

**Files modified:** `tests/SavegameBunker.Acceptance/World/TempRoot.cs`, `tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs`, `.planning/phases/01-knowledge-capture/01-SECURITY.md`, `docs/wiki/concepts/layout-generators.md`, `docs/wiki/log.md`
**Commit:** 71b5abb
**Applied fix:** `TempRoot.Create` now calls a new `SweepOnce`, which runs `SweepStale` over the temp path once per process with a six-hour threshold. WR-11's name-shape check and the ACL reset are untouched. A failed sweep (`IOException`, `UnauthorizedAccessException`) is swallowed so an unrelated test never fails on it. This is done in `Create` rather than a module initializer so only processes that create roots pay for it. Two self-tests were added: `SweepOnce_sweeps_a_stale_root_on_the_first_call_and_leaves_a_later_one_for_the_next_process` (also checks a two-hour-old root survives) and `Create_runs_the_stale_sweep_once_per_process` (order-independent proof that `Create` is wired to the sweep). The T-01-07 row in `01-SECURITY.md` and the cleanup paragraph in `concepts/layout-generators.md` now describe the wired behaviour; the wiki page's `last_verified` is 2026-12-09 and `log.md` has a `review` entry. Requires human verification of one choice: the six-hour threshold is the reviewer's suggestion, safe against the 30-minute CI timeout but not tuned for a long local run.

### WR-04: BHV-PATHS-017 still fails hard on a machine whose AppData is redirected outside the profile

**Files modified:** `tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs`, `docs/wiki/behaviors/path-resolution.md`, `docs/wiki/log.md`
**Commit:** 6cc59e5
**Applied fix:** `ToTemplate_longest_matching_root_wins_when_two_candidates_both_match` now calls `RequireInsideProfile(driver, appData, "AppData")` instead of the bare `Assert.StartsWith`, so a redirected AppData skips with `platform: known-folder` (a reason the gate already accepts). `RequireInsideProfile` now compares by `Path.GetRelativePath` (skip when the result is rooted or starts with `..`) instead of a string prefix, which also fixes the `Juri2`-inside-`Juri` false positive for the Documents and Saved Games tests that share it. The assertion on a standard layout is unchanged. The BHV-PATHS-017 entry in `behaviors/path-resolution.md` now states the skip, `last_verified` is 2026-12-09 and `log.md` has a `review` entry. Requires human verification of the relative-path guard on a machine with a redirected profile, which this machine cannot reproduce.

---

_Fixed: 2026-12-09_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 2_
