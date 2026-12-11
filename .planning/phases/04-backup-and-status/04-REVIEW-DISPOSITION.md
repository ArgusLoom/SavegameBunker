---
phase: 04
review: 04-REVIEW.md
titles: json
findings:
  - id: WR-01
    severity: warning
    disposition: fixed
    title: "The staging sweep deletes any `*.zip.tmp` in the game folder, and now also read-only ones"
  - id: WR-02
    severity: warning
    disposition: fixed
    title: "`DeleteFileAsync` leaves a read-only file with its flag stripped when the delete then fails"
  - id: IN-01
    severity: info
    disposition: open
    title: "Newest-first by write time is only as good as the timestamps that survive a copy"
  - id: IN-02
    severity: info
    disposition: open
    title: "The relocator copy is not flushed to disk before it is verified and published"
  - id: IN-03
    severity: info
    disposition: open
    title: "`CopyNewAsync` keeps only the read-only attribute, but the listing includes hidden and system archives"
  - id: IN-04
    severity: info
    disposition: open
    title: "A root that was never created reads the same as an offline one, so a first-time root change fails"
  - id: IN-05
    severity: info
    disposition: open
    title: "A stray unreadable `.zip` keeps a v1-only game on \"not fully checked\""
open: 5
total: 7
recorded: 2026-12-11T17:30:00.000Z
---

# Phase 04: Code Review Disposition

This ledger records the re-review (iteration 2, diff base `c0b16ba`). The re-review states that all fifteen findings
of the first review are resolved in the code (fixed, or decided by the owner in review fix iteration 2, `c45b3f7`).
Their ids are reused by the re-review, so their rows are replaced here; `04-REVIEW-FIX.md` keeps their record.

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| WR-01 | warning | fixed | commit 123edc4 (BHV-BACKUP-343) |
| WR-02 | warning | fixed | commit 6287194 (BHV-BACKUP-344) |
| IN-01 | info | open | - |
| IN-02 | info | open | - |
| IN-03 | info | open | - |
| IN-04 | info | open | - |
| IN-05 | info | open | - |

Dispositions: `open` (recorded, not yet triaged), `fixed`, `skipped`, `deferred`.
Set `deferred` by hand and put the reason in the Source cell; both are preserved. A `|` in the reason is kept as prose and escaped on the next run.
Re-running the gate keeps every row it can. A row the current review no longer reports is kept and its Source cell flagged, so a finding does not leave this record silently. ONE exception: when a finding id is REUSED by a different finding, the earlier decision cannot keep a row — the id is taken — and it is dropped. A RECORDED decision (anything but `open`) is named on the console when that happens; a row still at `open` is replaced silently, because `open` records no decision to lose.
