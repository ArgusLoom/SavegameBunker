---
phase: "1"
slug: "knowledge-capture"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: false) (#2117)
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-08"
---

# Phase 1 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xunit.v3.mtp-off 4.0.4 (new `Acceptance` / `Acceptance.V1` projects); xunit 2.9.3 (v1 project, untouched until Phase 2); PowerShell scripts with self-tests |
| **Config file** | none — Wave 0 installs (project files only; both acceptance projects are `OutputType Exe`) |
| **Quick run command** | `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release --filter "FullyQualifiedName~<Contract>_V1"` and `pwsh scripts/lint-wiki.ps1` |
| **Full suite command** | `dotnet test SavegameBunker.sln -c Release --logger trx --results-directory TestResults` then `pwsh scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json` and `pwsh scripts/lint-wiki.ps1` |
| **Estimated runtime** | ~120 seconds |

---

## Sampling Rate

- **After every task commit:** Run the task's quick command (lint for wiki tasks; the slice's `_V1` filter for port tasks)
- **After every plan wave:** Run the full suite command
- **Before `/gsd-verify-work`:** Full suite green, lint clean with the three schema warnings promoted to errors, skip gate green with zero `pending:`
- **Max feedback latency:** 120 seconds

---

## Per-Task Verification Map

Filled by the planner per task. Requirement-level map from research:

| Requirement | Behavior | Test Type | Automated Command | File Exists | Status |
|-------------|----------|-----------|-------------------|-------------|--------|
| KNOW-01 | Wiki pages satisfy schema; claims carry citations | lint | `pwsh scripts/lint-wiki.ps1` | ❌ W0 | ⬜ pending |
| KNOW-02 | Lint fails on unresolved ID / unknown test ID | script self-test | `pwsh scripts/test-scripts.ps1` | ❌ W0 | ⬜ pending |
| KNOW-03 | Contracts reach only slice interfaces; every contract has a `_V1` subclass | unit (reflection) + lint | `dotnet test tests/SavegameBunker.Acceptance.V1 --filter "FullyQualifiedName~Completeness"` | ❌ W0 | ⬜ pending |
| KNOW-04 | Ported tests pass on V1Driver; decision-tagged ones skip with `decision:ODn` | acceptance | `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release` | ❌ W1 | ⬜ pending |
| KNOW-05 | Message map: known rows map, unknown text fails | unit | `dotnet test tests/SavegameBunker.Acceptance.V1 --filter "FullyQualifiedName~V1MessageMapTests"` | ❌ W1 | ⬜ pending |
| KNOW-06 | Inventory matches the tag; every method ported or listed | lint | `pwsh scripts/lint-wiki.ps1` | ❌ W0/W2 | ⬜ pending |
| KNOW-07 | Fixtures binary-marked; hashes stable on checkout | unit + git check | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~FixtureIntegrity"` | ❌ W0 | ⬜ pending |
| KNOW-08 | Each generator builds its layout or skips with `platform:` | acceptance self-tests | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~LayoutSelfTests"` | ❌ W1 | ⬜ pending |
| KNOW-09 | Gate fails on excess pending, unknown prefix, zero tests | script self-test (synthetic TRX) | `pwsh scripts/test-scripts.ps1` | ❌ W0 | ⬜ pending |
| KNOW-10 | Every inventory entry linked; UI script covers each | lint (link check) + review | `pwsh scripts/lint-wiki.ps1` | ❌ W2 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `.gitattributes` binary rules (first commit) and `.gitignore` entry for `.obsidian/`
- [ ] `tests/SavegameBunker.Acceptance` and `tests/SavegameBunker.Acceptance.V1` projects, added to `SavegameBunker.sln`
- [ ] `InternalsVisibleTo Include="SavegameBunker.Acceptance.V1"` in `src/SavegameBunker/SavegameBunker.csproj` (the only v1 edit)
- [ ] Driver interfaces and records, `World`/`TempRoot`, capability probes, trait-driven skip base class, completeness test
- [ ] `scripts/lint-wiki.ps1`, `scripts/check-test-skips.ps1`, `scripts/inventory-v1-tests.ps1`, `scripts/test-scripts.ps1` with `scripts/fixtures/` good and bad cases
- [ ] `docs/wiki/` skeleton (`index.md`, `log.md`, `about.md`), CLAUDE.md "The Wiki" section
- [ ] Workflow changes (`wiki-lint.yml`, `test.yml`)

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| `V1MessageMap` table reviewed against v1 service code | KNOW-05 | Review of a hand-written mapping against source | Compare each map row with the message literal in `src/SavegameBunker/Services/*.cs` at `v1.0.2` |
| v2 UI acceptance script written by function, not control position | KNOW-10 | Wording judgement | Read the script; no step names a control's position or location |
| Layout generators on `windows-latest` (elevation, symlink, placeholder) | KNOW-08 | Runner capabilities unverified locally | Inspect CI TRX: each layout either passes or skips with a `platform:` reason |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 120s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
