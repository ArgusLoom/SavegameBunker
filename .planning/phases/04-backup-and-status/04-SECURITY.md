---
phase: "04"
slug: "backup-and-status"
status: verified
# threats_open = count of OPEN threats at or above workflow.security_block_on severity (the blocking gate)
threats_open: 0
asvs_level: 1
created: "2026-12-11"
---

# Phase 04 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail.

---

## Trust Boundaries

| Boundary | Description | Data Crossing |
|----------|-------------|---------------|
| Save folders → engine | The walker, hasher and archive writer read folders the catalog names; they may hold links, hostile names, unreadable or online-only files | File names, metadata and contents of the user's save data (private, not secret) |
| Backup root → engine | The store, verifier, status and relocator read archives in a folder the user chose; any archive there may be damaged, renamed, foreign or crafted | ZIP entries and the reserved manifest (untrusted input) |
| Engine → backup root | Publish, sweep, delete and relocation write in that folder, which may also hold the user's other files | Archives and staging files |
| Build → shipped app | Packages that reach the output | Dependency code |

---

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|-----------|----------|-----------|----------|-------------|------------|--------|
| T-04-01 | Tampering | Diff.Compare path keys | medium | mitigate | `WindowsPathComparer` keys in `Diff.cs` (ordinal ignore-case, no NFC folding since review WR-07) | closed |
| T-04-02 | Repudiation | BackupNeed / status verdict | medium | mitigate | `NotFullyChecked` in `StatusEngine`/`BackupNeed`; counts as needing a backup (A8, UAT test 1) | closed |
| T-04-03 | Tampering | ManifestJson.Parse paths | high | mitigate | `ArchiveEntryPath.Validate` in `ManifestJson`, `ArchiveWriter`, `ArchiveVerifier`; duplicate refusal | closed |
| T-04-04 | Denial of service | ManifestJson.Parse size | medium | mitigate | `Manifest.MaxBytes` checked in `ManifestJson` and `ArchiveStore` | closed |
| T-04-05 | Spoofing | broken v2 archive read as legacy | high | mitigate | `ArchiveManifestInvalid` in `ArchiveStore`; reserved entry means v2, no legacy fallback | closed |
| T-04-06 | Tampering | SnapshotWalker link handling | high | mitigate | `ReparseRules` in `SnapshotWalker`; symlink rows pass on the Linux leg and on CI windows-latest (UAT test 4) | closed |
| T-04-07 | Information disclosure | SnapshotWalker names | medium | mitigate | Refused names recorded unreadable (BHV-BACKUP-228, 229) | closed |
| T-04-08 | Repudiation | access denied read as empty | high | mitigate | `Unreadable` in `SnapshotWalker`, never Missing or empty (BAK-08, deny-ACL rows) | closed |
| T-04-09 | Denial of service | Hasher on a locked tree | medium | mitigate | Single-attempt row in `HasherTests` | closed |
| T-04-10 | Spoofing | ReadManifestAsync legacy fallback | high | mitigate | Same control as T-04-05 in `ArchiveStore` (BHV-BACKUP-253, 255) | closed |
| T-04-11 | Denial of service | manifest entry size | medium | mitigate | Bounded read to `Manifest.MaxBytes + 1` in `ArchiveStore` | closed |
| T-04-12 | Denial of service | archive open retry | low | mitigate | `MaxAttempts` × `RetryDelay` on the injected clock, sharing violations only (`ArchiveOpener`, `PhysicalFileOperations`) | closed |
| T-04-13 | Tampering | delete path | medium | accept | See accepted risk AR-04-01; since review IN-02 `DeleteAsync` also refuses a name not ending in `.zip` | closed |
| T-04-14 | Tampering | ArchiveVerifier membership | high | mitigate | Exact membership under `WindowsPathComparer` in `ArchiveVerifier` | closed |
| T-04-15 | Tampering | silent payload corruption | high | mitigate | SHA-256 re-hash of every entry in `ArchiveVerifier` (C3) | closed |
| T-04-16 | Denial of service | verifier on a hostile zip | medium | mitigate | Read errors map to Corrupt/Unreadable; shared damaged-ZIP filter (BHV-BACKUP-337); streamed payload | closed |
| T-04-17 | Information disclosure | spike output | low | mitigate | Spike README path-free (04-05 verify step) | closed |
| T-04-18 | Tampering | overlap before backup | high | mitigate | `RequireDisjointAsync` before sweep, walk and write in `BackupEngine` | closed |
| T-04-19 | Tampering | replacing an archive | high | mitigate | `PublishNewAsync` never replaces; bounded name ladder (BHV-BACKUP-022) | closed |
| T-04-20 | Denial of service | stale staging files | low | mitigate | Sweep limited to the engine's own `.<32 hex>.zip.tmp` names (`IsEngineStagingName`, re-review WR-01, BHV-BACKUP-343) | closed |
| T-04-21 | Repudiation | unverified archive published | high | mitigate | Verifier runs on the staging file before publish; failure deletes it (crash-harness rows) | closed |
| T-04-22 | Spoofing | manifest claims equality | high | mitigate | Live SHA-256 plus full payload re-verification before reuse in `BackupEngine` | closed |
| T-04-23 | Repudiation | metadata-only skip | high | mitigate | "Unchanged" needs the Content level (OD18); touch and same-length rows | closed |
| T-04-24 | Information disclosure | cache key | low | accept | See accepted risk AR-04-02 | closed |
| T-04-25 | Repudiation | false "up to date" | high | mitigate | Exact time (A1), `NotFullyChecked` for unreadable data and, since review WR-05, for an unreadable v2 archive without mtime fallback | closed |
| T-04-26 | Denial of service | one bad archive | medium | mitigate | Manifest read failure skips that baseline (corrupt-newest row) | closed |
| T-04-27 | Information disclosure | OneDrive hydration by status | medium | mitigate | Counting-wrapper rows in `StatusEngineTests`/`ReuseTests`; real-provider check deferred to before Phase 9 (UAT test 3) | closed |
| T-04-28 | Tampering | relocator overwrite | high | mitigate | `PublishNewAsync` in `ArchiveRelocator`; same-named different file is a conflict | closed |
| T-04-29 | Tampering | corrupted copy | high | mitigate | Copy verified like a fresh backup and compared by whole-file SHA-256 with its source before publish (`ArchiveRelocator`) | closed |
| T-04-30 | Denial of service | relocating into itself | medium | mitigate | `IsSameOrInside` both ways before any write; roots compared as absolute paths, not through links (owner default accepted in UAT test 1; the content comparison keeps a link harmless) | closed |
| T-04-31 | Information disclosure | scan opening files | low | mitigate | Metadata-only walk; zero-opens row in `KnownGamesScannerTests` | closed |
| T-04-32 | Repudiation | exit figure | medium | mitigate | Figure read from the gate output (306/357 Windows, 271/357 Linux), never edited | closed |
| T-04-33 | Information disclosure | SPEC/DECISIONS text | low | mitigate | No user path or machine detail written | closed |
| T-04-SC | Tampering | package installs (every plan) | high | mitigate | No package added; App ships exactly WPF-UI 4.3.0 and CommunityToolkit.Mvvm 8.4.2, Core none; `ShippedPackageTests` | closed |

*Status: open · closed · open — below high threshold (non-blocking)*
*Severity: critical > high > medium > low — only open threats at or above workflow.security_block_on count toward threats_open*
*Disposition: mitigate (implementation required) · accept (documented risk) · transfer (third-party)*

---

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---------|------------|-----------|-------------|------|
| AR-04-01 | T-04-13 | Delete takes a path the listing produced and removes one named `.zip` file through the seam, never a folder; v1 parity | planner (04-04), recorded at audit | 2026-12-11 |
| AR-04-02 | T-04-24 | The proven-equal cache lives in memory for one session and holds only paths, lengths and times the user's own walk produced | planner (04-07), recorded at audit | 2026-12-11 |

---

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|------------|---------------|--------|------|--------|
| 2026-12-11 | 34 | 34 | 0 | Claude (orchestrator, ASVS L1 grep-level; register authored at plan time, auditor not required) |

---

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
- [x] `status: verified` set in frontmatter

**Approval:** verified 2026-12-11
