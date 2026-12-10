---
phase: "2"
slug: "skeleton-and-contracts"
status: verified
# threats_open = count of OPEN threats at or above workflow.security_block_on severity (the blocking gate)
threats_open: 0
asvs_level: 1
created: "2026-12-10"
---

# Phase 2 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail.
> The register merges the `<threat_model>` blocks of the 16 plans. T-02-SC recurs in every plan
> and is one row here. Evidence is grep-depth (ASVS level 1). The gsd-security-auditor verified
> it on 2026-12-10.

---

## Trust Boundaries

| Boundary | Description | Data Crossing |
|----------|-------------|---------------|
| Archive → filesystem | ZIP entry names in a backup archive become paths on extract | Untrusted entry names (zip-slip, reserved names, case and Unicode collisions) |
| Catalog → backup root | A game id from the catalog names a folder under `backupRoot` | User-edited id (path escape) |
| Core → disk | Every mutation goes through the `IFileOperations` seam | Writes, moves, deletes; reparse points |
| App → native | P/Invoke into shell32, ole32, user32 and kernel32 | Paths and handles (DLL search order) |
| Build → shipped output | Ban lists, analyzers and package set decide what can ship | API usage, package references |
| CI → repository | GitHub Actions jobs build and gate every push | Action code, workflow token, skip gate |
| Queue → observer | Operation state is delivered to UI observers | Ordered state; re-entrancy, deadlock |

---

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|-----------|----------|-----------|----------|-------------|------------|--------|
| T-02-01 | Tampering | scripts/check-test-skips.ps1 | high | mitigate | `pending:` only in `_V2` classes and allowance slices; `-MinV1Results`/`-MinV2Results` floors; fail-closed fixtures | closed |
| T-02-02 | Tampering | legacy/ | medium | mitigate | `legacy/` props and `.editorconfig` isolate strictness; `StrictnessTests`; move commit 72dd423 is renames | closed |
| T-02-03 | Information disclosure | scripts/test-linux-leg.ps1 | low | accept | Read-only mount, TRX-only output (see log) | closed |
| T-02-04 | Elevation of privilege | App P/Invoke | medium | mitigate | `DefaultDllImportSearchPaths(System32)` on all 5 imports; CA5392 not suppressed | closed |
| T-02-05 | Tampering | ShippedPackageTests | medium | mitigate | Evaluated items via `MsBuildProbe.GetItems`; unmapped `src/` project fails | closed |
| T-02-06 | Tampering | strictness | medium | mitigate | `StrictnessTests.Every_v2_project_evaluates_strict` + non-empty set guard | closed |
| T-02-07 | Tampering | build/BannedSymbols.*.txt | high | mitigate | Ids from `DocIdUniverse`; 12 violating fixtures assert `error RS0030`; compliant controls | closed |
| T-02-08 | Elevation of privilege | src/.editorconfig exemptions | high | mitigate | Exactly two RS0030 `none` sections; per-file exemption proven by fixture | closed |
| T-02-09 | Tampering | registry access | medium | mitigate | `BannedSymbols.Registry.txt`; registry fixture; assembly-reference tests | closed |
| T-02-10 | Tampering | nested fixture builds | low | accept | Repository-owned fixtures, no custom targets (see log) | closed |
| T-02-11 | Tampering | ban lists | high | mitigate | `BanListGuardTests`: entries resolve, default-deny, no overlap, no duplicates | closed |
| T-02-12 | Elevation of privilege | RS0030 silencing | high | mitigate | `BanExemptionTests`: allowlist, no pragma/SuppressMessage, no NoWarn, generated code not excluded | closed |
| T-02-13 | Elevation of privilege | P/Invoke | high | mitigate | `PInvokeInventoryTests` pins 5 imports; Core declares no native code | closed |
| T-02-14 | Tampering | App Views/Infrastructure | medium | mitigate | `AppExemptFolderScanTests` token scan (alias residual accepted, see log) | closed |
| T-02-15 | Information disclosure | OperationError.Detail | low | mitigate | `Messages.Describe` never shows `Detail`; `MessagesTests` | closed |
| T-02-16 | Tampering | Messages.Describe | medium | mitigate | resx text is the only format string; brace-injection tests | closed |
| T-02-17 | Denial of service | ProgressThrottle | low | mitigate | Locked, interval-throttled forwarding; `ProgressTests` | closed |
| T-02-18 | Spoofing | IPathCanonicalizer callers | high | mitigate | Null on relative, empty, failed, cycle, missing drive; shared contract on both implementations | closed |
| T-02-19 | Tampering | WindowsPathCanonicalizer handle | medium | mitigate | `CreateFileW` with access 0, share all, OPEN_EXISTING, backup semantics | closed |
| T-02-20 | Denial of service | link walk | low | mitigate | `MaxLinkHops = 40` in both canonicalizers | closed |
| T-02-21 | Tampering | GameId | high | mitigate | `[a-z0-9-]` only, reserved names refused; direct-child-of-root test | closed |
| T-02-22 | Tampering | ArchiveEntryPath (zip-slip) | high | mitigate | Hard-coded Windows rules; hostile-names corpus test; crafted ZIP fixtures | closed |
| T-02-23 | Spoofing | ArchiveName.Parse | medium | mitigate | ASCII shape check, invariant exact parse, bounded sequence; `ArchiveNameTests` | closed |
| T-02-24 | Elevation of privilege | seam bypass | high | mitigate | Mutation bans + single-file exemption; `FileOperationsSeamTests` reflection guard | closed |
| T-02-25 | Denial of service | lock retry | low | mitigate | 5 attempts, injected clock, only sharing/lock HResults | closed |
| T-02-26 | Tampering | DeleteDirectory | high | mitigate | Reparse points deleted as links; symlink and junction tests | closed |
| T-02-27 | Tampering | ExtractArchive | high | mitigate | Plan validated first; inside-destination check; `CreateNew`; four extract tests | closed |
| T-02-28 | Tampering | known-games.json | low | mitigate | Embedded resource, SHA-256 equality with the reviewed legacy file; id and template tests | closed |
| T-02-29 | Spoofing | WikiUrl | medium | mitigate | Constant host prefix, escaped query, https-only `IsAllowed`; `WikiUrlTests` | closed |
| T-02-30 | Spoofing | HelpPath | low | mitigate | Language limited to `de`/`en`; fixed path and URL shape | closed |
| T-02-31 | Denial of service | DriveHints | low | mitigate | Probe only Fixed/Removable; Network excluded | closed |
| T-02-32 | Spoofing | outcome unions | medium | mitigate | `private protected` constructors, factory-only, sealed cases; `OutcomeFactoryTests` | closed |
| T-02-33 | Tampering | RestoreGate | high | mitigate | `RestoreGate.MayContinue` via `Match`; theory over all cases | closed |
| T-02-34 | Denial of service | OperationQueue | medium | mitigate | Single slot, `Busy`, sweep pre-emption; 32-way race test | closed |
| T-02-35 | Tampering | observer ordering | medium | mitigate | Versioned outbox, single deliverer; ordering test | closed |
| T-02-36 | Tampering | actions in test.yml | high | mitigate | All `uses:` SHA-pinned; `CiWorkflowTests` | closed |
| T-02-37 | Elevation of privilege | workflow token | medium | mitigate | `permissions: contents: read`, no secrets; `CiWorkflowTests` | closed |
| T-02-38 | Repudiation | skip gate | high | mitigate | Gate runs in both jobs with floors; missing-script guard; `CiWorkflowTests` | closed |
| T-02-39 | Tampering | capability skips | medium | mitigate | Skip is the first statement; vocabulary-checked; bad-capability fixture | closed |
| T-02-40 | Denial of service | observer callback | medium | mitigate | Outbox drained outside the lock; no-lock and no-reentry tests | closed |
| T-02-SC | Tampering | NuGet installs | low | mitigate / accept | Shipped set pinned by `ShippedPackageTests`; analyzers `PrivateAssets="all"`; test packages only under `tests/` | closed |

