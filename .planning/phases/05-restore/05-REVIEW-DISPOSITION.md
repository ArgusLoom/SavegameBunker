---
phase: 05
review: 05-REVIEW.md
titles: json
findings:
  - id: CR-01
    severity: critical
    disposition: fixed
    title: "A top-level `.savegamebunker` folder in the save folder is deleted with no copy anywhere"
  - id: CR-02
    severity: critical
    disposition: fixed
    title: "A journal that cannot be read is treated as untrustworthy: silent delete, and no block on a new restore"
  - id: WR-01
    severity: warning
    disposition: fixed
    title: "The error codes returned after a swap failure state things that did not happen"
  - id: WR-02
    severity: warning
    disposition: fixed
    title: "Links inside the save folder are removed by a restore and nothing says so"
  - id: WR-03
    severity: warning
    disposition: fixed
    title: "A journals folder that cannot be observed reads as \"no journals\""
  - id: WR-04
    severity: warning
    disposition: fixed
    title: "A cancel whose cleanup fails returns plain `Cancelled` and leaves a blocking journal"
  - id: WR-05
    severity: warning
    disposition: fixed
    title: "The confirmation prompt carries the caller's archive record, not the one read from disk"
  - id: WR-06
    severity: warning
    disposition: fixed
    title: "A partial archive whose name was changed is restored as a complete one"
  - id: WR-07
    severity: warning
    disposition: fixed
    title: "`RestoreRecovery` keeps per-call state in instance fields on a shared public object"
  - id: WR-08
    severity: warning
    disposition: fixed
    title: "Impossible-state guard: `IsCancelled` checks on results that are never cancelled"
  - id: IN-01
    severity: info
    disposition: open
    title: "A save folder template with a trailing separator makes the leftover scan look inside the folder"
  - id: IN-02
    severity: info
    disposition: open
    title: "The leftover report includes folders that recovery still owns"
  - id: IN-03
    severity: info
    disposition: open
    title: "The open-journal check compares targets for equality only"
  - id: IN-04
    severity: info
    disposition: open
    title: "An archive folder that cannot be listed is reported as \"archive not found\""
  - id: IN-05
    severity: info
    disposition: open
    title: "The acceptance driver collapses distinct failures and drops `RecoveryPending`"
---

# Phase 05 review disposition
