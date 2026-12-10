---
status: complete
phase: 03-catalog
source: [03-VERIFICATION.md]
started: 2026-12-11T00:00:00Z
updated: 2026-12-11T00:30:00Z
---

## Current Test

[testing complete]

## Tests

### 1. Second copy of the app shows the notice and exits (CAT-06)
expected: The second copy shows the notice naming the first copy's catalog and exits with code 0; closing the first copy removes open-catalog.txt.
result: pass
source: live run 2026-12-11 — app started twice (with and without a catalog path); the second copy showed "SavegameBunker is already running with the games list <path>" naming the first copy's catalog (read via UI Automation), exited with code 0 after OK; open-catalog.txt was gone after the first copy closed

### 2. 8.3 and SMB-loopback spellings are mapped (CAT-03)
expected: BHV-LAYOUT-017 and BHV-LAYOUT-018 run without skipping and pass on the windows-latest CI leg.
result: pass
source: CI run 48672681724 on 77b8205, windows-latest — App.Tests 138 passed, 0 skipped (locally 130 passed / 8 skipped incl. BHV-LAYOUT-017/018), so both ran and passed

## Summary

total: 2
passed: 2
issues: 0
pending: 0
skipped: 0
blocked: 0

## Gaps
