---
phase: 04
review: 04-REVIEW.md
titles: json
findings:
  - id: WR-01
    severity: warning
    disposition: fixed
    title: "One archive name near the date limits makes the whole game folder \"unreadable\""
  - id: WR-02
    severity: warning
    disposition: fixed
    title: "A manifest time before 1601 passes parse and verification, then throws from extraction"
  - id: IN-01
    severity: info
    disposition: deferred
    title: "`changedWhileRead` is written and never read"
  - id: IN-02
    severity: info
    disposition: fixed
    title: "The verifier matches entries case-insensitively, the extractor case-sensitively"
  - id: IN-03
    severity: info
    disposition: deferred
    title: "A game with one permanently unreadable file gets a new `-partial` archive on every run"
  - id: IN-04
    severity: info
    disposition: deferred
    title: "`DeleteTree` removes every reparse-flagged entry as a link, but `ReparseRules` says cloud folders are content"
  - id: IN-05
    severity: info
    disposition: deferred
    title: "`BackupRootUnavailable` can name the catalog file or an empty string as \"the backup folder\""
  - id: IN-06
    severity: info
    disposition: deferred
    title: "`LegacyComparer` can return a negative `Elapsed`"
  - id: IN-07
    severity: info
    disposition: deferred
    title: "Free space is reported for the drive root, not for a mounted-folder volume"
  - id: IN-08
    severity: info
    disposition: deferred
    title: "Duplicated constants and helpers invite drift"
  - id: IN-09
    severity: info
    disposition: deferred
    title: "Three smaller gaps in the \"never throws\" funnel and the clock rule"
  - id: R2-IN-01
    severity: info
    disposition: deferred
    title: "Newest-first by write time is only as good as the timestamps that survive a copy"
  - id: R2-IN-02
    severity: info
    disposition: deferred
    title: "The relocator copy is not flushed to disk before it is verified and published"
  - id: R2-IN-03
    severity: info
    disposition: deferred
    title: "`CopyNewAsync` keeps only the read-only attribute, but the listing includes hidden and system archives"
  - id: R2-IN-04
    severity: info
    disposition: deferred
    title: "A root that was never created reads the same as an offline one, so a first-time root change fails"
  - id: R2-IN-05
    severity: info
    disposition: deferred
    title: "A stray unreadable `.zip` keeps a v1-only game on \"not fully checked\""
open: 0
total: 16
recorded: 2026-12-11T23:45:00.000Z
---

# Phase 04: Code Review Disposition

This ledger records the deep review (round 3, all 44 source files of the phase, diff base `8d91085`). Its ids
restart at 01, so the five info findings that round 2 (`aade525`) left open are kept under `R2-` ids. Round 2's
two warnings are fixed (123edc4, 6287194), and round 3 confirms both fixes are complete. `04-REVIEW-FIX.md`
records the round 3 fixes. Every open finding was triaged on 2026-12-11 on the owner's delegation:
nothing is open, and each deferral names the phase that takes it.

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| WR-01 | warning | fixed | commit 79b5db9 (BHV-BACKUP-345) |
| WR-02 | warning | fixed | commit c9a2761 (BHV-BACKUP-202) |
| IN-01 | info | deferred | cleanup only, no behaviour impact; take it with the next change to BackupEngine |
| IN-02 | info | fixed | commit 3073499 (BHV-BACKUP-269), fixed by owner request |
| IN-03 | info | deferred | accepted: a save set with an unreadable file is not fully backed up, so a new partial archive each run is honest; revisit with Phase 6 retention |
| IN-04 | info | deferred | Phase 5: fix with ReparseRules.IsDirectoryLink before restore calls DeleteDirectoryAsync; OneDrive UAT (STATE.md Phase 5 note) |
| IN-05 | info | deferred | Phase 7: message wording of BackupRootUnavailable belongs with the root-change UI |
| IN-06 | info | deferred | cosmetic: Elapsed is display-only; take it with the next LegacyComparer change |
| IN-07 | info | deferred | accepted: mounted-folder backup roots are rare; the free-space check stays advisory |
| IN-08 | info | deferred | cleanup only; no drift today |
| IN-09 | info | deferred | Phase 5: close the never-throws gaps together with the restore funnel |
| R2-IN-01 | info | deferred | accepted: write-time ordering is documented; archive names carry the stamp |
| R2-IN-02 | info | deferred | Phase 7: flush the relocator copy before verify (STATE.md Phase 5 note) |
| R2-IN-03 | info | deferred | Phase 7: with the relocator work |
| R2-IN-04 | info | deferred | Phase 7: a never-created root must not read as offline (STATE.md Phase 5 note) |
| R2-IN-05 | info | deferred | accepted: "not fully checked" is the safe verdict for an unreadable archive |

Dispositions: `open` (recorded, not yet triaged), `fixed`, `skipped`, `deferred`.
