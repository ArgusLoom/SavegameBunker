---
phase: 03
review: 03-REVIEW.md
titles: json
findings:
  - id: CR-01
    severity: critical
    disposition: fixed
    title: "A hand edit made between the D-01 compare and the write is overwritten, and the .bak does not hold it"
  - id: WR-01
    severity: warning
    disposition: fixed
    title: "SaveAsync writes whatever the caller passes; invalid or duplicate entries make the file self-damaged"
  - id: WR-02
    severity: warning
    disposition: fixed
    title: "Cancellation after the file is written throws out of SaveAsync, and a cancelled write leaves its temp behind"
  - id: WR-03
    severity: warning
    disposition: fixed
    title: "The safety copy is once per session, so a hand edit adopted by a D-02 reload is not protected"
  - id: WR-04
    severity: warning
    disposition: fixed
    title: "A save does not re-check unchanged games against a newly added archive folder"
  - id: WR-05
    severity: warning
    disposition: skipped
    title: "Generality without instantiation, a static root that App already provides"
  - id: IN-01
    severity: info
    disposition: fixed
    title: "WindowsIdentity is not disposed"
  - id: IN-02
    severity: info
    disposition: fixed
    title: "Fire-and-forget marker write can finish after the exit clear, and OnExit lets non-timeout errors skip the guard dispose"
  - id: IN-03
    severity: info
    disposition: fixed
    title: "The \"every path went through GetFullPath\" invariant is false for \\\\?\\ inputs"
  - id: IN-04
    severity: info
    disposition: skipped
    title: "Loopback detection knows only localhost, loopback addresses and the NetBIOS machine name"
  - id: IN-05
    severity: info
    disposition: fixed
    title: "ResolveCatalogPath calls Path.GetFullPath unguarded"
  - id: IN-06
    severity: info
    disposition: fixed
    title: "BHV-CATALOG-059 asserts wall-clock and process-wide allocation limits"
---

# Phase 03 Code Review Disposition

One row per finding in 03-REVIEW.md. `open` means not yet triaged.
