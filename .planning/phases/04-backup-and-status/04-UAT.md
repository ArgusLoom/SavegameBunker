---
status: testing
phase: 04-backup-and-status
source: [04-VERIFICATION.md]
started: 2026-12-11T14:03:52.871Z
updated: 2026-12-11T14:03:52.871Z
---

## Current Test

number: 1
name: Owner confirms the 13 pending planner defaults: A1 (exact manifest time compare), A2 (compression stays Optimal), A3 (only 0x8007016A is CloudUnavailable), A4 (Zip64), A6 (legacy stamp zone rule), A7 (scan skips all-unreadable folders), A8 (not fully checked needs a backup), A11 (empty folders in Diff), D-P1 (progress throttle), D-R1 (reuse candidate is the newest complete v2 archive only), the BAK-07 reading, the relocator root check, the sweep-before-reuse order
expected: |
  Each is accepted, or changed in a follow-up. All are recorded in STATE.md and 04-10-SUMMARY.md and are reversible.
awaiting: user response

## Tests

### 1. Owner confirms the 13 pending planner defaults: A1 (exact manifest time compare), A2 (compression stays Optimal), A3 (only 0x8007016A is CloudUnavailable), A4 (Zip64), A6 (legacy stamp zone rule), A7 (scan skips all-unreadable folders), A8 (not fully checked needs a backup), A11 (empty folders in Diff), D-P1 (progress throttle), D-R1 (reuse candidate is the newest complete v2 archive only), the BAK-07 reading, the relocator root check, the sweep-before-reuse order
expected: Each is accepted, or changed in a follow-up. All are recorded in STATE.md and 04-10-SUMMARY.md and are reversible.
result: [pending]

### 2. Review the four skipped code-review warnings: WR-01 (newest archive ordered by local wall-clock stamp: DST fold or zone change can pick an older archive), WR-05 (status falls back to v1's mtime rule when a v2 manifest cannot be read and can answer up to date), WR-06 (EnsureBackupAsync and StatusEngine.CheckAsync throw ArgumentException for a game missing from the catalog, against the IBackupEngine doc), WR-07 (names differing only in NFC/NFD lose one file from every backup; the game is then -partial)
expected: Owner picks the ordering key (WR-01), the verdict on a failed manifest read (WR-05), throw versus failed result (WR-06) and the normalization rule (WR-07), per the recommendations in 04-REVIEW-FIX.md.
result: [pending]

### 3. Manual check with a real OneDrive offline provider (04-VALIDATION.md): Backup and Status of a game whose files are online-only, with the sync client paused or offline
expected: Status never downloads a file; Backup downloads and hashes with progress and cancel; an offline provider reads differently from a locked file (CloudUnavailable).
result: [pending]

### 4. Run the Core and Acceptance suites once on a Windows account with symlink privilege (Developer Mode) or rely on the Linux CI leg
expected: The symlink and junction rows skipped here pass: SnapshotWalker symlinked file and folder skipped and never followed; ComputeSaveDataSize skips a symlinked file and a junction; a save folder containing only a symlinked file is refused as empty.
result: [pending]

### 5. Owner confirms the two new PlatformCapabilities entries (case-sensitive-fs, refused-file-name) in scripts/test-vocabulary.psd1
expected: Accepted; they only let the skip gate recognise two NTFS host-check skips in SnapshotWalkerTests.
result: [pending]

## Summary

total: 5
passed: 0
issues: 0
pending: 5
skipped: 0
blocked: 0

## Gaps
