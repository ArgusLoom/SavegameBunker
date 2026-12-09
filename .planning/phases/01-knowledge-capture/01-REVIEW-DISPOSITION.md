---
phase: 01
review: 01-REVIEW.md
titles: json
findings:
  - id: WR-01
    severity: warning
    disposition: fixed
    title: "ContractCompletenessTests accepts a non-public `_V1` subclass, which xUnit never runs, and the gate floor of 1 cannot catch it"
  - id: WR-02
    severity: warning
    disposition: fixed
    title: "lint-wiki still misses a contract test whose `Trait` attribute comes before `Fact`/`Theory`"
  - id: WR-03
    severity: warning
    disposition: fixed
    title: "`TempRoot.SweepStale` is never called, so the documented mitigation for T-01-07 does not exist"
  - id: WR-04
    severity: warning
    disposition: fixed
    title: "BHV-PATHS-017 still fails hard on a machine whose AppData is redirected outside the profile"
  - id: WR-05
    severity: warning
    disposition: fixed
    title: "`hashFiles` guard lets a change that removes or renames the gate pass silently"
  - id: WR-06
    severity: warning
    disposition: fixed
    title: "wiki-lint path filter misses files the lint reads and links to"
  - id: WR-07
    severity: warning
    disposition: fixed
    title: "Both workflows lack `timeout-minutes` and `concurrency`"
  - id: WR-08
    severity: warning
    disposition: fixed
    title: "`RobustnessContract.cs` contains a literal NUL byte, so git treats it as binary"
  - id: WR-09
    severity: warning
    disposition: fixed
    title: "`CreateJunction` reads stdout before waiting, so its 15-second timeout cannot fire"
  - id: WR-10
    severity: warning
    disposition: fixed
    title: "Layout-generator confinement is lexical only and accepts any `sbk-*` folder"
  - id: WR-11
    severity: warning
    disposition: fixed
    title: "`SweepStale` deletes any `sbk-*` folder, and a self-test runs it on the real temp folder"
  - id: WR-12
    severity: warning
    disposition: fixed
    title: "`A_probe_leaves_nothing_behind` is order-dependent and usually vacuous"
  - id: WR-13
    severity: warning
    disposition: fixed
    title: "Paths contracts fail hard, instead of skipping, on machines with relocated or missing known folders"
  - id: WR-14
    severity: warning
    disposition: fixed
    title: "BHV-ROBUST-019 only detects a write outside the root, it does not confine or clean it"
  - id: WR-15
    severity: warning
    disposition: fixed
    title: "`V1Driver.BackupAsync` maps every unusable backup root to `BackupRootUnavailable` and discards v1's own text"
  - id: WR-16
    severity: warning
    disposition: fixed
    title: "`sources:` forms are prefix matches with no existence check"
  - id: WR-17
    severity: warning
    disposition: fixed
    title: "A relative link written as a Windows drive path bypasses the \"leaves the repository\" rule"
  - id: IN-01
    severity: info
    disposition: fixed
    title: "Skip-gate details: `pending:` slice pattern is unanchored and reasons are echoed into workflow commands"
  - id: IN-02
    severity: info
    disposition: fixed
    title: "Several lint enum checks are case-insensitive and `last_verified` accepts future dates"
  - id: IN-03
    severity: info
    disposition: fixed
    title: "A page counts as indexed when `index.md` links it from a code fence or inline code"
  - id: IN-04
    severity: info
    disposition: fixed
    title: "Comment in `ContractCompletenessTests` contradicts the code"
  - id: IN-05
    severity: info
    disposition: fixed
    title: "A few assertions pass when the behaviour under test did not happen"
  - id: IN-06
    severity: info
    disposition: fixed
    title: "Generality without instantiation: `LayoutGenerator.TransientSharingViolation`"
  - id: IN-07
    severity: info
    disposition: fixed
    title: "`check-returns-merged.ps1` compares by substring and by \"anywhere in the file\""
open: 0
total: 24
recorded: 2026-12-09T12:51:34.787Z
---

# Phase 01: Code Review Disposition

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| WR-01 | warning | fixed | 01-REVIEW-FIX.md (not in the current review) |
| WR-02 | warning | fixed | 01-REVIEW-FIX.md (not in the current review) |
| WR-03 | warning | fixed | 01-REVIEW-FIX.md (not in the current review) |
| WR-04 | warning | fixed | 01-REVIEW-FIX.md (not in the current review) |
| WR-05 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-06 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-07 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-08 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-09 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-10 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-11 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-12 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-13 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-14 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-15 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-16 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| WR-17 | warning | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| IN-01 | info | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| IN-02 | info | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| IN-03 | info | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| IN-04 | info | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| IN-05 | info | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| IN-06 | info | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |
| IN-07 | info | fixed | 01-REVIEW-FIX.iter1.md (not in the current review) |

Dispositions: `open` (recorded, not yet triaged), `fixed`, `skipped`, `deferred`.
Set `deferred` by hand and put the reason in the Source cell; both are preserved. A `|` in the reason is kept as prose and escaped on the next run.
Re-running the gate keeps every row it can. A row the current review no longer reports is kept and its Source cell flagged, so a finding does not leave this record silently. ONE exception: when a finding id is REUSED by a different finding, the earlier decision cannot keep a row — the id is taken — and it is dropped. A RECORDED decision (anything but `open`) is named on the console when that happens; a row still at `open` is replaced silently, because `open` records no decision to lose.
