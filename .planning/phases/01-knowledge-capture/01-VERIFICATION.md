---
phase: 01-knowledge-capture
verified: 2026-12-09T12:40:00Z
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
  - docs/wiki/behaviors/feature-inventory.md
  - docs/wiki/behaviors/ui-acceptance-script.md
  - docs/wiki/behaviors/unmapped-v1-tests.md
  - docs/wiki/behaviors/v1-baseline.md
  - docs/wiki/index.md
  - scripts/check-test-skips.ps1
  - scripts/inventory-v1-tests.ps1
  - scripts/lint-wiki.ps1
  - scripts/skip-allowance.json
  - scripts/test-vocabulary.psd1
  - tests/SavegameBunker.Acceptance.V1/V1Driver.cs
  - tests/SavegameBunker.Acceptance.V1/V1MessageMap.cs
  - tests/SavegameBunker.Acceptance/Driver/IEngineDriver.cs
  - tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs
covered_digest: "v4:sha256:3694ac6b03b567b536bfe7a25b504af35db0416087c3144753b9a5866ed4fab4"
behavior_unverified: 0
overrides_applied: 0
re_verification: null
---

# Phase 1: Knowledge capture Verification Report

**Phase Goal:** Everything v1 knows and everything needed to prove it is captured as a wiki and an executable acceptance suite proven green against v1 at `v1.0.2`, before any v1 code moves or any v2 code exists
**Verified:** 2026-12-09
**Status:** passed
**Re-verification:** No, initial verification

## Goal Achievement

Verified by running the checks myself on `dev/refactoring` (working tree clean at start), not from the
SUMMARY files.

### Observable Truths (ROADMAP success criteria)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | Wiki lint runs clean in CI on `ubuntu-latest` for `docs/wiki/` and `tests/` changes; every behaviour ID resolves, no test names an unknown ID, every claim cites `@v1.0.2`, a commit or a document (KNOW-01, KNOW-02) | VERIFIED | `pwsh scripts/lint-wiki.ps1 -ExitGate on` and the default run: 0 errors, 1 warning. `ExitGatePassed = $true` in `scripts/test-vocabulary.psd1`, so CI enforces the exit-gate rules. `wiki-lint.yml` runs on `ubuntu-latest`, paths include `docs/**` and `tests/**`, fetches tags. 53/53 script self-tests pass, including `bad-*` fixtures for unknown ID, double claim, broken link, missing test, bad citation. `gh run`: wiki-lint success on `48289358961`. |
| 2 | Acceptance suite passes completely against `V1Driver` on Windows; decision-changed tests tagged and skipped there; no test touches a v1/v2 class; `V1Driver` derives outcomes from result fields and filesystem state, and its message map fails on unknown text, mapping reviewed (KNOW-03, KNOW-04, KNOW-05) | VERIFIED | `dotnet test SavegameBunker.sln -c Release`, run by me: Acceptance 52 passed / 3 skipped, Acceptance.V1 347 passed / 25 skipped, v1 Tests 782 passed, 0 failed. Skips are all `decision:ODn` (21) or `platform:` (6: 5 symlink privilege, 1 cloud placeholder); the skip gate re-parsed the trx: 1209 results, 0 failed. `Acceptance` has no `ProjectReference`; `Acceptance.V1` contract classes only subclass the neutral contracts (`new V1Driver()`); `SavegameBunker.Services/ViewModels` are referenced only in `V1Driver*.cs`. `V1MessageMap.Map` throws `UnmappedV1MessageException` on null, empty, no match or more than one match (ordinal / whole-string match). `docs/wiki/concepts/v1-driver-mapping.md` holds one reviewed row per message-producing v1 line, each citing `path#Lx@v1.0.2`. `NeedsBackup` and the other pure rules are ported (`StatusContract`, BHV-STATUS-032). CI run `48289359171`: same suite green, 350 passed / 22 skipped in V1 (symlink tests run there). |
| 3 | Full v1 test inventory at `v1.0.2` and results recorded; every v1 test not ported listed with a reason in `unmapped-v1-tests.md` (KNOW-06) | VERIFIED | `docs/wiki/behaviors/v1-baseline.md` records 676 methods / 782 results, all passed. Independent check: I ran `scripts/inventory-v1-tests.ps1` (676 keys) and searched the whole wiki for each key or its `Class.*` row: 0 unaccounted. `unmapped-v1-tests.md` has 46 class sections, all `Status: ingested`, each with a reason prefix. The v1 project still runs 782/782 green. |
| 4 | Fixture corpus committed with fixtures binary in `.gitattributes` before the first one; every layout generator builds its layout or skips with a `platform:` reason; pending-skip gate fails on `pending:` beyond allowance and on unknown prefixes (KNOW-07, KNOW-08, KNOW-09) | VERIFIED | `.gitattributes` commit `baf771c` precedes the first fixture commit `9b57a7a`; rule `tests/SavegameBunker.Acceptance/Fixtures/** -text` sits below `*.json`/`*.md`. Corpus: 6 v1 archives (plain, partial, pre-restore, collision a/b, renamed-by-user), 4 crafted (case-pair, nfc-nfd, hostile-names, empty), 5 catalogs, `fixtures.sha256`; `FixtureIntegrityTests` asserts the name corpus `CON, a., "a ", C:x, ..\x, a:b`. `LayoutGenerator` has Junction, FileSymlink, LinkedSaveFolder, LockedFile, TransientSharingViolation, DenyReadSubfolderOnly, EmptySubfolders, Overlap, CloudPlaceholder, backed by `Capabilities` probes (symlink, junction, deny-acl, file-lock, cloud-placeholder). `check-test-skips.ps1` with `skip-allowance.json` (`pendingAllowedSlices: []`): 1209 results, 0 failed; 13 `bad-*` self-test fixtures cover over-allowance pending, unknown and case-variant prefix, zero results, v1 below minimum. CI test job runs the gate with `-MinV1Results 1` and a require-script guard. |
| 5 | Every user-visible v1 function in `feature-inventory.md` (High Contrast, screen-reader, Alt access keys marked deferred) and linked from the wiki; the v2 UI acceptance script covers each, by function not control position (KNOW-10) | VERIFIED | 46 `FI-` rows; FI-044/045/046 are the three `deferred (2026-12-07)` rows. `ui-acceptance-script.md` (53 items) references 43 distinct FI IDs = the 43 active rows; the lint checks both directions under the exit gate and passes. Script rules state "never by where a control sits"; derived from BHV-UI blocks and the v1 UAT files. |

