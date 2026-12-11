---
phase: "04"
slug: "backup-and-status"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-11"
---

# Phase 04 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution. Source: `04-RESEARCH.md` § Validation Architecture.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit v3 (`xunit.v3.mtp-off` 4.0.4) with `xunit.runner.visualstudio` 4.0.2 |
| **Config file** | per-project `.csproj`; skip gate `scripts/skip-allowance.json` |
| **Quick run command** | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~Backup"` |
| **Full suite command** | `dotnet test SavegameBunker.sln` then `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` |
| **Estimated runtime** | ~300 seconds (full), < 30 seconds per quick filter |

---

## Sampling Rate

- **After every task commit:** the matching Core.Tests filter plus `dotnet build SavegameBunker.sln -warnaserror`
- **After every plan wave:** `dotnet test tests/SavegameBunker.Core.Tests -c Release` and `dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~_V2"`; skip gate
- **Before `/gsd-verify-work`:** full suite, Linux leg (`scripts/test-linux-leg.ps1`), skip gate with `pendingAllowedSlices` = `["Restore"]`, `scripts/lint-wiki.ps1`
- **Max feedback latency:** 30 seconds per task filter

---

## Per-Task Verification Map

Filled by the planner per task; requirement-level map:

| Requirement | Test Type | Automated Command | File Exists | Status |
|-------------|-----------|-------------------|-------------|--------|
| BAK-01 | acceptance + unit | `--filter "FullyQualifiedName~BackupContract_V2"`; `ManifestTests`, `ArchiveWriterTests`, `LargeArchiveTests` | ✅ contract / ❌ W0 (04-02, 04-05) | ⬜ pending |
| BAK-02 | unit/integration | `--filter "FullyQualifiedName~ArchiveWriterTests"` | ❌ W0 (04-05) | ⬜ pending |
| BAK-03 | acceptance + fault harness | `--filter "FullyQualifiedName~BackupEngineFaultTests"` | ✅ contract / ❌ W0 (04-06) | ⬜ pending |
| BAK-04 | unit | `--filter "FullyQualifiedName~ArchiveVerifierTests"` | ❌ W0 (04-05) | ⬜ pending |
| BAK-05 | unit | `--filter "FullyQualifiedName~SnapshotWalkerTests or FullyQualifiedName~BackupEngineTests"` | ❌ W0 (04-03, 04-06) | ⬜ pending |
| BAK-06 | acceptance + unit | `--filter "FullyQualifiedName~ReuseTests"` | ✅ 034 / ❌ W0 (04-07) | ⬜ pending |
| BAK-07 | acceptance + unit | `BackupContract_V2`; `ReuseTests` (AllowReuse false still verifies) | ✅ / ❌ W0 (04-07) | ⬜ pending |
| BAK-08 | acceptance + unit | `BackupContract_V2`, `StatusContract_V2`; `SnapshotWalkerTests`, `BackupEngineTests` | ✅ / ❌ W0 (04-03, 04-06) | ⬜ pending |
| BAK-09 | acceptance + unit | `StatusContract_V2`; `DiffTests`, `StatusEngineTests` | ✅ / ❌ W0 (04-01, 04-08) | ⬜ pending |
| BAK-10 | unit | `ProvenEqualCacheTests`, `StatusEngineTests` | ❌ W0 (04-07, 04-08) | ⬜ pending |
| BAK-11 | acceptance + unit | `BackupContract_V2`, `BackupLayoutContract_V2`; `ArchiveStoreTests`, `ArchiveInstantTests` | ✅ / ❌ W0 (04-04) | ⬜ pending |
| BAK-12 | unit | `ArchiveOpenerTests`, `UnreadableClassifierTests` | ❌ W0 (04-03, 04-04) | ⬜ pending |
| BAK-13 | acceptance + unit | `ScanContract_V2`; `KnownGamesScannerTests` | ✅ / ❌ W0 (04-09) | ⬜ pending |
| BAK-14 | acceptance + unit | `StatusContract_V2`; `BackupNeedTests` | ✅ / ❌ W0 (04-01) | ⬜ pending |
| BAK-15 | integration | `ArchiveRelocatorTests` | ❌ W0 (04-09) | ⬜ pending |

Per plan (every task carries an `<automated>` verify with a `<fails_when>`; no task relies on a manual check):

| Plan | Wave | Tracer verify (Task 1) | Core test classes created |
|------|------|------------------------|---------------------------|
| 04-01 | 1 | `StatusContract_V2 or RobustnessContract_V2` + skip gate | DiffTests, BackupNeedTests |
| 04-02 | 2 | `ManifestTests` | ManifestTests |
| 04-03 | 3 | `BackupLayoutContract_V2` + skip gate | SnapshotWalkerTests, UnreadableClassifierTests, HasherTests |
| 04-04 | 4 | `BackupContract_V2 or BackupLayoutContract_V2` + skip gate | ArchiveStoreTests, ArchiveOpenerTests, ArchiveInstantTests |
| 04-05 | 5 | seam tests + `ArchiveWriterTests` | ArchiveWriterTests, ArchiveVerifierTests, LargeArchiveTests |
| 04-06 | 6 | `BackupContract_V2 or RobustnessContract_V2 or RestoreContract_V2` + skip gate | BackupEngineTests, BackupEngineFaultTests |
| 04-07 | 7 | `BackupContract_V2 or BackupLayoutContract_V2 or RobustnessContract_V2` + skip gate | ReuseTests, ProvenEqualCacheTests |
| 04-08 | 8 | `StatusContract_V2 or RobustnessContract_V2` + skip gate | StatusEngineTests |
| 04-09 | 9 | `ScanContract_V2 or RobustnessContract_V2` + skip gate | KnownGamesScannerTests, ArchiveRelocatorTests |
| 04-10 | 10 | full exit chain, gate prints `V2 progress: 306 of 357` | none |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `tests/SavegameBunker.Core.Tests/Backup/` test classes listed in `04-RESEARCH.md` § Wave 0 Gaps (created by the plan that builds each unit)
- [ ] Update `SnapshotTests.cs` (`Diff.Compare` currently asserted to throw) and Core contract tests on `IBackupEngine` shape
- [ ] Shared Core test helper for a temp save world and a scripted `IFileOperations` (extends `TestEngine`/`Faults`)

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Online-only OneDrive file hashed with progress and cancel | BAK-07 | needs a real OneDrive placeholder | back up a game whose save folder holds an online-only file; observe progress, cancel mid-way |
| Offline cloud provider reported differently from a locked file | BAK-12 | needs a real cloud provider offline | pause OneDrive, back up; compare with a file locked by another process |
| Archive opens in Explorer with files at root | BAK-01 | Explorer shell | open a fresh archive in Explorer |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 30s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
