---
phase: "3"
slug: "catalog"
status: verified
# threats_open = count of OPEN threats at or above workflow.security_block_on severity (the blocking gate)
threats_open: 0
asvs_level: 1
created: "2026-12-10"
---

# Phase 3 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail.
> Register authored at plan time in `03-01-PLAN.md` `<threat_model>`; verified at ASVS L1 (grep depth).

---

## Trust Boundaries

| Boundary | Description | Data Crossing |
|----------|-------------|---------------|
| hand-edited catalog to Core parser | The catalog file is user-edited and untrusted in size, shape and content | catalog JSON, paths |
| file system to layout check | Links, junctions, subst, mapped drives and network shares decide where a path really points | resolved paths |
| other processes to catalog file | Editors, sync clients and a second app copy may change or hold the file between load and save | catalog bytes |
| other logon sessions and users to the mutex name | The Global namespace is shared across sessions on the machine | mutex name (user SID) |
| marker file to second-instance notice | A file under Local AppData supplies text for a message box | one catalog path |

---

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|-----------|----------|-----------|----------|-------------|------------|--------|
| T-03-01 | Denial of service | CatalogFile parse | medium | mitigate | `MaxCatalogBytes` in `Catalog/CatalogFile.cs`, `CatalogSession.cs`; BHV-CATALOG-057 in `CatalogLoadTests.cs` | closed |
| T-03-02 | Tampering | LayoutChecker | high | mitigate | `GetFinalPathNameByHandleW` in `App/Infrastructure/WindowsPathCanonicalizer.cs`; BHV-LAYOUT-015..018 in `LayoutWindowsFixtureTests.cs` | closed |
| T-03-03 | Denial of service | BoundedCanonicalizer | medium | mitigate | `ResolveTimeLimit` in `Layout/LayoutChecker.cs`, `EngineServices.cs`; BHV-LAYOUT-009/010 in `LayoutCheckerTests.cs` | closed |
| T-03-04 | Tampering | CatalogSession.SaveAsync | high | mitigate | D-01 baseline compare; BHV-CATALOG-022/039/040 in `CatalogWriterTests.cs`, `CatalogContract.cs` | closed |
| T-03-05 | Tampering | catalog and .bak writes | medium | mitigate | `WriteDurableAsync` / `ReplaceFileAsync` in `CatalogService.cs`, `CatalogSession.cs`; BHV-CATALOG-053 in `CatalogFaultTests.cs` | closed |
| T-03-06 | Denial of service | SingleInstanceGuard | low | accept | See Accepted Risks Log (AR-03-01) | closed |
| T-03-07 | Spoofing | open-catalog marker | low | mitigate | Capped one-line read in `CatalogFile.cs` / `CatalogService.cs`; BHV-INSTANCE-006 in `OpenCatalogMarkerTests.cs` | closed |
| T-03-08 | Information disclosure | OperationError detail | low | mitigate | User text only from `Error_<Code>` strings in `App/Properties/Strings.resx` | closed |
| T-03-09 | Tampering | compare-to-replace window | low | accept | See Accepted Risks Log (AR-03-02); documented in SPEC.md | closed |
| T-03-SC | Tampering | package installs | low | accept | See Accepted Risks Log (AR-03-03) | closed |

*Status: open · closed · open — below high threshold (non-blocking)*
*Severity: critical > high > medium > low — only open threats at or above workflow.security_block_on count toward threats_open*
*Disposition: mitigate (implementation required) · accept (documented risk) · transfer (third-party)*

---

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---------|------------|-----------|-------------|------|
| AR-03-01 | T-03-06 | Another local user could pre-create `Global\SavegameBunker.<SID>` and block startup. Needs a second local account, gains nothing beyond refusing startup; OD25 deliberately counts access-denied as running. Re-raised by the automated commit security review on `caf41bc`; unchanged pending owner review of OD25. | owner (OD25, plan time) | 2026-12-10 |
| AR-03-02 | T-03-09 | An editor saving between the D-01 compare and the replace is not detected; the window is milliseconds, the `.bak` holds the pre-session file, and SPEC.md documents the limit (MILESTONE-CONTEXT F3). | owner (plan time) | 2026-12-10 |
| AR-03-03 | T-03-SC | The phase adds no package; the shipped set stays WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2. | owner (plan time) | 2026-12-10 |

*Accepted risks do not resurface in future audit runs.*

---

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|------------|---------------|--------|------|--------|
| 2026-12-10 | 10 | 10 | 0 | gsd-secure-phase orchestrator (L1 short-circuit, no auditor) |

---

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
- [x] `status: verified` set in frontmatter

**Approval:** verified 2026-12-10
