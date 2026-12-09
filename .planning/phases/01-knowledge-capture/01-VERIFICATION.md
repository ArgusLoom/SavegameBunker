---
phase: 01-knowledge-capture
verified: 2026-12-09T14:05:00Z
status: passed
score: 5/5 must-haves verified
covered_files:
  - .gitattributes
  - .github/workflows/test.yml
  - .github/workflows/wiki-lint.yml
  - .planning/phases/01-knowledge-capture/01-01-PLAN.md
  - .planning/phases/01-knowledge-capture/01-01-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-02-PLAN.md
  - .planning/phases/01-knowledge-capture/01-02-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-03-PLAN.md
  - .planning/phases/01-knowledge-capture/01-03-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-04-PLAN.md
  - .planning/phases/01-knowledge-capture/01-04-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-05-PLAN.md
  - .planning/phases/01-knowledge-capture/01-05-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-06-PLAN.md
  - .planning/phases/01-knowledge-capture/01-06-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-07-PLAN.md
  - .planning/phases/01-knowledge-capture/01-07-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-08-PLAN.md
  - .planning/phases/01-knowledge-capture/01-08-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-09-PLAN.md
  - .planning/phases/01-knowledge-capture/01-09-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-10-PLAN.md
  - .planning/phases/01-knowledge-capture/01-10-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-11-PLAN.md
  - .planning/phases/01-knowledge-capture/01-11-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-12-PLAN.md
  - .planning/phases/01-knowledge-capture/01-12-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-13-PLAN.md
  - .planning/phases/01-knowledge-capture/01-13-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-14-PLAN.md
  - .planning/phases/01-knowledge-capture/01-14-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-15-PLAN.md
  - .planning/phases/01-knowledge-capture/01-15-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-16-PLAN.md
  - .planning/phases/01-knowledge-capture/01-16-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-17-PLAN.md
  - .planning/phases/01-knowledge-capture/01-17-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-18-PLAN.md
  - .planning/phases/01-knowledge-capture/01-18-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-19-PLAN.md
  - .planning/phases/01-knowledge-capture/01-19-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-20-PLAN.md
  - .planning/phases/01-knowledge-capture/01-20-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-21-PLAN.md
  - .planning/phases/01-knowledge-capture/01-21-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-22-PLAN.md
  - .planning/phases/01-knowledge-capture/01-22-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-23-PLAN.md
  - .planning/phases/01-knowledge-capture/01-23-SUMMARY.md
  - .planning/phases/01-knowledge-capture/01-24-PLAN.md
  - .planning/phases/01-knowledge-capture/01-24-SUMMARY.md
  - docs/wiki/behaviors/backup-archive.md
  - docs/wiki/behaviors/feature-inventory.md
  - docs/wiki/behaviors/path-resolution.md
  - docs/wiki/behaviors/status-comparison.md
  - docs/wiki/behaviors/ui-acceptance-script.md
  - docs/wiki/behaviors/unmapped-v1-tests.md
  - docs/wiki/behaviors/v1-baseline.md
  - docs/wiki/concepts/layout-generators.md
  - docs/wiki/index.md
  - docs/wiki/invariants/no-registry.md
  - docs/wiki/log.md
  - scripts/check-test-skips.ps1
  - scripts/inventory-v1-tests.ps1
  - scripts/lint-wiki.ps1
  - scripts/skip-allowance.json
  - scripts/test-scripts.ps1
  - scripts/test-vocabulary.psd1
  - tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs
  - tests/SavegameBunker.Acceptance.V1/V1Driver.cs
  - tests/SavegameBunker.Acceptance.V1/V1MessageMap.cs
  - tests/SavegameBunker.Acceptance/Contracts/BackupContract.cs
  - tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs
  - tests/SavegameBunker.Acceptance/Contracts/StatusContract.cs
  - tests/SavegameBunker.Acceptance/Driver/IEngineDriver.cs
  - tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs
  - tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs
  - tests/SavegameBunker.Acceptance/World/TempRoot.cs
