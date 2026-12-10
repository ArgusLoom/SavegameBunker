---
status: testing
phase: 03-catalog
source: [03-VERIFICATION.md]
started: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:00:00Z
---

## Current Test

number: 1
name: Second copy of the app shows the notice and exits (CAT-06)
expected: |
  Start the built app twice, with and without a catalog path. The second copy shows
  "SavegameBunker is already running with the games list <path>" naming the first copy's
  catalog, and exits with code 0. Closing the first copy removes open-catalog.txt.
awaiting: user response

## Tests

### 1. Second copy of the app shows the notice and exits (CAT-06)
expected: The second copy shows the notice naming the first copy's catalog and exits with code 0; closing the first copy removes open-catalog.txt.
result: [pending]

### 2. 8.3 and SMB-loopback spellings are mapped (CAT-03)
expected: BHV-LAYOUT-017 and BHV-LAYOUT-018 run without skipping and pass on the windows-latest CI leg.
result: [pending]

## Summary

total: 2
passed: 0
issues: 0
pending: 2
skipped: 0
blocked: 0

## Gaps
