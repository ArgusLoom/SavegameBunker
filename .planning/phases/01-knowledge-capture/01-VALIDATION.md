---
phase: "1"
slug: "knowledge-capture"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: true) (#2117)
status: validated
nyquist_compliant: true
wave_0_complete: true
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

Requirement-level map, audited 2026-12-09 by running each command against `dev/refactoring` (all green). Per-task `<automated>` verify blocks live in the 24 PLAN files.

| Requirement | Behavior | Test Type | Automated Command | File Exists | Status |
|-------------|----------|-----------|-------------------|-------------|--------|
| KNOW-01 | Wiki pages satisfy schema; claims carry citations | lint | `pwsh scripts/lint-wiki.ps1` | ✅ | ✅ green |
| KNOW-02 | Lint fails on unresolved ID / unknown test ID | script self-test | `pwsh scripts/test-scripts.ps1` | ✅ | ✅ green |
| KNOW-03 | Contracts reach only slice interfaces; every contract has a `_V1` subclass | unit (reflection) + lint | `dotnet test tests/SavegameBunker.Acceptance.V1 --filter "FullyQualifiedName~Completeness"` | ✅ | ✅ green |
| KNOW-04 | Ported tests pass on V1Driver; decision-tagged ones skip with `decision:ODn` | acceptance | `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release` | ✅ | ✅ green |
| KNOW-05 | Message map: known rows map, unknown text fails | unit | `dotnet test tests/SavegameBunker.Acceptance.V1 --filter "FullyQualifiedName~V1MessageMapTests"` | ✅ | ✅ green |
| KNOW-06 | Inventory matches the tag; every method ported or listed | lint | `pwsh scripts/lint-wiki.ps1` | ✅ | ✅ green |
| KNOW-07 | Fixtures binary-marked; hashes stable on checkout | unit + git check | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~FixtureIntegrity"` | ✅ | ✅ green |
| KNOW-08 | Each generator builds its layout or skips with `platform:` | acceptance self-tests | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~LayoutSelfTests"` | ✅ | ✅ green |
| KNOW-09 | Gate fails on excess pending, unknown prefix, zero tests | script self-test (synthetic TRX) | `pwsh scripts/test-scripts.ps1` | ✅ | ✅ green |
| KNOW-10 | Every inventory entry linked; UI script covers each | lint (link check) + review | `pwsh scripts/lint-wiki.ps1` | ✅ | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [x] `.gitattributes` binary rules (first commit) and `.gitignore` entry for `.obsidian/`
- [x] `tests/SavegameBunker.Acceptance` and `tests/SavegameBunker.Acceptance.V1` projects, added to `SavegameBunker.sln`
- [x] `InternalsVisibleTo Include="SavegameBunker.Acceptance.V1"` in `src/SavegameBunker/SavegameBunker.csproj` (the only v1 edit)
- [x] Driver interfaces and records, `World`/`TempRoot`, capability probes, trait-driven skip base class, completeness test
- [x] `scripts/lint-wiki.ps1`, `scripts/check-test-skips.ps1`, `scripts/inventory-v1-tests.ps1`, `scripts/test-scripts.ps1` with `scripts/fixtures/` good and bad cases
- [x] `docs/wiki/` skeleton (`index.md`, `log.md`, `about.md`), CLAUDE.md "The Wiki" section
- [x] Workflow changes (`wiki-lint.yml`, `test.yml`)

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions | Result |
|----------|-------------|------------|-------------------|--------|
| `V1MessageMap` table reviewed against v1 service code | KNOW-05 | Review of a hand-written mapping against source | Compare each map row with the message literal in `src/SavegameBunker/Services/*.cs` at `v1.0.2` | ✅ reviewed row by row in plan 01-20 (`docs/wiki/concepts/v1-driver-mapping.md`); owner approved 2026-12-09 |
| v2 UI acceptance script written by function, not control position | KNOW-10 | Wording judgement | Read the script; no step names a control's position or location | ✅ owner approved 2026-12-09 (plan 01-21 Task 3) |
| Layout generators on `windows-latest` (elevation, symlink, placeholder) | KNOW-08 | Runner capabilities unverified locally | Inspect CI TRX: each layout either passes or skips with a `platform:` reason | ✅ CI `test` run on `windows-latest` green; capability diagnostics reviewed at owner sign-off 2026-12-09 |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 120s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** approved 2026-12-09 — no gaps found; every requirement has an automated command that runs green.

## Validation Audit 2026-12-09

| Metric | Count |
|---|---|
| Gaps found | 0 |
| Resolved | 0 |
| Escalated | 0 |