covered_digest: "v4:sha256:9b3a76576ae0186d0f62617c4a12cb58486c1f578c9260392ddf25179f679a80"
behavior_unverified: 0
overrides_applied: 0
re_verification:
  previous_status: passed
  previous_score: 5/5
  gaps_closed: []
  gaps_remaining: []
  regressions: []
---

# Phase 1: Knowledge capture Verification Report

**Phase Goal:** Everything v1 knows and everything needed to prove it is captured as a wiki and an executable acceptance suite proven green against v1 at `v1.0.2`, before any v1 code moves or any v2 code exists
**Verified:** 2026-12-09T14:05:00Z
**Status:** passed
**Re-verification:** Yes. The earlier report went stale when 28 review fixes changed covered files. Every claim below was
re-checked against the current tree (`dev/refactoring` at `b8077dc`, working tree clean apart from the untracked
`.claude/`). No result was copied forward.

## Goal Achievement

### Observable Truths (ROADMAP success criteria)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | Wiki lint runs clean in CI on `ubuntu-latest` for `docs/wiki/` and `tests/` changes; every behaviour ID resolves, no test names an unknown ID, every claim cites `@v1.0.2`, a commit or a document (KNOW-01, KNOW-02) | VERIFIED | `pwsh scripts/lint-wiki.ps1 -ExitGate on`: 0 errors, 1 warning (empty `verified_by` on `invariants/no-registry.md`). `ExitGatePassed = $true` in `scripts/test-vocabulary.psd1:17`. `pwsh scripts/test-scripts.ps1`: 64 passed, 0 failed, including `bad-*` fixtures (unknown ID, double claim, broken link, bad citation) and the new WR-02 fixtures (`bad-trait-first-*`, `good-trait-first-fact`). `wiki-lint.yml` runs on `ubuntu-latest`; its path filters cover `docs/**` and `tests/**`. `gh run list`: wiki-lint success on `b8077dc` (run 48306058292). All 70 wiki pages with a `status:` field read `stable` (the four former drafts are stable now); `log.md` carries no status by design. |
| 2 | Acceptance suite passes completely against `V1Driver` on Windows; decision-changed tests tagged and skipped there; no test touches a v1/v2 class; `V1Driver` derives outcomes from result fields and filesystem state, and its message map fails on unknown text, mapping reviewed (KNOW-03, KNOW-04, KNOW-05) | VERIFIED | `dotnet test SavegameBunker.sln -c Release --logger trx`, run by me: `Acceptance` 54 passed / 3 skipped (57), `Acceptance.V1` 348 passed / 25 skipped (373), v1 `Tests` 782 passed, 0 failed anywhere; the intermittent `MainViewModelBusyTests` test did not fail, so no re-run was needed. Skip reasons read from the TRX: 22 `decision:`, 5 `platform: symlink`, 1 `platform: cloud-placeholder`; no `pending:`. `Acceptance.csproj` has no `ProjectReference`; the only `ProjectReference`s of `Acceptance.V1` are `src/SavegameBunker` and `Acceptance`; `SavegameBunker.Services/ViewModels/Models` appear only in `V1Driver*.cs`. `V1MessageMap.Map` throws `UnmappedV1MessageException` for no match and for more than one match (`V1MessageMap.cs:61,67`). `concepts/v1-driver-mapping.md` holds the reviewed per-message rows. Decision traits present: OD1, 8, 13, 15, 17, 20. |
| 3 | Full v1 test inventory at `v1.0.2` and results recorded; every v1 test not ported listed with a reason in `unmapped-v1-tests.md` (KNOW-06) | VERIFIED | `v1-baseline.md` records 676 methods / 782 results, all passed; the live v1 run reproduces 782/782. I ran `scripts/inventory-v1-tests.ps1` (676 keys) and searched all of `docs/wiki` for each key or its `Class.*` row: 0 unaccounted. `unmapped-v1-tests.md` has 46 class sections (equal to the 46 classes of the inventory), every one `Status: ingested`; the 48 text hits on `Status: ingested` are two lines of prose that explain the status. |
| 4 | Fixture corpus committed with fixtures binary in `.gitattributes` before the first one; every layout generator builds its layout or skips with a `platform:` reason; pending-skip gate fails on `pending:` beyond allowance and on unknown prefixes (KNOW-07, KNOW-08, KNOW-09) | VERIFIED | `.gitattributes` commit `baf771c` (2026-12-08 09:13) precedes the first fixture commit `9b57a7a` (10:04); rule `tests/SavegameBunker.Acceptance/Fixtures/** -text` is present. Corpus: `archives/v1`, `archives/crafted`, 5 catalogs (`comments`, `empty-games`, `forward-slashes`, `malformed`, `trailing-commas`), `fixtures.sha256`. `pwsh scripts/check-test-skips.ps1 -ResultsDir <my trx dir> -AllowanceFile scripts/skip-allowance.json -MinV1Results 1`: "1212 result(s), 1184 passed, 28 skipped, 0 failed", exit 0; allowance is `{ "pendingAllowedSlices": [] }`. The gate's reject paths are covered by `bad-*` fixtures inside the 64 passing script self-tests. `test.yml` runs the gate with `-MinV1Results 1` and has a require-script guard (`test.yml:71-81`). CI `test` on `b8077dc`: success (run 48306058436). |
| 5 | Every user-visible v1 function in `feature-inventory.md` (High Contrast, screen-reader, Alt access keys marked deferred) and linked from the wiki; the v2 UI acceptance script covers each, by function not control position (KNOW-10) | VERIFIED | `feature-inventory.md`: 46 `FI-` rows; FI-044/045/046 are `deferred (2026-12-07)`. `ui-acceptance-script.md` references 43 distinct FI IDs, the 43 active rows (lint checks both directions under the exit gate and passes); 56 `UIA-` mentions; its rules say steps never name "where a control sits". |