*Status: open · closed · open — below high threshold (non-blocking)*
*Severity: critical > high > medium > low — only open threats at or above workflow.security_block_on count toward threats_open*
*Disposition: mitigate (implementation required) · accept (documented risk) · transfer (third-party)*

---

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---------|------------|-----------|-------------|------|
| AR-02-01 | T-02-03 | The Linux leg runs in a local container with the tree mounted read-only and writes only TRX files; no network service or secret is involved (plan 02-01) | plan 02-01 | 2026-12-09 |
| AR-02-02 | T-02-10 | Ban fixtures are repository-owned projects without custom targets, restored from nuget.org like the solution (plan 02-03) | plan 02-03 | 2026-12-09 |
| AR-02-03 | T-02-SC | Plans 02-01 and 02-04 to 02-15 add no package; 02-01 uses the official `mcr.microsoft.com/dotnet/sdk:10.0` image | plans 02-01, 02-04 to 02-15 | 2026-12-09 |
| AR-02-04 | T-02-14 | A token scan can be evaded by a using alias such as `using F = System.IO.File;`. The assembly-reference tests are the second layer, and the residual risk is accepted for the two exempt App folders | plan 02-04 | 2026-12-09 |

*Accepted risks do not resurface in future audit runs.*

Carry-forward (not open): plan 02-07 asks that T-02-21 and T-02-22 be re-verified in phase 5 (restore)
against the crafted `hostile-names.zip`, `case-pair.zip` and `nfc-nfd.zip` fixtures. Plan 02-06 added the
kernel32 imports `CreateFileW` and `GetFinalPathNameByHandleW`, which 02-04's prose does not name. They
are covered by T-02-04 and the T-02-13 allowlist.

---

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|------------|---------------|--------|------|--------|
| 2026-12-10 | 41 | 41 | 0 | gsd-security-auditor (sonnet), execute-phase verify:post |

---

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
- [x] `status: verified` set in frontmatter

**Approval:** verified 2026-12-10
