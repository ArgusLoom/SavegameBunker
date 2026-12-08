---
type: case
description: "Verification compared entry names and lengths only, so a file torn mid-write with a surviving length passed on both backup and restore"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - b10d3fa
  - src/SavegameBunker/Services/BackupService.cs#L648-L745@v1.0.2
  - src/SavegameBunker/Services/RestoreService.cs#L150-L168@v1.0.2
  - .planning/codebase/CONCERNS.md@v1.0.2
  - ../sources/dotnet-zip-and-file-apis.md
---

# A torn file passed verification

- **Status:** fixed in v1; v2 must keep the content check
- **Severity:** medium to high: a corrupt save could be written, verified as good, and restored over a working one
- **Found:** 2026-11-17, in the post-release audit rounds (item A3 in the commit subject; the audit text is not in the repository)
- **Fixed in:** `b10d3fa`
- **Area:** backup and restore verification

## Symptom

An archive could hold a file whose bytes did not match the source and still be reported as a verified backup. No
corrupt backup in use is recorded; this is the gap the audit found in the check.

## Root cause

Verification compared entry names and lengths. A file rewritten by its game while the backup read it can be torn, with
new bytes at the front and old bytes behind, and keep its length. The ZIP format stores a CRC-32 per entry, but .NET
10 does not validate it when an entry is read, so reading the archive back would not have caught it either
(`b10d3fa` commit message; `.planning/codebase/CONCERNS.md@v1.0.2`, "Target framework on .NET 10 LTS";
[.NET ZIP and file APIs](../sources/dotnet-zip-and-file-apis.md)).

## How it was found

By the audit, as item A3. A reading of the verification step; no failing run is recorded.

## Reproduction

Write an archive entry whose bytes differ from the source file and have the same length, then run the verification.
Before the fix it returns no failure.

## Fix

The archive pass hashes each file with SHA-256 while it is copied, with one extra hash pass and no second read of the
source. Verification re-hashes each entry's decompressed stream and compares it with the recorded hash. Restore has no
recorded hashes, so it hashes the archive entry and the extracted file and compares those, which means extracted but
corrupt content fails before the swap. A verification call without either mode keeps name-and-length behaviour, so
existing archives and other callers are unaffected (`b10d3fa`;
`src/SavegameBunker/Services/BackupService.cs#L648-L745@v1.0.2`).

## Regression guard

No v1 test changes one byte inside an entry and keeps its length, and no BHV entry holds it. The neighbouring guard is
BHV-RESTORE-017 in [Restore swap](../behaviors/restore-swap.md), which proves that a disagreement found after
extraction stops the restore before the swap and names the archive and the file. A v2 test for the content check has to
flip a byte and keep the length; the checklist is on the verification pitfall.

## How to spot this class of problem

A check that compares size and name proves a copy is the right shape, not that it holds the right bytes. When the
platform does not verify content on read, the application has to.

## Related

- [Verification must be independent](../pitfalls/verification-must-be-independent.md)
- [Archive layout](../concepts/archive-layout.md)
- [The save folder is never left half-written](../invariants/save-folder-never-half-written.md)