**Score:** 5/5 truths verified (0 present, behavior-unverified)

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `docs/wiki/` (index, about, log, invariants 9, behaviors 22, concepts 9, pitfalls 13, cases 8, sources 6) | Wiki per schema | VERIFIED | Lint clean at the exit gate; `about.md` carries the schema (the retired `.planning/WIKI-SCHEMA.md` is gone, CLAUDE.md "The Wiki" replaces it) |
| `scripts/lint-wiki.ps1`, `check-test-skips.ps1`, `inventory-v1-tests.ps1`, `test-scripts.ps1`, `test-vocabulary.psd1`, `skip-allowance.json` | Gates | VERIFIED | Run by me, all exit 0 (under `pwsh`; Windows PowerShell 5.1 cannot parse the `?.` operator, and CI uses `pwsh`) |
| `tests/SavegameBunker.Acceptance` (net10.0, `xunit.v3.mtp-off` 4.0.4) | Neutral contracts, drivers, layouts, fixtures | VERIFIED | No project reference; 259 `Trait("Behavior"` lines; `ContractCompletenessTests` guards the `_V1` pairing |
| `tests/SavegameBunker.Acceptance.V1` (net10.0-windows) | `V1Driver` plus `_V1` contract subclasses | VERIFIED | Runs 373 results; `ContractCompletenessTests` now also rejects a non-public `_V1` subclass (WR-01) |
| `tests/SavegameBunker.FixtureGen` | Fixture generator | VERIFIED | Present; integrity covered by `fixtures.sha256` |
| `.github/workflows/test.yml`, `wiki-lint.yml` | CI | VERIFIED | Both green on `b8077dc` |
| v1 untouched | Only the `InternalsVisibleTo` line | VERIFIED | `git diff --numstat v1.0.2 -- src tests/SavegameBunker.Tests`: one line, `+<InternalsVisibleTo Include="SavegameBunker.Acceptance.V1" />` in `src/SavegameBunker/SavegameBunker.csproj`; tag `v1.0.2` still resolves to commit `2eebb47`; no `legacy/` directory and no v2 project (`src/` holds only `SavegameBunker/`) |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| `*_V1` contract subclasses | `V1Driver` | `CreateDriver()` | WIRED | 373 V1 results execute through it; `ContractCompletenessTests` fails on a missing or non-public subclass |
| `V1Driver.*` | `V1MessageMap` rules | `MessageRule` tables per slice | WIRED | `V1Driver.Backup/Catalog/Paths/Restore/Status.cs` use the map; `Scan` has no prose failures |
| Contract tests | wiki BHV IDs | `[Trait("Behavior")]` | WIRED | Lint resolves both directions at the exit gate; the lint scan now also sees a `Trait` placed before `Fact`/`Theory` (WR-02) |
| Decision-tagged tests | skip gate | `[Trait("Decision","ODn")]` plus `DecisionSkipReason` | WIRED | 22 `decision:` skips in the live TRX, all accepted by the gate |
| trx files | `check-test-skips.ps1` | `test.yml` pending-skip gate step | WIRED | My run on the live TRX: 1212 results, 0 failed |
| `TempRoot.Create` | `SweepOnce` stale sweep | called once per process (WR-03) | WIRED | Covered by `TempRootSelfTests`; part of the green 54 + 3 Acceptance run |