**Score:** 5/5 truths verified (0 present, behavior-unverified)

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `docs/wiki/` (index, invariants 9, behaviors 22, concepts 9, pitfalls 13, cases 8, sources 6) | Wiki per schema | VERIFIED | Lint clean; `about.md` and CLAUDE.md "The Wiki" replace the retired `.planning/WIKI-SCHEMA.md` (file gone, CLAUDE.md line 174) |
| `scripts/lint-wiki.ps1`, `scripts/check-test-skips.ps1`, `scripts/inventory-v1-tests.ps1`, `scripts/test-scripts.ps1`, `scripts/test-vocabulary.psd1`, `scripts/skip-allowance.json` | Gates | VERIFIED | Run by me, all exit 0 |
| `tests/SavegameBunker.Acceptance` (net10.0, xunit.v3.mtp-off 4.0.4) | Neutral contracts, drivers, layouts, fixtures | VERIFIED | 9 contract classes, slice interfaces, `ContractCompletenessTests` guard |
| `tests/SavegameBunker.Acceptance.V1` (net10.0-windows) | `V1Driver` plus `_V1` contract subclasses | VERIFIED | One `_V1` class per contract, message map and its tests |
| `tests/SavegameBunker.FixtureGen` | Fixture generator | VERIFIED | Present; fixtures covered by `fixtures.sha256` integrity test |
| `.github/workflows/test.yml`, `wiki-lint.yml` | CI | VERIFIED | Both green on the last pushed commit |
| v1 untouched | Only the `InternalsVisibleTo` line | VERIFIED | `git diff --numstat v1.0.2 -- src tests/SavegameBunker.Tests`: one line in `src/SavegameBunker/SavegameBunker.csproj`; tag `v1.0.2` still `2eebb47` |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| `*_V1` contract subclasses | `V1Driver` | `CreateDriver()` | WIRED | Pattern in every `_V1` file; `ContractCompletenessTests` fails on a contract without a `_V1` subclass |
| `V1Driver.*` | `V1MessageMap` rules | `MessageRule` tables per slice | WIRED | 12 rule tables across Backup, Catalog, Paths, Restore, Status; Scan has none (no prose failures) |
| Contract tests | wiki BHV IDs | `[Trait("Behavior")]` (259 traits) | WIRED | Lint resolves both directions at the exit gate |
| Decision-tagged tests | skip gate | `[Trait("Decision","ODn")]` + `DecisionSkipReason` | WIRED | ODs 1, 8, 13, 15, 17, 20 tagged; gate accepts only IDs listed in the psd1 |
| trx files | `check-test-skips.ps1` | `test.yml` Pending-skip gate step | WIRED | CI log: "Skip gate: 1209 result(s) ... 0 failed" |

### Data-Flow Trace (Level 4)

