---
phase: 02
review: 02-REVIEW.md
titles: json
findings:
  - id: CR-01
    severity: critical
    disposition: fixed
    title: "A cancel request still cancels the body's token in the Finishing phase"
  - id: WR-01
    severity: warning
    disposition: open
    title: "`Slot.Cancel` can throw out of `TryStart`/`CancelCurrent` and runs callbacks under a lock"
  - id: WR-02
    severity: warning
    disposition: open
    title: "A `%` character in a Known Folder value turns a valid template into \"unresolved variable\""
  - id: WR-03
    severity: warning
    disposition: open
    title: "Rooted but not fully qualified templates resolve against the process's current directory"
  - id: WR-04
    severity: warning
    disposition: open
    title: "Private `Normalize`/`IsSameOrInside` duplicate `WindowsPathComparer` and skip NFC folding"
  - id: WR-05
    severity: warning
    disposition: open
    title: "ZIP entry names are written inconsistently (verbatim value vs `/`-joined segments)"
  - id: WR-06
    severity: warning
    disposition: open
    title: "`SizeFormat` rounds up to \"1024.0 KB\" / \"1024.0 MB\" at a unit boundary"
  - id: WR-07
    severity: warning
    disposition: open
    title: "`RelativeTimeConverter` ignores `DateTimeKind`"
  - id: WR-08
    severity: warning
    disposition: open
    title: "`test-linux-leg.ps1` empties an arbitrary `-ResultsDir` with `Remove-Item -Recurse -Force`"
  - id: WR-09
    severity: warning
    disposition: open
    title: "The \"exactly two shipped packages\" test exempts any package with `PrivateAssets=all`"
  - id: WR-10
    severity: warning
    disposition: open
    title: "`SourceScan.CodeLines` drops any line that starts with `/*`, which hides code from the only guard in the RS0030-exempt folders"
  - id: WR-11
    severity: warning
    disposition: open
    title: "`BanExemptionTests` recognises only the literal `RS0030` key, not category-wide or analyzer-off switches"
  - id: WR-12
    severity: warning
    disposition: open
    title: "`KnownFoldersTests` asserts that the Saved Games directory exists"
  - id: IN-01
    severity: info
    disposition: open
    title: "`ReadSavedGames` does not free the shell string when the call fails"
  - id: IN-02
    severity: info
    disposition: open
    title: "`WindowsPathCanonicalizer` refuses paths over MAX_PATH"
  - id: IN-03
    severity: info
    disposition: open
    title: "Ban lists leave a few mutation and clock APIs open"
  - id: IN-04
    severity: info
    disposition: open
    title: "`WaitUntilAsync` in the queue tests spins forever"
  - id: IN-05
    severity: info
    disposition: open
    title: "CLAUDE.md shows `test-linux-leg.ps1` without its mandatory parameter"
  - id: IN-06
    severity: info
    disposition: open
    title: "The skip gate echoes the test name unsanitised"
open: 19
total: 19
recorded: 2026-12-10T14:59:56.241Z
---

# Phase 02: Code Review Disposition

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| CR-01 | critical | fixed | orchestrator 2026-12-10: CancelCurrent leaves the token live in Finishing; test A_cancel_after_EnterFinishing_leaves_the_body_token_uncancelled |
| WR-01 | warning | open | - |
| WR-02 | warning | open | - |
| WR-03 | warning | open | - |
| WR-04 | warning | open | - |
| WR-05 | warning | open | - |
| WR-06 | warning | open | - |
| WR-07 | warning | open | - |
| WR-08 | warning | open | - |
| WR-09 | warning | open | - |
| WR-10 | warning | open | - |
| WR-11 | warning | open | - |
| WR-12 | warning | open | - |
| IN-01 | info | open | - |
| IN-02 | info | open | - |
| IN-03 | info | open | - |
| IN-04 | info | open | - |
| IN-05 | info | open | - |
| IN-06 | info | open | - |

Dispositions: `open` (recorded, not yet triaged), `fixed`, `skipped`, `deferred`.
Set `deferred` by hand and put the reason in the Source cell; both are preserved. A `|` in the reason is kept as prose and escaped on the next run.
Re-running the gate keeps every row it can. A row the current review no longer reports is kept and its Source cell flagged, so a finding does not leave this record silently. ONE exception: when a finding id is REUSED by a different finding, the earlier decision cannot keep a row — the id is taken — and it is dropped. A RECORDED decision (anything but `open`) is named on the console when that happens; a row still at `open` is replaced silently, because `open` records no decision to lose.
