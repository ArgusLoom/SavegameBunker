---
phase: 07-app-shell
verified: 2026-12-28T11:53:00Z
status: passed
score: 5/5 must-haves verified
behavior_unverified: 0
overrides_applied: 1
overrides:
  - must_have: "The phase UAT runs restore cases 7 and 9 for real (ROADMAP, Phase 7 Process)"
    reason: "Not possible on the owner's PC: no OneDrive client is installed and Documents is not redirected. Case 10 ran and passed."
    accepted_by: "owner"
    accepted_at: "2026-12-28T00:00:00Z"
---

# Phase 7: App shell Verification Report

**Status:** passed. Written by the session that ran the acceptance, not by a separate verifier agent. The proof is the owner's acceptance, 07-UAT.md and CI.

| # | Success criterion (short) | Status | Evidence |
|---|---------------------------|--------|----------|
| 1 | Window per UI-SPEC, one-click backup and restore, usable within 1 s with 100 games, reminder and health check (APP-03, APP-11) | VERIFIED | 07-UAT 4.1 to 4.8, 5.1 (448 to 517 ms), UIA-001 to 003, 066 |
| 2 | Enablement from the queue, small view models, App tests for the order-sensitive behaviour (APP-01, APP-02, APP-12) | VERIFIED | `CommandGate`, `ViewModelBoundaryTests`; UIA-022 and 027 on their tests (P2); App.Tests in CI |
| 3 | Cancel, progress with bytes and MB/s, question on close, one count per outcome (APP-04, APP-05, APP-06) | VERIFIED | UIA-026, 058, 059, 063 (step 1 by hand, steps 2 to 4 on their tests, P2) |
| 4 | Recovery prompt, overlap fix, folder change with copy offer, upgrade drill (RST-08, APP-07, APP-08) | VERIFIED | UIA-034, 054 to 057, 064; 07-UAT section 6 with a copy of a real v1 folder |
| 5 | Settings file, Reopen offer, log (APP-09, APP-10) | VERIFIED | UIA-061, 062 |

## Automated checks

CI run 52284032515 on `52b98c1`; the commits after it change only `.planning/`.

| Check | Result |
|-------|--------|
| Windows | Acceptance (V2) 426 passed, 1 skipped, V2 358 of 358; V1 352 passed, 22 skipped; Core 1529 passed, 3 skipped; App 1412 passed; 0 failed |
| Linux | Core 1465 passed, 67 skipped; Acceptance (V2) 374 passed, 53 skipped; 0 failed |
| Wiki lint, local | 0 errors, 0 warnings |

## Not covered

- Restore over online-only OneDrive files and under a redirected Documents folder was never run for real. Unit tests cover the parts that they can.
- The validation audit was not run. The code review of plans 07-08 to 07-13 and the security audit followed on 2026-12-28, after the acceptance (`07-REVIEW.md`, `07-SECURITY.md`); the defects they found are fixed in `e94b56d`, which the CI run above does not cover.
- The known points without a change are in `07-14-SUMMARY.md`.
