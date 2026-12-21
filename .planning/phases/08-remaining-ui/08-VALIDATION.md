---
phase: "08"
slug: "remaining-ui"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
status: draft
nyquist_compliant: false
wave_0_complete: false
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
| APP-13 | Add game: dialog, write, row appears, duplicate and overlap refused | App integration, STA window | `--filter "FullyQualifiedName~AddGameFlowTests"` | ❌ W0 | ⬜ pending |
| APP-13 | Known-games ranking and "In your list" | Core unit (portable) | `Core.Tests --filter "FullyQualifiedName~KnownGamesRankingTests"` | ❌ W0 | ⬜ pending |
| APP-13 | PCGamingWiki button and allowlist | App unit | `--filter "FullyQualifiedName~WikiButtonTests"` | ❌ W0 | ⬜ pending |
| APP-13 | Drop a folder | App unit and window | `--filter "FullyQualifiedName~DropFolderTests"` | ❌ W0 | ⬜ pending |
| APP-13 | Find games: progress, last played, results, add several | Core unit and App integration | `Core.Tests --filter "FullyQualifiedName~KnownGamesScanner"`, App `FindGamesFlowTests` | partly | ⬜ pending |
| APP-13 | Remove from list | App integration | `--filter "FullyQualifiedName~RemoveGameFlowTests"` | ❌ W0 | ⬜ pending |
| APP-13 | Delete one backup, D-02 refusal while a journal is open | App integration | `--filter "FullyQualifiedName~DeleteBackupFlowTests"` | ❌ W0 | ⬜ pending |
| APP-13 | Change save folder wiki link | App unit | `--filter "FullyQualifiedName~ChangeSaveFolderFlowTests"` | ✅ extend | ⬜ pending |
| APP-13 | About guide link | App unit | `--filter "FullyQualifiedName~AboutTests"` | ✅ extend | ⬜ pending |
| APP-13 | Theme switch, session only, `settings.json` unchanged (D-01) | App window | `--filter "FullyQualifiedName~ThemeSwitchTests|FullyQualifiedName~ThemeTokensTests"` | partly | ⬜ pending |
| APP-14 | Ctrl+B / Ctrl+R with a focused search box and after a filter | App window | `--filter "FullyQualifiedName~MenuAndShortcutTests|FullyQualifiedName~RestoreWindowTests"` | ✅ extend | ⬜ pending |
| APP-14 | 125 / 150 % scaling of every dialog and popup | App window | `--filter "FullyQualifiedName~ScalingTests"` | ❌ W0 (after spike) | ⬜ pending |
| Criteria 4-5 | Acceptance script and pitfalls closed | wiki lint | `pwsh -NoProfile -File scripts/lint-wiki.ps1` | ✅ | ⬜ pending |
| Guard | V2 acceptance not below 354 of 357 | Acceptance | `dotnet test tests/SavegameBunker.Acceptance -c Release --no-build` | ✅ | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*. The per-task map is filled from the plans.

---

## Wave 0 Requirements

- [ ] New App test files above, each with `[Trait("Behavior", "BHV-UI-...")]` and its wiki entry in the same commit
- [ ] `FakeEngine` and `HoldingEngine`: members for the new `IShellEngine` methods (known games, scan with progress, delete archive, new-folder probe)
- [ ] `FakePlatform`: `OpenHttps` / `OpenGuide` recorders
- [ ] Core: scan progress, last-played and ranking tests
- [ ] Scaling spike test that decides the technique before later plans rely on it
- [ ] `WindowRig` / `Visuals` helper that opens a popup root and measures it

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Window accepted against `06-UI-SPEC.md` at 100, 125 and 150 % | APP-13, APP-14 | Phase "Complete" means the owner's acceptance on Windows (ROADMAP) | Owner runs the acceptance script, then 07-14 Tasks 2–3 |
| Drag and drop from Explorer | APP-13 | OLE drag from another process cannot be driven by the test host | Drag a save folder from Explorer onto Add game |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 60 s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
