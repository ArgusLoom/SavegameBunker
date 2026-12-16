---
phase: "5"
slug: "restore"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-12"
---

# Phase 5 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution. Source: `05-RESEARCH.md`
> "Validation Architecture", adjusted by `05-DECISION-INPUTS.md` D-10 (`legacy/` and `V1Driver` stay
> until Phase 9, so the V1 flag stays in every gate run of this phase).

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit v3 (`xunit.v3.mtp-off` pattern), `Microsoft.Extensions.TimeProvider.Testing` |
| **Config file** | per-project `.csproj`; strict props in `tests/Directory.Build.props` |
| **Quick run command** | `dotnet test tests/SavegameBunker.Core.Tests -c Release --filter "FullyQualifiedName~Restore"` |
| **Full suite command** | `dotnet build SavegameBunker.sln -c Release && dotnet test SavegameBunker.sln -c Release --no-build --logger trx --results-directory TestResults/05-full` then `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/05-full -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` |
| **Estimated runtime** | ~300 seconds full suite on the Windows dev host; quick filter ~30 seconds |

---

## Sampling Rate

- **After every task commit:** the quick Core filter; once the restore slice is live on `V2Driver`, also
  `dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~RestoreContract_V2|FullyQualifiedName~RobustnessContract_V2" --logger "trx;LogFileName=restore-v2.trx" --results-directory TestResults/05-t`
  followed by `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/05-t -AllowanceFile scripts/skip-allowance.json -MinV2Results 1`.
- **After every plan wave:** full suite command; Linux leg `pwsh -NoProfile -File scripts/test-linux-leg.ps1 -ResultsDir TestResults/05-linux`;
  `pwsh -NoProfile -File scripts/lint-wiki.ps1` when wiki or tests change.
- **Before `/gsd-verify-work`:** full suite green with V1 present, `_V2` zero pending and none failed,
  `scripts/skip-allowance.json` holds no Restore entry.
- **Max feedback latency:** 60 seconds for the per-task run.

---

## Per-Task Verification Map

Requirement-level map; the planner refines it to task IDs (`5-NN-MM`) in each PLAN.md `<verify>`.

