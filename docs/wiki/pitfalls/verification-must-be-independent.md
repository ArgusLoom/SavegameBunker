---
type: pitfall
description: "Why an archive check that derives its expectation from the same walk, or compares only names and lengths, proves nothing, and what v1's backup and restore verification compare instead"
last_verified: 2026-12-11
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/BackupService.cs#L648-L745@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L848-L920@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L141-L168@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - ../sources/dotnet-zip-and-file-apis.md
  - 5c94f3c
  - b10d3fa
  - 61a8a6e
  - e40fd20
  - 030053d
verified_by:
  - BHV-BACKUP-007
  - BHV-BACKUP-008
  - BHV-RESTORE-011
  - BHV-RESTORE-013
  - BHV-RESTORE-014
  - BHV-RESTORE-017
  - BHV-BACKUP-269
  - BHV-BACKUP-270
  - BHV-BACKUP-275
---

# Verification must be independent

## Trap

Calling a backup "verified" when the check cannot disagree with the thing it checks. Three versions of this appeared in
v1: the expected file set came from the same walk that wrote the archive; the comparison covered names and lengths but
not content; and the check threw instead of reporting.

## Symptom

- A subtree that the walk could not read was missing from the archive and from the expected set, so the archive
  verified clean and was reported as a plain success ([case](../cases/2026-11-17-incomplete-walk-verified-clean.md),
  `5c94f3c`).
- A file torn mid-write kept its length, so name-and-length verification passed it, and .NET 10 does not check an
  entry's CRC-32 on read ([case](../cases/2026-11-17-torn-file-passed-verification.md), `b10d3fa`).
- The verification demanded files the backup had knowingly skipped, which would have re-created the abort through the
  back door (`61a8a6e`), and a path form mismatch turned a skip into a false hard failure (`e40fd20`).
- A verification that threw for an archive held open by another program skipped restore's cleanup of its extracted copy
  (`43c065b`); a duplicate entry name made the expected-set dictionary throw (`030053d`, see
  [ZIP entry names](zip-entry-names.md)).
- A name-and-length-only mode survived in v1 only for tests; production never ran it
  (`.planning/codebase/CONCERNS.md@v1.0.2`, "Old-format verification helper used only by tests").

## Why it happens

Verification is written last and tempted to reuse the producer's machinery, which makes it agree with the producer by
construction. Size and name checks are cheap and look sufficient. And a check that can throw is written as if it
cannot, because its callers are inside a `try` that already cleans up.

## What works

- Backup: the archive pass hashes every file with SHA-256 while copying it (one extra hash pass, no second read), then
  the finished archive is reopened, the save folder is walked again, and names (case-insensitive), lengths and the
  decompressed content hash of each entry are compared. The knowingly skipped paths are subtracted from the expected
  set, in its key form (`src/SavegameBunker/Services/BackupService.cs#L648-L745@v1.0.2`).
- Restore: the same method pointed the other way. There are no stored hashes, so it hashes the archive entry and the
  extracted file and compares them, before the swap and never after.
- The method returns a detail string for every failure, including an archive that cannot be opened, so the caller's
  cleanup always runs.
- Verification is deliberate and expensive (the archive is the only copy, and the platform does not check content on
  read); the concerns note says to keep it (`.planning/codebase/CONCERNS.md@v1.0.2`, "Every backup reads the save data
  several times").

## Rebuild checklist

- [ ] Verification re-reads the save folder after the write and compares names, lengths and content hashes; a test
  flips one byte inside an entry and keeps its length, which v1 has no test for ([torn file case](../cases/2026-11-17-torn-file-passed-verification.md)).
- [ ] The skipped paths that verification subtracts are the same list the warning shows, in the key form of the expected
  set, and a test holds a file open during the backup and expects a warning, not a failure (BHV-BACKUP-008).
- [ ] Verification returns a detail and never throws: a test holds the archive open or feeds a truncated archive and
  expects a named failure with the temp folder removed (BHV-RESTORE-013, BHV-RESTORE-014, BHV-RESTORE-017).

- [ ] v2 verifier (Phase 4): `ArchiveVerifier` reads every entry to the end and compares its SHA-256 and length with
  the manifest, holds the archive to exact membership, and treats legacy archives by names and lengths only
  (BHV-BACKUP-269, BHV-BACKUP-270, BHV-BACKUP-275 on [Backup engine](../behaviors/backup-engine.md)). The expected set
  comes from the manifest, never from the walk that wrote the archive.

## Distilled from

- [Archive layout](../concepts/archive-layout.md), [Restore swap](../behaviors/restore-swap.md),
  [The save folder is never left half-written](../invariants/save-folder-never-half-written.md)
- Cases [incomplete walk verified clean](../cases/2026-11-17-incomplete-walk-verified-clean.md) and
  [torn file passed verification](../cases/2026-11-17-torn-file-passed-verification.md); commits `5c94f3c`, `b10d3fa`,
  `61a8a6e`, `e40fd20`, `030053d`
