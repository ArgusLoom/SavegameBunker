---
phase: "7"
slug: "app-shell"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: false) (#2117)
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-16"
---

# Phase 7 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution. Seeded from the
> "Validation Architecture" section of `07-RESEARCH.md`; the planner fills the per-task map.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit v3 (`xunit.v3.mtp-off` 4.0.4) with Microsoft.NET.Test.Sdk 18.12.0 |
| **Config file** | none beyond the per-project `.csproj` |
| **Quick run command** | `dotnet test tests/SavegameBunker.App.Tests` (App) or `dotnet test tests/SavegameBunker.Core.Tests` (Core), with a narrow `--filter` |
| **Full suite command** | `dotnet test SavegameBunker.sln` |
| **Portable leg** | `pwsh -NoProfile -File scripts/test-linux-leg.ps1` |
| **Estimated runtime** | not measured for this phase |

---

## Sampling Rate

- **After every task commit:** the narrow `--filter` for the touched area plus `dotnet build SavegameBunker.sln`
- **After every plan wave:** `dotnet test tests/SavegameBunker.App.Tests` and `dotnet test tests/SavegameBunker.Core.Tests`
- **Before `/gsd-verify-work`:** `dotnet test SavegameBunker.sln` green, `scripts/lint-wiki.ps1` clean, and the V2 acceptance pass count not below 354

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| (filled by the planner) | | | | | | | | | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `tests/SavegameBunker.App.Tests/Harness/` — manual dispatcher, fake engine, STA host, binding-error trace
- [ ] View-model tests: command gate, queue bridge, row list, startup flow, bulk summary, close, root change, recovery dialog
- [ ] STA window tests: binding check, context-menu target, real-click dialog
- [ ] Core tests: settings store, file log, copy offer, relocator extension (G15, R2-IN-02, R2-IN-04), status verdict (G16), sweep delivery to the observer
- [ ] Upgrade drill in the V2 acceptance suite

Framework install: none.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Owner accepts the window against `06-UI-SPEC.md` | APP-03 | Phase completion is defined as owner acceptance (ROADMAP, Phase 7 Process) | Run `dotnet run --project src/SavegameBunker.App` and walk the main-window part of the UI acceptance script |
| Window usable within 1 second with 100 games | APP-11 | The target is defined on the reference machine | Measure as planned from the research section "Startup and the 1-second target" |
| Restore with an online-only OneDrive subfolder, and with a volume mounted inside the save folder (`05-UAT.md` tests 9 and 10) | Phase 5 carry-over | Needs a machine with that setup | Run these two first, with test data only; nothing outside the old folder may change |
| Restore under a OneDrive-redirected Documents (`05-UAT.md` test 7) | Phase 5 carry-over | Needs a machine with that setup | After tests 9 and 10, with test data only |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
