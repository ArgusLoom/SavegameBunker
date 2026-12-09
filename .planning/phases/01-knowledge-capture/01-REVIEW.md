---
phase: 01-knowledge-capture
reviewed: 2026-12-09T00:00:00Z
depth: deep
files_reviewed: 66
files_reviewed_list:
  - .gitattributes
  - .github/workflows/test.yml
  - .github/workflows/wiki-lint.yml
  - .gitignore
  - SavegameBunker.sln
  - scripts/check-test-skips.ps1
  - scripts/inventory-v1-tests.ps1
  - scripts/lint-wiki.ps1
  - scripts/skip-allowance.json
  - scripts/test-scripts.ps1
  - scripts/test-vocabulary.psd1
  - .planning/phases/01-knowledge-capture/check-returns-merged.ps1
  - src/SavegameBunker/SavegameBunker.csproj
  - tests/SavegameBunker.Acceptance.V1/*.cs and SavegameBunker.Acceptance.V1.csproj (19 files, V1Driver*.cs and V1MessageMap.cs read in full)
  - tests/SavegameBunker.Acceptance/Contracts/*.cs (9 files; changed regions and the Robustness, Paths and Backup helpers read in full, the rest scanned)
  - tests/SavegameBunker.Acceptance/Driver/*.cs (8 files; CommonRecords, IEngineDriver, IBackupDriver, IStatusDriver read in full)
  - tests/SavegameBunker.Acceptance/FixtureIntegrity/FixtureIntegrityTests.cs
  - tests/SavegameBunker.Acceptance/Infrastructure/DecisionSkipReason.cs
  - tests/SavegameBunker.Acceptance/InfrastructureTests/DecisionSkipReasonTests.cs
  - tests/SavegameBunker.Acceptance/LayoutSelfTests/LayoutGeneratorSelfTests.cs
  - tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs
  - tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs
  - tests/SavegameBunker.Acceptance/Layouts/CloudPlaceholderProbe.cs
  - tests/SavegameBunker.Acceptance/Layouts/FileHold.cs
  - tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs
  - tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj
  - tests/SavegameBunker.Acceptance/World/ArchiveInspector.cs
  - tests/SavegameBunker.Acceptance/World/RecordingProgress.cs
  - tests/SavegameBunker.Acceptance/World/TempRoot.cs
  - tests/SavegameBunker.Acceptance/World/TestWorld.cs
  - tests/SavegameBunker.FixtureGen/Program.cs
  - tests/SavegameBunker.FixtureGen/SavegameBunker.FixtureGen.csproj
findings:
  critical: 0
  warning: 0
  info: 0
  total: 0
  necessity: 0
status: clean
---

# Phase 1: Code Review Report

**Reviewed:** 2026-12-09
**Depth:** deep
**Files Reviewed:** 66 (scope as listed above)
**Status:** clean

## Summary

Iteration 3 of the review loop. I read the iteration 1 and 2 reviews and fix reports, then checked the four iteration-2 fixes (`aaa3783`, `5fdd831`, `71b5abb`, `6cc59e5`) for regressions and gaps, then made one more pass over the rest of the scope. I found no defect with a concrete failure scenario.

All reviewed files meet quality standards. No issues found.

What I ran, to verify rather than assume:

- `scripts/lint-wiki.ps1 -ExitGate on`: 0 errors, 1 known warning (the empty `verified_by` on `no-registry.md`, which is documented and waits for Phase 2). `scripts/test-scripts.ps1`: 64 passed, 0 failed.
- `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release --logger trx`: 348 passed, 25 skipped, 0 failed. `scripts/check-test-skips.ps1 -MinV1Results 1` on that real TRX: 373 results, 25 skips accepted, 0 failed. I removed the scratch TRX folder afterwards and confirmed no `sbk-*` folder remains in `%TEMP%` and no process was left running.
- A count of `[Fact]`/`[Theory]` lines against `Trait("Behavior"` lines in each contract file: equal in all eight contracts. No contract uses a multi-line attribute, a `Skip =` argument or a preprocessor line, so the lint's line-based attribute scan sees every contract test.

Iteration-2 fixes, checked:

- **ContractCompletenessTests (aaa3783).** `Type.IsVisible` is false for an `internal` class nested in a public class, which is what xUnit's discovery needs. The check sits after the count and name checks in the `else if` chain, so each defect is reported once. The complete-contract test uses the real `ScanContract`/`ScanContract_V1` pair, which is public. The new hidden sample is abstract in its public base and internal in its subclass, so xUnit runs neither. The live run shows no result for any sample.
- **lint-wiki attribute order (5fdd831).** `[\[,]\s*(Fact|Theory)\b` on the string-blanked line catches `[Fact]`, `[Trait(...)] [Fact]`, `[Trait(...), Fact]` and `[Theory, InlineData(...)]`, and does not match `MemberData(nameof(Fact))` or a trait value. The fall-through that strips leading `[...]` groups is unchanged and reaches the method rule for the single-line forms. The three new fixtures run in the 64 self-tests.
- **TempRoot sweep (71b5abb).** The `Interlocked.Exchange` makes the sweep run once per process however many xUnit classes call `Create` in parallel; a second caller does not wait for the sweep and cannot be touched by it, because a root is only a candidate when its creation time is more than six hours old, and every root a live test holds was created minutes ago. A concurrent test process is protected by the same age rule, against a 30-minute CI timeout. The name filter (`sbk-` plus 8 lower-case hex digits) leaves other folders alone, a junction named like a root is unlinked and not entered, and a directory deleted between enumeration and the age check reads as 1601 and then does not exist, so nothing is removed twice. Every exception the sweep can raise on the paths it takes is an `IOException` or `UnauthorizedAccessException`, which `SweepOnce` swallows. The two new self-tests sweep a scratch root, not the real temp folder.
- **PathsContract guard (6cc59e5).** `Path.GetRelativePath` is case-insensitive on Windows, returns a rooted result across drives, and returns `.`, not a `..` form, for the profile itself, so the skip fires only when the folder is outside the profile. A sibling profile such as `Juri2` no longer passes as inside `Juri`. BHV-PATHS-017, 024 and 025 share the helper, and the skip reason uses `known-folder`, which the gate accepts.

Cross-file chains rechecked in this pass and found sound: `V1Driver.LoadAsync` to `V1MessageMap.Map` to the gate's decision and platform rules; `Capabilities` probe reasons against `PlatformCapabilities`; `LayoutGenerator.EnsureInsideTestRoot` bounds and its link walk; `CreateJunction` argument list, timeout and process kill; the `TransientSharingViolation` release ordering and its self-tests; `test.yml` concurrency group against the `release.yml` caller; the `wiki-lint.yml` path filters against the sources the lint reads.

Not reported, by design: `TransientSharingViolation` has no caller outside its self-tests, which the owner kept for UD-3 and recorded in the wiki; the intermittent v1 test `MainViewModelBusyTests.Two_overlapping_row_backups...` is known; `src/` and `tests/SavegameBunker.Tests` are frozen at v1.0.2.

---

_Reviewed: 2026-12-09_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: deep_