Not applicable: the phase produces test infrastructure and documentation, no rendered dynamic data. The
driver's outcome derivation order (exceptions, `Cancelled`, result fields, filesystem state, then the map) is
documented in `v1-driver-mapping.md` and exercised by the contract tests against real v1 services.

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Full suite green | `dotnet test SavegameBunker.sln -c Release --logger trx` | 52+347+782 passed, 28 skipped, 0 failed | PASS |
| Skip gate on that run | `check-test-skips.ps1 -ResultsDir ... -AllowanceFile scripts/skip-allowance.json -MinV1Results 1` | 1209 results, 0 failed, exit 0 | PASS |
| Lint, exit gate on | `lint-wiki.ps1 -ExitGate on` | 0 errors, 1 warning | PASS |
| Script self-tests | `test-scripts.ps1` | 53 passed, 0 failed | PASS |
| Every v1 test accounted for | inventory keys (676) versus wiki text | 0 unaccounted | PASS |

### Probe Execution

SKIPPED: the phase declares no `probe-*.sh` probes.

### Requirements Coverage

All ten IDs appear in PLAN frontmatter (24 plans) and in REQUIREMENTS.md, marked `[x]`. No orphaned requirement:
REQUIREMENTS.md maps no other ID to Phase 1.

| Requirement | Source Plans | Description | Status | Evidence |
|-------------|--------------|-------------|--------|----------|
| KNOW-01 | 01-01, 01-04, 01-06, 01-12, 01-16..01-19, 01-21, 01-24 and others | Wiki per schema, every claim cited | SATISFIED | Truth 1 |
| KNOW-02 | 01-04, 01-21, 01-22, 01-23 | Lint in CI on `ubuntu-latest` | SATISFIED | Truth 1; `wiki-lint.yml` |
| KNOW-03 | 01-01, 01-02, 01-21 | Acceptance projects, slice-interface drivers | SATISFIED | Truth 2; no v1/v2 reference in `Acceptance` |
| KNOW-04 | 01-02, 01-08..01-15, 01-20 | Engine tests ported with BHV trait, pass on V1Driver, decision tests skipped | SATISFIED | Truths 2 and 3 |
| KNOW-05 | 01-02, 01-20 | Known-message map, reviewed against v1 | SATISFIED | `V1MessageMap`, `v1-driver-mapping.md` |
| KNOW-06 | 01-05, 01-08..01-21 | Inventory recorded, unported tests listed | SATISFIED | Truth 3 |
| KNOW-07 | 01-07 | Static fixture corpus, `.gitattributes` first | SATISFIED | Truth 4 |
| KNOW-08 | 01-03 | Layout generators and capability probes | SATISFIED | Truth 4 |
| KNOW-09 | 01-05, 01-22, 01-23 | Pending-skip gate | SATISFIED | Truth 4 |
| KNOW-10 | 01-12, 01-16, 01-18 | Feature inventory and UI acceptance script | SATISFIED | Truth 5 |

### Anti-Patterns Found

None blocking. `TBD`/`FIXME`/`XXX`, `TODO`, `HACK` grep over the Acceptance projects, FixtureGen, scripts, `docs/wiki`
and `.github`: no hits.

### Advisory (not blocking)

| # | Finding | Why advisory |
|---|---------|--------------|
| 1 | `docs/wiki/invariants/no-registry.md` has an empty `verified_by` list (the one standing lint warning). Absence of registry access has no executable proof yet | Lint classifies it a warning; known and recorded in 01-21-SUMMARY |
| 2 | Code review IN-01..IN-07 remain open by owner decision (`01-REVIEW-DISPOSITION.md`); all 17 warnings WR-01..WR-17 are `fixed` and the suite and CI are green after the fixes | Info level, outside fix scope |
| 3 | On a machine without the symlink privilege, 5 V1 tests skip with `platform: symlink ...`; CI on `windows-latest` runs them (22 V1 skips instead of 25) | Skips carry a valid `platform:` reason, as the criterion allows |
| 4 | Frontmatter of `feature-inventory.md`, `ui-acceptance-script.md` and `unmapped-v1-tests.md` still reads `status: draft` | Cosmetic; lint accepts it |
| 5 | The last local commit `bba2004` (ROADMAP heading) is newer than the last CI run; it touches planning docs only | No code or wiki change since the green run |

### Human Verification Required

None open. The owner sign-off for plan 01-21 Task 3 (V1Driver mapping, UI acceptance script, both CI jobs) is
recorded as given on 2026-12-09. Running the manual UI acceptance script itself is Phase 9 scope, not a Phase 1
truth.

### Gaps Summary

No gaps. Every ROADMAP success criterion and all ten KNOW requirements are backed by code or documents that
exist, are wired, and were re-run in this verification. Phase 1 gates Phase 2 correctly: v1 source is unchanged
apart from the one `InternalsVisibleTo` line, and no v2 project exists.

---

_Verified: 2026-12-09T12:40:00Z_
_Verifier: Claude (gsd-verifier)_
