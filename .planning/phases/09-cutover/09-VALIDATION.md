---
phase: "9"
slug: "cutover"
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-28"
---

# Phase 9 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution. Source: 09-RESEARCH.md, Validation Architecture.

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit v3 with Microsoft.NET.Test.Sdk |
| **Config file** | `tests/Directory.Build.props`, `scripts/skip-allowance.json` |
| **Quick run command** | `dotnet test tests/SavegameBunker.Core.Tests -c Release` |
| **Full suite command** | `dotnet test SavegameBunker.sln -c Release --logger trx --results-directory <fresh folder>`, then `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir <same folder> -AllowanceFile scripts/skip-allowance.json -MinV2Results 1` |
| **Estimated runtime** | quick about 150 s, full about 210 s |

## Sampling Rate

- **After every task commit:** build plus the affected test project; `pwsh -NoProfile -File scripts/lint-wiki.ps1` when docs or tests change
- **After every plan wave:** full suite and skip gate
- **Before `/gsd-verify-work`:** CI green on `dev/refactoring` and a release dry run
- **Max feedback latency:** 210 seconds

## Per-Task Verification Map

Filled from the plans; every task names its automated command in its PLAN.md.

| Requirement | Behaviour | Test Type | Automated Command |
|-------------|-----------|-----------|-------------------|
| REL-01 | Links and anchors in the docs resolve, wiki stays consistent | lint | `pwsh -NoProfile -File scripts/lint-wiki.ps1` |
| REL-01 | Guide builds and its offline links work | script | `python -m zensical build` per language, `python scripts/verify_help_pack_hrefs.py` |
| REL-03 | A v1 backup with a stale v2 manifest restores after a confirmation (D-04) | acceptance, unit | filtered `dotnet test` of the new tests |
| REL-04 | Whole suite, zero pending | acceptance | full suite command |

## Wave 0 Requirements

- [ ] Acceptance test: restore over a matching manifest with a corrupt payload (D-11)
- [ ] Tests for D-04: the accepted case and the refused neighbours

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Same commit publishes the same exe | REL-02 | One-off proof, no new gate (tooling freeze) | Publish in two clones, compare SHA-256 |
| v1.0.x stays downloadable, notes carry the fallback text | REL-03 | Needs the releases page | `gh release view v1.0.2 --json assets`; read the dry-run notes |
| Download upgrades a v1 folder | REL-04 | Needs the packed zip and a real window | Unzip over a copy of a v1 folder, start, list, back up, restore |
| History split, merge, tag | REL-04 | Owner decision (D-02) | Blocking checkpoint |

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 210s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
