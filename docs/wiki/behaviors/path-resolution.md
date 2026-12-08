---
type: behavior
description: "Which path-template behaviours the acceptance suite holds, by stable behaviour ID"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - src/SavegameBunker/Services/PathResolver.cs#L40-L140@v1.0.2
  - tests/SavegameBunker.Tests/PathResolverTests.cs#L56-L63@v1.0.2
---

# Path resolution

Entries for how a path template from the catalog becomes an absolute path. The tests hold the
behaviour; this page maps each ID to its test and does not restate the Given/When/Then.

### BHV-PATHS-001 — Forward and back slashes resolve identically
- **Test:** `PathsContract.Forward_and_back_slashes_resolve_identically` (acceptance suite)
- **Ported from:** `PathResolverTests.Forward_and_back_slashes_resolve_identically@v1.0.2`
- **Why it matters:** [SPEC.md](../../../SPEC.md) accepts forward slashes in every path, so a template written either way must name the same folder.
