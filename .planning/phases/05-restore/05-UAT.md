---
status: testing
phase: 05-restore
source: [05-VERIFICATION.md]
started: 2026-12-16T17:18:33.761Z
updated: 2026-12-16T17:18:33.761Z
---

## Current Test

number: 1
name: Decide the recovery path for a failed rename of the old folder to trash after the new saves are in (CleanLeftover at R5, FinishRestore at R3 with coverage Covered).
expected: |
  Either change the code to match the 05-01 table (finish as Completed with the leftover path and delete the journal), or amend the table and SPEC and accept the override given in the report.
awaiting: user response

## Tests

### 1. Decide the recovery path for a failed rename of the old folder to trash after the new saves are in (CleanLeftover at R5, FinishRestore at R3 with coverage Covered).
expected: Either change the code to match the 05-01 table (finish as Completed with the leftover path and delete the journal), or amend the table and SPEC and accept the override given in the report.
result: [pending]

### 2. Prohibition RST-01 (05-04): restore never deletes or overwrites an archive, on any path.
expected: Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended.
result: [pending]

### 3. Prohibition RST-04 (05-07): restore never moves, deletes or replaces the link itself.
expected: Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended.
result: [pending]

### 4. Prohibition RST-09 (05-01): recovery never silently deletes the folder holding the previous saves without a full proof; trash is never a source.
expected: Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended.
result: [pending]

### 5. Prohibition RST-09 (05-09): no silent recovery action deletes an old or trash folder without a verified, covering safety archive; no action restores from trash.
expected: Owner confirms. Verifier judgment (non-authoritative): held. unverified-prohibition, human review recommended.
result: [pending]

### 6. Backstop RST-07 (05-01): the table's presence rows, safety state and coverage are the complete state space.
expected: Owner accepts the assumption or names a missing dimension. insufficient_spec.
result: [pending]

### 7. Restore a game whose save folder is under a OneDrive-redirected Documents.
expected: The swap succeeds, or fails with a named lock reason and the saves intact.
result: [pending]

### 8. Run RestoreLinkTests elevated on the dev host.
expected: The directory-symlink rows pass rather than skip.
result: [pending]

### 9. Restore over a save folder that holds an online-only OneDrive subfolder.
expected: The aside folder is deleted as content; nothing outside it changes.
result: [pending]

### 10. Mount a spare volume inside a test save folder and restore over it.
expected: The mount point is removed as a link, or the old folder stays as a named leftover; no file on the mounted volume changes.
result: [pending]

## Summary

total: 10
passed: 0
issues: 0
pending: 10
skipped: 0
blocked: 0

## Gaps
