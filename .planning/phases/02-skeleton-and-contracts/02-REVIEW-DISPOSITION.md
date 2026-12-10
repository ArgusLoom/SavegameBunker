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
    disposition: fixed
    title: "`Slot.Cancel` can throw out of `TryStart`/`CancelCurrent` and runs callbacks under a lock"
  - id: WR-02
    severity: warning
    disposition: fixed
    title: "A `%` character in a Known Folder value turns a valid template into \"unresolved variable\""
  - id: WR-03
    severity: warning
    disposition: skipped
    title: "Rooted but not fully qualified templates resolve against the process's current directory"
  - id: WR-04
    severity: warning
    disposition: skipped
    title: "Private `Normalize`/`IsSameOrInside` duplicate `WindowsPathComparer` and skip NFC folding"
  - id: WR-05
    severity: warning
    disposition: fixed
    title: "ZIP entry names are written inconsistently (verbatim value vs `/`-joined segments)"
  - id: WR-06
    severity: warning
    disposition: fixed
    title: "`SizeFormat` rounds up to \"1024.0 KB\" / \"1024.0 MB\" at a unit boundary"
  - id: WR-07
    severity: warning
    disposition: fixed
    title: "`RelativeTimeConverter` ignores `DateTimeKind`"
  - id: WR-08
    severity: warning
    disposition: fixed
    title: "`test-linux-leg.ps1` empties an arbitrary `-ResultsDir` with `Remove-Item -Recurse -Force`"
  - id: WR-09
    severity: warning
    disposition: fixed
    title: "The \"exactly two shipped packages\" test exempts any package with `PrivateAssets=all`"
  - id: WR-10
    severity: warning
    disposition: fixed
    title: "`SourceScan.CodeLines` drops any line that starts with `/*`, which hides code from the only guard in the RS0030-exempt folders"
  - id: WR-11
    severity: warning
    disposition: fixed
    title: "`BanExemptionTests` recognises only the literal `RS0030` key, not category-wide or analyzer-off switches"
  - id: WR-12
    severity: warning
    disposition: fixed
    title: "`KnownFoldersTests` asserts that the Saved Games directory exists"
  - id: IN-01
    severity: info
    disposition: fixed
    title: "`ReadSavedGames` does not free the shell string when the call fails"
  - id: IN-02
    severity: info
    disposition: fixed
    title: "`WindowsPathCanonicalizer` refuses paths over MAX_PATH"
  - id: IN-03
    severity: info
    disposition: fixed
    title: "Ban lists leave a few mutation and clock APIs open"
  - id: IN-04
    severity: info
    disposition: fixed
    title: "`WaitUntilAsync` in the queue tests spins forever"
  - id: IN-05
    severity: info
    disposition: fixed
    title: "CLAUDE.md shows `test-linux-leg.ps1` without its mandatory parameter"
  - id: IN-06
    severity: info
    disposition: fixed
    title: "The skip gate echoes the test name unsanitised"
open: 19
total: 19
recorded: 2026-12-10T14:59:56.241Z
---

# Phase 02: Code Review Disposition

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| CR-01 | critical | fixed | orchestrator 2026-12-10: CancelCurrent leaves the token live in Finishing; test A_cancel_after_EnterFinishing_leaves_the_body_token_uncancelled |
| WR-01 | warning | fixed | 82bedbd: CancelAsync runs callbacks off the caller thread and outside the slot lock |
| WR-02 | warning | fixed | f06812a: unresolved tokens decided on the template in one pass |
| WR-03 | warning | skipped | owner 2026-12-10: keep v1 behaviour (rooted-not-qualified and drive-relative templates resolve against the process's current drive or folder); documented in SPEC.md, backupRoot field |
| WR-04 | warning | skipped | f06812a: not applicable; NFC folding in ToTemplate would template an NFD folder to a different folder (NTFS keeps both); comment corrected, test pins it |
| WR-05 | warning | fixed | cbafe97: ZIP names written and looked up in their forward-slash form |
| WR-06 | warning | fixed | 2da4e80: a value rounding to 1024 moves up one unit |
| WR-07 | warning | fixed | 05f39a7: UTC values converted with the clock local zone |
| WR-08 | warning | fixed | e8524bf: only *.trx files are deleted; ResultsDir defaults under the repo |
| WR-09 | warning | fixed | 900ca36: only BannedApiAnalyzers is exempt, by name |
| WR-10 | warning | fixed | e836664: only lines wholly comment are dropped |
| WR-11 | warning | fixed | 1ada8f3: guards for category/global severities, RunAnalyzers and AdditionalFiles |
| WR-12 | warning | fixed | 4ebe7f9: existence of Saved Games no longer asserted |
| IN-01 | info | fixed | f90df21: path freed on failure too |
| IN-02 | info | fixed | fd0eddc: extended-length prefix for CreateFileW |
| IN-03 | info | fixed | 7888c15: Process (Core), MemoryMappedFile, FileSystemAclExtensions, timed waits banned |
| IN-04 | info | fixed | 05e9994: unbounded wait removed |
| IN-05 | info | fixed | e8524bf: ResultsDir has a default |
| IN-06 | info | fixed | 3d92bce: newlines collapsed in echoed test names |

Dispositions: `open` (recorded, not yet triaged), `fixed`, `skipped`, `deferred`.
Set `deferred` by hand and put the reason in the Source cell; both are preserved. A `|` in the reason is kept as prose and escaped on the next run.
Re-running the gate keeps every row it can. A row the current review no longer reports is kept and its Source cell flagged, so a finding does not leave this record silently. ONE exception: when a finding id is REUSED by a different finding, the earlier decision cannot keep a row — the id is taken — and it is dropped. A RECORDED decision (anything but `open`) is named on the console when that happens; a row still at `open` is replaced silently, because `open` records no decision to lose.