| Requirement | Behaviour | Test Type | Automated Command / Test | File Exists | Status |
|-------------|-----------|-----------|--------------------------|-------------|--------|
| RST-01 | Ask first; declined writes nothing; no archive deleted | acceptance `_V2` | `RestoreContract_V2` (BHV-RESTORE-005, 006, 025) | tests exist; driver pending | ✅ green (Windows and Linux) |
| RST-02 | Gate on Created/Reused/NothingToProtect; readability probe names the file | acceptance + Core | BHV-RESTORE-002, 008-010, 026, 040; Core `RestoreEngineTests` | acceptance exist; Core ❌ W0 | ✅ green (Windows; Linux with platform skips) |
| RST-03 | Own extractor, staging, validator, manifest verification, times, fail closed, per-entry bound | acceptance + Core | BHV-RESTORE-001, 011, 013-017, 029-031, 038-039, BHV-ROBUST-019/020; `RestoreArchiveInspectorTests`, `RestoreLegacyArchiveTests`, bounded-extract rows in `PhysicalFileOperationsTests` | acceptance exist; Core ❌ W0 | ✅ green (Windows; Linux with platform skips) |
| RST-04 | Swap at link target; re-resolve; dangling, volume root, ancestor link | acceptance + Core | BHV-RESTORE-041; `RestoreLinkTests` | 041 exists; Core ❌ W0 | ✅ green with platform skips (Windows dev host: directory-symlink rows, no privilege; Linux: junction rows) |
| RST-05 | Result names safety archive; no `-pre-restore` | acceptance | BHV-RESTORE-003, 012 | exist | ✅ green (Windows and Linux) |
| RST-06 | Journal flushed before first restore mutation, deleted at end, cancel before swap deletes it | Core | `RestoreJournalOrderTests` (call-log order), `RestorePlanJsonTests`, `JournalStoreTests`, `RestoreCancelTests` | ❌ W0 | ✅ green (Windows; Linux with a platform skip) |
| RST-07 | Recovery table totality, unknown preserved, no catalog; trash dimension (D-01) | Core | `RestoreRecoveryTableTests`, `RestoreRecoveryTests` | ❌ W0 | ✅ green (Windows; Linux with platform skips) |
| RST-09 | Silent cleanup only for verified live+old and live+trash with matching ids | Core | `RestoreRecoveryTests` rows per `SafetyArchiveState` | ❌ W0 | ✅ green (Windows; Linux with platform skips) |
| RST-10 | v1 leftovers reported untouched | acceptance + Core | BHV-RESTORE-020..023; `LeftoverScannerTests`, found-leftover rows in `RestoreFailureTests` | acceptance exist | ✅ green (Windows; Linux with platform skips) |
| RST-11 | Crash at every call index; fresh-process drill | Core | `RestoreCrashSweepTests`, `RecoveryCrashSweepTests`, `RecoveryDrillTests` (`tests/SavegameBunker.Drill`); existing backup and catalog fault tests stay in the run | ❌ W0 | ✅ green (Windows and Linux) |
| RST-12 | Retry only on recorded codes, per-operation sets (D-03); delete clears read-only, no link follow; leftover = success | Core (Windows) + Linux | `RestoreSwapHResultProbeTests`, retry rows in `PhysicalFileOperationsTests`; BHV-RESTORE-019, 023 | ❌ W0 | ✅ green (Windows; Linux skips the Windows-only probe and lock rows) |
| RST-13 | Cancel at boundaries, not during swap | Core | `RestoreCancelTests`; BHV-RESTORE-025 | ❌ W0 | ✅ green (Windows and Linux) |
| D-04 | Status after restore reads up to date, not Changed, also after restart | Core + acceptance | `RestoreStatusTests`, `StatusEngineTests` rows for a live set matching a non-newest archive (BHV-STATUS-143 to 146) | ❌ W0 | ✅ green (Windows; Linux with platform skips) |
| (exit) | `_V2` zero pending, none failed; V1 still green | gate | `dotnet test tests/SavegameBunker.Acceptance -c Release --filter "FullyQualifiedName~_V2" --logger "trx;LogFileName=v2.trx" --results-directory TestResults/05-exit` then the gate with `-MinV2Results 1` | — | ✅ green (2026-12-16, 354 of 357 _V2, 3 platform skips, none pending) |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [x] `tests/SavegameBunker.Core.Tests/Restore/` (new folder): plan JSON, table totality, engine, swap/recovery fault, cancel, link swap, leftovers, probe
- [x] `FaultPlan.RunAfter` in `tests/SavegameBunker.Core.Tests/Faults/FaultInjectingFileOperations.cs` with its row in `FaultInjectionTests`
- [x] `tests/SavegameBunker.Drill` project (check the architecture guards on first add)
- [x] The HResult probe test pushed first and its `windows-latest` output recorded before the retry classifier is fixed
- [x] New `ErrorCode` members with `[ErrorParameters]` and App `Strings.resx` entries

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Restore into a OneDrive-redirected save folder | RST-03, RST-12 | Needs a real OneDrive client | Restore a game whose save folder is under a redirected Documents; confirm the swap succeeds or fails with a named lock reason |
| Directory-symlink rows if `windows-latest` is not elevated | RST-04 | Symlink privilege | Run `RestoreLinkTests` elevated on the dev host; record results |
| Tree delete of a folder that holds a cloud placeholder subfolder (IN-04) | RST-12 | No test can create an OneDrive placeholder | On a OneDrive-synced folder with an online-only subfolder, restore over it; confirm the aside folder is deleted as content (the placeholder is not removed as a link) and no file outside it changes |
| Trash delete over a volume mount point inside the save folder | RST-12 | Mounting a volume needs elevation and a spare volume | Mount a spare volume into a folder inside a test save folder, restore over it; confirm the mount point is removed as a link (or the trash stays as a reported leftover) and no file on the mounted volume changes |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [ ] Feedback latency < 60s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** pending

## Validation Audit 2026-12-16

| Metric | Count |
|---|---|
| Gaps found | 0 |
| Resolved | 0 |
| Escalated | 0 |
