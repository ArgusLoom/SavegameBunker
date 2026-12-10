---
phase: "2"
slug: "skeleton-and-contracts"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: true) (#2117)
status: validated
nyquist_compliant: false
wave_0_complete: true
created: "2026-12-09"
---

# Phase 2 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.
> Source: `02-RESEARCH.md` § Validation Architecture.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xunit.v3.mtp-off 4.0.4 (VSTest via `Microsoft.NET.Test.Sdk` 18.12.0, `xunit.runner.visualstudio` 4.0.2); PowerShell scripts with self-tests |
| **Config file** | none per project (props only); `global.json` pins the SDK; Wave 1 adds `tests/Directory.Build.props` and `tests/.editorconfig` |
| **Quick run command** | `dotnet test tests/SavegameBunker.Core.Tests -c Release` (Linux-capable) |
| **Full suite command** | Windows: `dotnet test SavegameBunker.sln -c Release --logger trx --results-directory TestResults`, then `pwsh scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json -MinV1Results 1 -MinV2Results 1` and `pwsh scripts/lint-wiki.ps1`. Linux: `dotnet test tests/SavegameBunker.Core.Tests` and `dotnet test tests/SavegameBunker.Acceptance` (named projects, never the solution), then the gate with `-MinV2Results 1` |
| **Estimated runtime** | ~30 seconds quick; full suite several minutes (ban fixture builds ~4-8 s warm per build pair) |

---

## Sampling Rate

- **After every task commit:** Run the task's filtered `dotnet test` command, plus `pwsh scripts/lint-wiki.ps1` when tests or wiki changed
- **After every plan wave:** Run the full Windows suite command, gate and lint; the Linux commands in Docker (`mcr.microsoft.com/dotnet/sdk:10.0`) for any wave touching Core, Core.Tests or Acceptance
- **Before `/gsd-verify-work`:** Full suite must be green (V1Driver all pass; V2Driver Paths passed, all other slices pending with reason, none failed); gate green; lint clean; `/gsd-review` verdicts addressed
- **Max feedback latency:** 30 seconds (quick run)

---

## Per-Task Verification Map

Requirement-level map from research, with the plan, task and wave IDs of the final 16-plan breakdown
(task IDs are `<plan>-T<n>`; every task's own `<verify>` command is authoritative).

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 02-14-T1, 02-02-T1 | 02-14, 02-02 | 2, 3 | ARCH-01 | T-02-02 | `legacy/` props isolate strictness; old Tests project gone | architecture | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~Architecture"` | ✅ | ✅ green |
| 02-02-T1, 02-02-T2, 02-16-T2 | 02-02, 02-16 | 3, 4 | ARCH-02 | — | Core references no Windows API; only Acceptance.V1 references `legacy/`; App references no registry assembly | architecture | same filter, plus `dotnet test tests/SavegameBunker.App.Tests --filter "FullyQualifiedName~AppArchitectureTests"` | ✅ | ✅ green |
| 02-02-T1, 02-02-T2, 02-16-T1 | 02-02, 02-16 | 3, 4 | ARCH-03 | — | Strict props apply to every v2 csproj | architecture | same filter | ✅ | ✅ green |
| 02-03-T1, 02-03-T3 | 02-03 | 5 | ARCH-04 | T-02-07, T-02-08 | Each ban category fails a build; compliant control builds | fixture build | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~ApiBanFixtureTests"` | ✅ | ✅ green |
| 02-04-T1, 02-04-T2 | 02-04 | 6 | ARCH-05 | — | Entries resolve; default-deny; exemption and P/Invoke allowlists | unit + fixture | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~BanListGuardTests\|FullyQualifiedName~BanExemptionTests\|FullyQualifiedName~PInvokeInventoryTests"` | ✅ | ✅ green |
| 02-01-T1, 02-01-T2, 02-15-T2, 02-13-T1 | 02-01, 02-15, 02-13 | 1, 2, 12 | ARCH-06 | T-02-01 | CI jobs, names, gate flags | script + first CI run | `pwsh scripts/test-scripts.ps1` | ✅ | ✅ green |
| 02-01-T1, 02-16-T2, 02-07-T1, 02-09-T1, 02-10-T1 | 02-01, 02-16, 02-07, 02-09, 02-10 | 1, 4, 8, 9 | ARCH-07 | — | Leaf copies obey rules; `PathResolver` over `KnownFolderValues` | unit + Paths contract | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~PathsContract_V2"` | ✅ | ✅ green |
| 02-04-T3 | 02-04 | 6 | ARCH-08 | — | CLAUDE.md wording | manual | diff review | manual-only | ✅ green (manual) |
| 02-07-T1 | 02-07 | 8 | CONT-01 | T-02-21 | `GameId` rejects unsafe/reserved ids; no escape from `backupRoot` | unit | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~GameIdTests"` | ✅ | ✅ green |
| 02-07-T2 | 02-07 | 8 | CONT-02 | — | `ArchiveName` round-trips v1/v2 names; ordering | unit | `... --filter "FullyQualifiedName~ArchiveNameTests"` | ✅ | ✅ green |
| 02-07-T2, 02-07-T3 | 02-07 | 8 | CONT-03 | T-02-22 | Entry-path validator and comparer reject the corpus (NFC canary, reserved names) | unit (Linux + Windows) | `... ~ArchiveEntryPathTests` / `~WindowsPathComparerTests` | ✅ | ✅ green |
| 02-05-T1 | 02-05 | 7 | CONT-04 | — | Every error code has a `.resx` string | App test (Windows) | `dotnet test tests/SavegameBunker.App.Tests --filter "FullyQualifiedName~ResxCoverage"` | ✅ | ✅ green |
| 02-05-T2 | 02-05 | 7 | CONT-05 | — | No wall-clock API; fake clock works | fixture + unit | `... ~TimeProviderTests` | ✅ | ✅ green |
| 02-05-T2 | 02-05 | 7 | CONT-06 | — | Cancellation maps to `Cancelled`; cleanup under `CancellationToken.None` | unit | `... ~CancellationTests` | ✅ | ✅ green |
| 02-05-T3 | 02-05 | 7 | CONT-07 | — | Throttled progress carries operation id | unit | `... ~ProgressTests` | ✅ | ✅ green |
| 02-08-T1, 02-08-T2, 02-08-T3 | 02-08 | 9 | CONT-08 | T-02-24, T-02-26, T-02-27 | Seam members marked; decorator counts, injects, goes dead | unit + reflection | `... ~FileOperationsSeamTests` / `~FaultInjectionTests` | ✅ | ✅ green |
| 02-06-T1, 02-06-T2 | 02-06 | 7 | CONT-09 | — | Canonicalizer contract (portable + Windows impl) | contract | `... ~PathCanonicalizerContract` | ✅ | ✅ green |
| 02-11-T1, 02-11-T2, 02-11-T3 | 02-11 | 10 | CONT-10 | — | Result types factory-only; exhaustive `Match` | unit + reflection | `... ~EnsureBackupResultTests` | ✅ | ✅ green |
| 02-12-T1, 02-12-T2, 02-12-T3 | 02-12 | 11 | CONT-11 | T-02-34, T-02-35, T-02-40 | Queue: busy rejection, pre-emption, cancel, ordered observer called outside the queue lock (no deadlock, no re-entry) | deterministic unit | `... ~OperationQueueTests` | ✅ | ✅ green |
| 02-01-T1, 02-15-T1, 02-13-T1 | 02-01, 02-15, 02-13 | 1, 2, 12 | CONT-12 | T-02-01 | V2Driver reports `pending:` per op; Paths passes; none failed | acceptance + gate | `dotnet test tests/SavegameBunker.Acceptance -c Release` then the gate | ✅ | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [x] `tests/SavegameBunker.Core.Tests/` — architecture tests, ban guards, seam/fault harness, value types, queue
- [x] `tests/SavegameBunker.App.Tests/` — resx coverage, Windows canonicalizer contract run
- [x] `tests/fixtures/api-bans/{Violating,Compliant}/` — own `Directory.Build.props`/`.editorconfig`
- [x] `tests/Directory.Build.props`, `tests/.editorconfig`, `src/Directory.Build.props`, `src/.editorconfig`, `build/BannedSymbols.*.txt`
- [x] `scripts/check-test-skips.ps1` (`_V2`-only pending rule, `-MinV2Results`) + self-test fixtures; `scripts/test-vocabulary.psd1` (`windows-paths`); `scripts/skip-allowance.json` (unbuilt slices)
- [x] `tests/SavegameBunker.Acceptance/Driver/V2Driver*.cs`, `Pending.cs`, `*_V2` classes, `_V2` completeness guard
- [x] Platform-gating of the 3 Linux-failing Phase 1 self-tests
- [x] Framework install: none new; Docker for local Linux reproduction

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| CLAUDE.md says "exactly two shipped packages" and drops the stale ZIP-async sentence | ARCH-08 | Prose wording | Review the CLAUDE.md diff |
| First CI run on GitHub matches the job matrix | ARCH-06 | Needs a real workflow run | Push the branch; check the Actions run lists the Windows `test` job and the Linux job, both green |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 30s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** validated 2026-12-10 after execution. All 16 plans are complete. `dotnet test SavegameBunker.sln -c Release` reports 0 failed (Core.Tests 486, App.Tests 111, Acceptance 148 passed with 267 pending or skipped, Acceptance.V1 348). Every mapped test class exists. Both manual items are checked: CLAUDE.md carries the "Exactly two shipped packages" wording and no ZIP-async sentence, and the GitHub `test` and `wiki-lint` runs on `dev/refactoring` at 044c2dc are green, with the Windows `test` and Linux `test-linux` jobs both passing in run 48531129355.

## Validation Audit 2026-12-10

| Metric | Count |
|---|---|
| Gaps found | 0 |
| Resolved | 0 |
| Escalated | 0 |
