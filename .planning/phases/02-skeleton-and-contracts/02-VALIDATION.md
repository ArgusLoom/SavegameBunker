---
phase: "2"
slug: "skeleton-and-contracts"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: false) (#2117)
status: draft
nyquist_compliant: false
wave_0_complete: false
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

Requirement-level map from research; the planner refines task IDs.

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| TBD | TBD | 1 | ARCH-01 | — | `legacy/` props isolate strictness; old Tests project gone | architecture | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~Architecture"` | ❌ W0 | ⬜ pending |
| TBD | TBD | 1-2 | ARCH-02 | — | Core references no Windows API; only Acceptance.V1 references `legacy/` | architecture | same filter | ❌ W0 | ⬜ pending |
| TBD | TBD | 2 | ARCH-03 | — | Strict props apply to every v2 csproj | architecture | same filter | ❌ W0 | ⬜ pending |
| TBD | TBD | 2 | ARCH-04 | — | Each ban category fails a build; compliant control builds | fixture build | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~BanFixtures"` | ❌ W0 | ⬜ pending |
| TBD | TBD | 2 | ARCH-05 | — | Entries resolve; default-deny; exemption and P/Invoke allowlists | unit + fixture | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~BanGuards"` | ❌ W0 | ⬜ pending |
| TBD | TBD | 5 | ARCH-06 | — | CI jobs, names, gate flags | script + first CI run | `pwsh scripts/test-scripts.ps1` | partial | ⬜ pending |
| TBD | TBD | 4 | ARCH-07 | — | Leaf copies obey rules; `PathResolver` over `KnownFolderValues` | unit + Paths contract | `dotnet test tests/SavegameBunker.Acceptance --filter "FullyQualifiedName~PathsContract_V2"` | ❌ W0 | ⬜ pending |
| TBD | TBD | 2 | ARCH-08 | — | CLAUDE.md wording | manual | diff review | manual-only | ⬜ pending |
| TBD | TBD | 3 | CONT-01 | — | `GameId` rejects unsafe/reserved ids; no escape from `backupRoot` | unit | `dotnet test tests/SavegameBunker.Core.Tests --filter "FullyQualifiedName~GameIdTests"` | ❌ W0 | ⬜ pending |
| TBD | TBD | 3 | CONT-02 | — | `ArchiveName` round-trips v1/v2 names; ordering | unit | `... --filter "FullyQualifiedName~ArchiveNameTests"` | ❌ W0 | ⬜ pending |
| TBD | TBD | 3 | CONT-03 | — | Entry-path validator and comparer reject the corpus (NFC canary, reserved names) | unit (Linux + Windows) | `... ~ArchiveEntryPathTests` / `~WindowsPathComparerTests` | ❌ W0 | ⬜ pending |
| TBD | TBD | 3 | CONT-04 | — | Every error code has a `.resx` string | App test (Windows) | `dotnet test tests/SavegameBunker.App.Tests --filter "FullyQualifiedName~ResxCoverage"` | ❌ W0 | ⬜ pending |
| TBD | TBD | 3 | CONT-05 | — | No wall-clock API; fake clock works | fixture + unit | `... ~TimeProviderTests` | ❌ W0 | ⬜ pending |
| TBD | TBD | 3 | CONT-06 | — | Cancellation maps to `Cancelled`; cleanup under `CancellationToken.None` | unit | `... ~CancellationTests` | ❌ W0 | ⬜ pending |
| TBD | TBD | 3 | CONT-07 | — | Throttled progress carries operation id | unit | `... ~ProgressTests` | ❌ W0 | ⬜ pending |
| TBD | TBD | 3 | CONT-08 | — | Seam members marked; decorator counts, injects, goes dead | unit + reflection | `... ~FileOperationsSeamTests` / `~FaultInjectionTests` | ❌ W0 | ⬜ pending |
| TBD | TBD | 4 | CONT-09 | — | Canonicalizer contract (portable + Windows impl) | contract | `... ~PathCanonicalizerContract` | ❌ W0 | ⬜ pending |
| TBD | TBD | 4 | CONT-10 | — | Result types factory-only; exhaustive switch | unit + compile fixture | `... ~EnsureBackupResultTests` | ❌ W0 | ⬜ pending |
| TBD | TBD | 5 | CONT-11 | — | Queue: busy rejection, pre-emption, cancel, ordered observer | deterministic unit | `... ~OperationQueueTests` | ❌ W0 | ⬜ pending |
| TBD | TBD | 5 | CONT-12 | — | V2Driver reports `pending:` per op; Paths passes; none failed | acceptance + gate | `dotnet test tests/SavegameBunker.Acceptance -c Release` then the gate | ❌ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `tests/SavegameBunker.Core.Tests/` — architecture tests, ban guards, seam/fault harness, value types, queue
- [ ] `tests/SavegameBunker.App.Tests/` — resx coverage, Windows canonicalizer contract run
- [ ] `tests/fixtures/api-bans/{Violating,Compliant}/` — own `Directory.Build.props`/`.editorconfig`
- [ ] `tests/Directory.Build.props`, `tests/.editorconfig`, `src/Directory.Build.props`, `src/.editorconfig`, `build/BannedSymbols.*.txt`
- [ ] `scripts/check-test-skips.ps1` (`_V2`-only pending rule, `-MinV2Results`) + self-test fixtures; `scripts/test-vocabulary.psd1` (`windows-paths`); `scripts/skip-allowance.json` (unbuilt slices)
- [ ] `tests/SavegameBunker.Acceptance/Driver/V2Driver*.cs`, `Pending.cs`, `*_V2` classes, `_V2` completeness guard
- [ ] Platform-gating of the 3 Linux-failing Phase 1 self-tests
- [ ] Framework install: none new; Docker for local Linux reproduction

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| CLAUDE.md says "exactly two shipped packages" and drops the stale ZIP-async sentence | ARCH-08 | Prose wording | Review the CLAUDE.md diff |
| First CI run on GitHub matches the job matrix | ARCH-06 | Needs a real workflow run | Push the branch; check the Actions run lists the Windows `test` job and the Linux job, both green |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 30s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
