---
status: complete
phase: 04-backup-and-status
source: [04-VERIFICATION.md]
started: 2026-12-11T14:03:52.871Z
updated: 2026-12-11T18:38:31.075Z
---

## Current Test

[testing complete]

## Tests

### 1. Owner confirms the 13 pending planner defaults: A1 (exact manifest time compare), A2 (compression stays Optimal), A3 (only 0x8007016A is CloudUnavailable), A4 (Zip64), A6 (legacy stamp zone rule), A7 (scan skips all-unreadable folders), A8 (not fully checked needs a backup), A11 (empty folders in Diff), D-P1 (progress throttle), D-R1 (reuse candidate is the newest complete v2 archive only), the BAK-07 reading, the relocator root check, the sweep-before-reuse order
expected: Each is accepted, or changed in a follow-up. All are recorded in STATE.md and 04-10-SUMMARY.md and are reversible.
result: pass
note: "Decided by Claude on the owner's delegation (2026-12-11, owner unavailable). All 13 defaults accepted: each errs toward safety (A1, A8, A11, D-R1 and the BAK-07 reading prefer a needless backup or a verification to a wrong up-to-date), A2/A4/D-P1 are measured, and the sweep-before-reuse order is safe since re-review WR-01 limits the sweep to the engine's own staging names. A6 matters less since first-review WR-01: write time orders archives, the stamp is only a tie-break. A3 stays narrow until test 3 runs. All remain reversible."

### 2. Review the four skipped code-review warnings: WR-01 (newest archive ordered by local wall-clock stamp: DST fold or zone change can pick an older archive), WR-05 (status falls back to v1's mtime rule when a v2 manifest cannot be read and can answer up to date), WR-06 (EnsureBackupAsync and StatusEngine.CheckAsync throw ArgumentException for a game missing from the catalog, against the IBackupEngine doc), WR-07 (names differing only in NFC/NFD lose one file from every backup; the game is then -partial)
expected: Owner picks the ordering key (WR-01), the verdict on a failed manifest read (WR-05), throw versus failed result (WR-06) and the normalization rule (WR-07), per the recommendations in 04-REVIEW-FIX.md.
result: pass
note: "Superseded: the owner decided all four in review fix iteration 2 (c45b3f7); fixed with tests in 22c1bb3, 23aa75d, 0492153, 127cfdf and recorded in SPEC.md and docs/DECISIONS.md. The re-verification (cb984d2) confirms them in the code."

### 3. Manual check with a real OneDrive offline provider (04-VALIDATION.md): Backup and Status of a game whose files are online-only, with the sync client paused or offline
expected: Status never downloads a file; Backup downloads and hashes with progress and cancel; an offline provider reads differently from a locked file (CloudUnavailable).
result: skipped
reason: "Deferred follow-up: needs the owner's real OneDrive with sync paused, which Claude cannot set up unattended (owner unavailable, 2026-12-11). The classification is covered by fakes; run before the Phase 9 cutover and widen A3 if other HResults show up."

### 4. Run the Core and Acceptance suites once on a Windows account with symlink privilege (Developer Mode) or rely on the Linux CI leg
expected: The symlink and junction rows skipped here pass: SnapshotWalker symlinked file and folder skipped and never followed; ComputeSaveDataSize skips a symlinked file and a junction; a save folder containing only a symlinked file is refused as empty.
result: pass
note: "Linux leg in the SDK container (2026-12-11, HEAD 3a24625): Core 917/34/0, Acceptance 326/97/0; SnapshotWalker symlink row and the V2 symlink-only refused-as-empty row ran and passed. CI run 48848701535 on windows-latest (symlink privilege, HEAD e70be3f): Core 948/3/0, Acceptance 373/50/0; ComputeSaveDataSize symlink-and-junction row ran and passed. The only link row still skipped is a Restore row (Phase 5)."

### 5. Owner confirms the two new PlatformCapabilities entries (case-sensitive-fs, refused-file-name) in scripts/test-vocabulary.psd1
expected: Accepted; they only let the skip gate recognise two NTFS host-check skips in SnapshotWalkerTests.
result: pass
note: "Decided by Claude on the owner's delegation (2026-12-11). Accepted: both entries only name the walker's own NTFS host-check skips (BHV-BACKUP-228/229) so the skip gate recognises them; they add no guard or lint and ship nothing."

## Summary

total: 5
passed: 4
issues: 0
pending: 0
skipped: 1
blocked: 0

## Gaps

## Deferred Follow-Ups

- test: 3
  idea: "Manual check with a real OneDrive offline provider: Status never downloads, Backup downloads and hashes with progress and cancel, offline reads as CloudUnavailable; widen A3 if other HResults appear. Run before the Phase 9 cutover."
  deferred_at: 2026-12-11
