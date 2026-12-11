---
phase: 04
review: 04-REVIEW.md
titles: json
findings:
  - id: WR-01
    severity: warning
    disposition: open
    title: "\"Newest archive\" is ordered by local wall-clock stamps, so a zone change or DST fold picks the wrong archive"
  - id: WR-02
    severity: warning
    disposition: fixed
    title: "`PublishNewAsync` has no sharing-violation retry, so a transient lock fails a finished, verified backup"
  - id: WR-03
    severity: warning
    disposition: fixed
    title: "The relocator cannot cancel inside a copy; the documented behaviour is false"
  - id: WR-04
    severity: warning
    disposition: fixed
    title: "Relocation reports success when the source root is missing or offline"
  - id: WR-05
    severity: warning
    disposition: open
    title: "Status falls back to v1's mtime rule when a v2 manifest cannot be read, and that rule can answer \"up to date\""
  - id: WR-06
    severity: warning
    disposition: open
    title: "`EnsureBackupAsync` and `StatusEngine.CheckAsync` throw for a game missing from the catalog, against the stated contract"
  - id: WR-07
    severity: warning
    disposition: skipped
    title: "The NFC/NFD name rule silently drops a real file from every backup"
  - id: IN-01
    severity: info
    disposition: open
    title: "Manifest read and verifier map truncation differently"
  - id: IN-02
    severity: info
    disposition: open
    title: "`ArchiveStore.DeleteAsync` deletes any existing file path it is given"
  - id: IN-03
    severity: info
    disposition: open
    title: "Duplicated staging suffix literal and duplicated `Attempt` class"
  - id: IN-04
    severity: info
    disposition: open
    title: "Necessity: generality without instantiation, `Hasher.FillAsync(only)`"
  - id: IN-05
    severity: info
    disposition: open
    title: "Verification failure shows the staging file's GUID name and drops the cause"
  - id: IN-06
    severity: info
    disposition: open
    title: "`BulkRunRules` can claim \"all succeeded\" for a run that did not cover all targets"
  - id: IN-07
    severity: info
    disposition: open
    title: "A read-only source archive leaves undeletable staging files in the new folder"
  - id: IN-08
    severity: info
    disposition: open
    title: "Acceptance driver collapses distinct outcomes"
open: 13
total: 15
recorded: 2026-12-11T13:59:06.764Z
---

# Phase 04: Code Review Disposition

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| WR-01 | warning | open | - |
| WR-02 | warning | fixed | 04-REVIEW-FIX.md |
| WR-03 | warning | fixed | 04-REVIEW-FIX.md |
| WR-04 | warning | fixed | 04-REVIEW-FIX.md |
| WR-05 | warning | open | - |
| WR-06 | warning | open | - |
| WR-07 | warning | skipped | 04-REVIEW-FIX.md |
| IN-01 | info | open | - |
| IN-02 | info | open | - |
| IN-03 | info | open | - |
| IN-04 | info | open | - |
| IN-05 | info | open | - |
| IN-06 | info | open | - |
| IN-07 | info | open | - |
| IN-08 | info | open | - |

Dispositions: `open` (recorded, not yet triaged), `fixed`, `skipped`, `deferred`.
Set `deferred` by hand and put the reason in the Source cell; both are preserved. A `|` in the reason is kept as prose and escaped on the next run.
Re-running the gate keeps every row it can. A row the current review no longer reports is kept and its Source cell flagged, so a finding does not leave this record silently. ONE exception: when a finding id is REUSED by a different finding, the earlier decision cannot keep a row — the id is taken — and it is dropped. A RECORDED decision (anything but `open`) is named on the console when that happens; a row still at `open` is replaced silently, because `open` records no decision to lose.
