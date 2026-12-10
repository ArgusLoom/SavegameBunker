---
phase: "3"
slug: "catalog"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: false) (#2117)
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-10"
---

# Phase 3 — Validation Strategy

> Per-phase validation contract, reconstructed after execution from 03-01/03-02 PLAN and SUMMARY
> (validate-phase State B). No gaps were found, so no tests were generated.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit v3 (VSTest), as in Phase 2; PowerShell gate and lint scripts |
| **Config file** | `tests/Directory.Build.props`, `global.json`, `scripts/skip-allowance.json` |
| **Quick run command** | `dotnet test tests/SavegameBunker.Core.Tests` (Linux-capable) |
| **Full suite command** | Windows: `dotnet test SavegameBunker.sln`, then `pwsh -NoProfile -File scripts/check-test-skips.ps1 ...` and `pwsh -NoProfile -File scripts/lint-wiki.ps1`. Linux: `pwsh -NoProfile -File scripts/test-linux-leg.ps1` |
| **Estimated runtime** | ~40 seconds for Core.Tests; full Windows suite a few minutes including build |

---

## Sampling Rate

- **After every task commit:** the task's filtered `dotnet test` command, plus `scripts/lint-wiki.ps1` when tests or wiki changed
- **After every plan wave:** full Windows suite, skip gate and lint; the Linux leg for waves touching Core, Core.Tests or Acceptance
- **Before `/gsd-verify-work`:** full suite green
- **Max feedback latency:** ~40 seconds (quick run)

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 03-01-01 | 01 | 1 | CAT-03, CAT-06 (spike) | — | N/A (spike evidence in `.planning/spikes/02-catalog-paths-and-mutex/`) | spike | spike `Program.cs` run, output committed | ✅ | ✅ green |
| 03-01-02 | 01 | 1 | CAT-01, CAT-02 | T-03-01..T-03-09 (03-01-PLAN) | A malformed or unreadable catalog is never overwritten | acceptance | `dotnet test tests/SavegameBunker.Acceptance` (CatalogContract_V2) | ✅ | ✅ green |
| 03-01-03 | 01 | 1 | CAT-05 (D-01..D-07) | T-03-01..T-03-09 | A save never loses a hand edit; temp file plus rename; `.bak` first | acceptance + unit | `dotnet test tests/SavegameBunker.Core.Tests --filter FullyQualifiedName~Catalog` | ✅ | ✅ green |
| 03-01-04 | 01 | 1 | CAT-03, CAT-04 | T-03-01..T-03-09 | Overlapping backup and save layout refused before any file is touched; load never freezes | unit | `dotnet test tests/SavegameBunker.Core.Tests --filter FullyQualifiedName~Layout` | ✅ | ✅ green |
| 03-02-05 | 02 | 2 | CAT-06 | T-03-06, T-03-07 | A second copy is told which catalog is open and exits | unit (App) | `dotnet test tests/SavegameBunker.App.Tests --filter FullyQualifiedName~SingleInstanceGuard` | ✅ | ✅ green |
| 03-02-06 | 02 | 2 | CAT-01, CAT-02, CAT-05 | — | BHV-CATALOG-039..059 | unit | `dotnet test tests/SavegameBunker.Core.Tests --filter FullyQualifiedName~Catalog` | ✅ | ✅ green |
| 03-02-07 | 02 | 2 | CAT-03, CAT-04, CAT-06 | — | BHV-LAYOUT-001..018, BHV-INSTANCE-001..007 | unit (Core + App) | `dotnet test tests/SavegameBunker.Core.Tests --filter FullyQualifiedName~Layout`; `dotnet test tests/SavegameBunker.App.Tests` | ✅ | ✅ green |
| 03-02-08 | 02 | 2 | Exit gate | — | V2 progress 151 of 357 | gate | `pwsh -NoProfile -File scripts/check-test-skips.ps1 ...` | ✅ | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

Full-suite evidence (2026-12-10, Windows): Acceptance 206 passed / 209 skipped, App.Tests 129 / 8,
Acceptance.V1 348 / 25, Core.Tests 568 / 10; 0 failed.

---

## Wave 0 Requirements

Existing infrastructure covers all phase requirements.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Second copy of the real WPF app shows the "already running" notice and exits | CAT-06 | No automated test drives a second WPF process | Start the built app twice; the second shows "SavegameBunker is already running with the games list &lt;path&gt;" and exits with code 0 |
| Loopback admin-share and 8.3 spellings map back to the drive path | CAT-03 | BHV-LAYOUT-017/018 skip on this host (no 8.3 names, no admin shares) | Confirm both run without skipping and pass on the windows-latest CI leg |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 60s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** validated 2026-12-10 (automated); manual-only items pending owner

## Validation Audit 2026-12-10

| Metric | Count |
|--------|-------|
| Gaps found | 0 |
| Resolved | 0 |
| Escalated | 0 |
