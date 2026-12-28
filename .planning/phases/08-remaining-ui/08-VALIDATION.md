---
phase: "08"
slug: "remaining-ui"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-21"
---

# Phase 08 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution. Derived from
> `08-RESEARCH.md` § Validation Architecture.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit v3 (`xunit.v3.mtp-off` 4.0.4), Microsoft.NET.Test.Sdk 18.12.0 |
| **Config file** | none beyond the per-project `.csproj` |
| **Quick run command** | `dotnet test tests/SavegameBunker.App.Tests -c Release --no-build --filter "FullyQualifiedName~<Area>"` (Core equivalent for engine work) |
| **Full suite command** | the four suites side by side (`Core.Tests`, `App.Tests`, `Acceptance`, `Acceptance.V1`, each `-c Release --no-build`) plus `pwsh -NoProfile -File scripts/lint-wiki.ps1` |
| **Estimated runtime** | quick ~30 s; full ~3 min with the suites in parallel |

Use Release: a Debug build fails while the owner has the app open.

---

## Sampling Rate

- **After every task commit:** `dotnet build SavegameBunker.sln -c Release` and the task's narrow `--filter`
- **After every plan:** `App.Tests` and `Core.Tests` in full, wiki lint
- **Before `/gsd-verify-work`:** full suite green, V2 acceptance not below 354 of 357, then `/gsd-ui-review`, then the owner run
- **Max feedback latency:** 60 seconds for the quick command

---

## Per-Requirement Verification Map

| Requirement | Behavior | Test Type | Automated Command | File Exists | Status |
|-------------|----------|-----------|-------------------|-------------|--------|
| APP-13 | Add game: dialog, write, row appears, duplicate and overlap refused | App integration, STA window | `--filter "FullyQualifiedName~AddGameFlowTests"` | ✅ | ✅ green |
| APP-13 | Known-games ranking and "In your list" | Core unit (portable) | `Core.Tests --filter "FullyQualifiedName~KnownGamesRankingTests"` | ✅ | ✅ green |
| APP-13 | PCGamingWiki button and allowlist | App unit | `--filter "FullyQualifiedName~WikiButtonTests"` | ✅ | ✅ green |
| APP-13 | Drop a folder | App unit and window | `--filter "FullyQualifiedName~DropFolderTests"` | ✅ | ✅ green |
| APP-13 | Find games: progress, last played, results, add several | Core unit and App integration | `Core.Tests --filter "FullyQualifiedName~KnownGamesScanner"`, App `FindGamesFlowTests` | ✅ | ✅ green |
| APP-13 | Remove from list | App integration | `--filter "FullyQualifiedName~RemoveGameFlowTests"` | ✅ | ✅ green |
| APP-13 | Delete one backup, D-02 refusal while a journal is open | App integration | `--filter "FullyQualifiedName~DeleteBackupFlowTests"` | ✅ | ✅ green |
| APP-13 | Change save folder wiki link | App unit | `--filter "FullyQualifiedName~ChangeSaveFolderFlowTests"` | ✅ | ✅ green |
| APP-13 | About guide link | App unit | `--filter "FullyQualifiedName~AboutTests"` | ✅ | ✅ green |
| APP-13 | Theme switch, session only, `settings.json` unchanged (D-01) | App window | `--filter "FullyQualifiedName~ThemeSwitchTests|FullyQualifiedName~ThemeTokensTests"` | ✅ | ✅ green |
| APP-14 | Ctrl+B / Ctrl+R with a focused search box and after a filter | App window | `--filter "FullyQualifiedName~MenuAndShortcutTests|FullyQualifiedName~RestoreWindowTests"` | ✅ | ✅ green |
| APP-14 | 125 / 150 % scaling of every dialog and popup | App window | `--filter "FullyQualifiedName~ScalingTests"` | ✅ | ✅ green |
| Criteria 4-5 | Acceptance script and pitfalls closed | wiki lint | `pwsh -NoProfile -File scripts/lint-wiki.ps1` | ✅ | ✅ green |
| Guard | V2 acceptance not below 354 of 357 | Acceptance | `dotnet test tests/SavegameBunker.Acceptance -c Release --no-build` | ✅ | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*. The per-task map is filled from the plans.

---

## Wave 0 Requirements

- [x] New App test files above, each with `[Trait("Behavior", "BHV-UI-...")]` and its wiki entry in the same commit
- [x] `FakeEngine` and `HoldingEngine`: members for the new `IShellEngine` methods (known games, scan with progress, delete archive)
- [x] `FakePlatform`: `OpenHttps` / `OpenGuide` recorders
- [x] Core: scan progress, last-played and ranking tests
- [x] Scaling spike test that decides the technique before later plans rely on it
- [x] `WindowRig` / `Visuals` helper that opens a popup root and measures it

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Window accepted against `06-UI-SPEC.md` at 100, 125 and 150 % | APP-13, APP-14 | Phase "Complete" means the owner's acceptance on Windows (ROADMAP) | Owner runs the acceptance script, then 07-14 Tasks 2–3 |
| Drag and drop from Explorer | APP-13 | OLE drag from another process cannot be driven by the test host | Drag a save folder from Explorer onto Add game |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 60 s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** 2026-12-28, CI run 52196417356 green (Windows and Linux). The two manual checks were done by the owner (`08-UAT.md`, steps 6 and 13).

## Validation Audit 2026-12-28

| Metric | Count |
|---|---|
| Gaps found | 0 |
| Resolved | 0 |
| Escalated | 0 |