### Data-Flow Trace (Level 4)

Not applicable: the phase produces test infrastructure and documentation, no rendered dynamic data. The driver's
outcome derivation (exceptions, `Cancelled`, result fields, filesystem state, then the map) runs against real v1
services in the 348 passing V1 tests.

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Full suite green | `dotnet test SavegameBunker.sln -c Release --logger trx` | 54+348+782 passed, 28 skipped, 0 failed | PASS |
| Skip gate on that run | `pwsh scripts/check-test-skips.ps1 ... -MinV1Results 1` | 1212 results, 0 failed, exit 0 | PASS |
| Lint, exit gate on | `pwsh scripts/lint-wiki.ps1 -ExitGate on` | 0 errors, 1 warning, exit 0 | PASS |
| Script self-tests | `pwsh scripts/test-scripts.ps1` | 64 passed, 0 failed | PASS |
| Every v1 test accounted for | inventory keys (676) versus wiki text | 0 unaccounted | PASS |
| v1 untouched | `git diff --numstat v1.0.2 -- src tests/SavegameBunker.Tests` | 1 line added, 0 removed | PASS |

### Probe Execution

SKIPPED: the phase declares no `probe-*.sh` probes.

### Requirements Coverage

All ten IDs appear in the `requirements:` frontmatter of the 24 PLAN files and in REQUIREMENTS.md, each marked `[x]` and
traced to Phase 1 as Complete. REQUIREMENTS.md maps no other ID to Phase 1, so there is no orphaned requirement.

| Requirement | Source Plans | Description | Status | Evidence |
|-------------|--------------|-------------|--------|----------|
| KNOW-01 | 01-04, 01-06, 01-08, 01-12, 01-16..01-19, 01-21, 01-22, 01-24 | Wiki per schema, every claim cited | SATISFIED | Truth 1. REQUIREMENTS text still names `.planning/WIKI-SCHEMA.md`; the schema now lives in `docs/wiki/about.md` (see Advisory 4) |
| KNOW-02 | 01-04, 01-21, 01-22, 01-23 | Lint in CI on `ubuntu-latest`, fails on unresolved or unknown ID | SATISFIED | Truth 1; `wiki-lint.yml`; `bad-*` self-tests |
| KNOW-03 | 01-01, 01-02, 01-14, 01-21 | Acceptance projects, slice-interface drivers | SATISFIED | Truth 2 |
| KNOW-04 | 01-01, 01-02, 01-04, 01-08..01-11, 01-13..01-15, 01-20, 01-21 | Engine tests ported with BHV trait, pass on V1Driver, decision tests skipped | SATISFIED | Truths 2 and 3 |
| KNOW-05 | 01-02, 01-08, 01-09, 01-10, 01-14, 01-15, 01-20, 01-21 | Known-message map, reviewed against v1 | SATISFIED | `V1MessageMap`, `v1-driver-mapping.md` |
| KNOW-06 | 01-01, 01-04, 01-05, 01-08..01-11, 01-13..01-16, 01-18, 01-20, 01-21 | Inventory recorded, unported tests listed | SATISFIED | Truth 3 |
| KNOW-07 | 01-01, 01-07, 01-20, 01-21 | Static fixture corpus, `.gitattributes` first | SATISFIED | Truth 4 |
| KNOW-08 | 01-03, 01-10, 01-13, 01-14, 01-21 | Layout generators and capability probes | SATISFIED | Truth 4; 6 `platform:` skips on this machine |
| KNOW-09 | 01-05, 01-21, 01-22, 01-23 | Pending-skip gate | SATISFIED | Truth 4 |
| KNOW-10 | 01-04, 01-12, 01-16, 01-18, 01-21 | Feature inventory and UI acceptance script | SATISFIED | Truth 5 |

### Anti-Patterns Found

None blocking. `TBD`/`FIXME`/`XXX`/`TODO`/`HACK` grep over `tests/SavegameBunker.Acceptance`, `Acceptance.V1`,
`FixtureGen`, `scripts` (excluding lint fixtures), `docs/wiki` and `.github`: no hits.

### Advisory (not blocking)

| # | Finding | Why advisory |
|---|---------|--------------|
| 1 | `docs/wiki/invariants/no-registry.md` has an empty `verified_by` (the one standing lint warning). The page now records that ARCH-04 (Phase 2) will ban `Microsoft.Win32.Registry` and `RegistryKey` through BannedApiAnalyzers, which is the planned verifying check | Lint classifies it a warning; waits for Phase 2; REQUIREMENTS.md ARCH-04 carries the ban |
| 2 | Review fixes WR-03 (six-hour stale-sweep threshold) and WR-04 (relative-path guard on a machine with a redirected profile) were flagged by the fixer as wanting human confirmation. The final deep review (3rd iteration, 0 findings) checked both by reading and found no defect; this machine cannot reproduce a redirected profile | Reviewer-suggested tuning, not a phase truth; the guard only ever turns a failure into a gate-accepted `platform: known-folder` skip |
| 3 | Review IN-01..IN-07 remain open by owner decision (`01-REVIEW-DISPOSITION.md`); all 17 warnings WR-01..WR-17 are `fixed` | Info level, outside fix scope |
| 4 | KNOW-01 in REQUIREMENTS.md still names `.planning/WIKI-SCHEMA.md`, which was retired in favour of `docs/wiki/about.md` and CLAUDE.md "The Wiki" | The intent (a schema-conformant wiki, lint-enforced) holds; a wording touch-up of the requirement is housekeeping |
| 5 | On a machine without the symlink privilege 5 V1 tests skip with `platform: symlink ...`; CI on `windows-latest` runs them | Skips carry a valid `platform:` reason, as the criterion allows |
| 6 | The v1 test `MainViewModelBusyTests.Two_overlapping_row_backups_keep_the_window_gated_until_the_last_one_finishes` is a known intermittent (recorded in STATE.md); it passed in this run | v1 code is frozen at `v1.0.2` by the phase's own rule |

### Human Verification Required

None open. The owner sign-off for plan 01-21 Task 3 (V1Driver mapping, UI acceptance script, both CI jobs) was
recorded on 2026-12-09. Running the manual UI acceptance script itself is Phase 9 scope, not a Phase 1 truth.

### Gaps Summary

No gaps. Every ROADMAP success criterion and all ten KNOW requirements are backed by code or documents that exist, are
wired, and were re-run in this verification after the review fixes. Phase 1 gates Phase 2 correctly: v1 source differs
from `v1.0.2` by one `InternalsVisibleTo` line, and no `legacy/` directory or v2 project exists.

---

_Verified: 2026-12-09T14:05:00Z_
_Verifier: Claude (gsd-verifier)_
