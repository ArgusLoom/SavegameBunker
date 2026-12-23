---
phase: 08-remaining-ui
plan: 16
subsystem: ui
tags: [documentation, spec, decisions, verdict-band]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: "Every Phase 8 surface as built (08-01 to 08-15)"
provides:
  - "No 'Not available yet' in the window or in Strings.resx"
  - "SPEC.md describes the Phase 7 and 8 window and the deferred accessibility items"
  - "DECISIONS.md rows for Phase 8 D-02 to D-05"
affects: [08-17, 08-18]

requirements: [APP-13, APP-14]
requirements-completed: []
plan_head_before: 9367fb7ba2dcaf6849e5616cbf31ae73c2c8d571
plan_head_after: 99bdbc7aa78bdc752f3daf83b0bfce9552786113
commits: 3
actuals:
  tokens: 2900
  tasks: 2
  commits: 3

key-files:
  modified:
    - src/SavegameBunker.App/Views/VerdictBandView.xaml
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/ViewModels/VerdictBandViewModelTests.cs
    - SPEC.md
    - docs/DECISIONS.md
    - .planning/WISHLIST.md
    - .planning/phases/06-design/06-UI-SPEC.md
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/log.md

key-decisions:
  - "The band walk is its own behaviour, BHV-UI-303; BHV-UI-142 was already rewritten by 08-08 and stays"
  - "DECISIONS.md had no session-only theme entry; D-01 is noted on the settings.json row instead of getting a row of its own"
  - "SPEC.md says the v2 build opens the web guide, without naming when an offline copy ships"

coverage:
  - id: D1
    description: "No placeholder is left in the window"
    requirement: "APP-13"
    verification:
      - kind: integration
        ref: "tests/SavegameBunker.App.Tests/ViewModels/VerdictBandViewModelTests.cs (BHV-UI-303)"
        status: pass
    human_judgment: false
  - id: D2
    description: "SPEC.md and DECISIONS.md describe what Phase 8 built and what stays deferred"
    verification:
      - kind: other
        ref: "Task 2 grep checks and scripts/lint-wiki.ps1"
        status: pass
    human_judgment: true
    rationale: "Public wording; the greps check presence, not correctness"
---

# Phase 8 Plan 16: The last placeholder and the public description

The last "Not available yet" is gone from the app, and SPEC.md, DECISIONS.md and the wishlist describe the window as Phase 8 built it.

## Commits

| Hash | Subject |
|------|---------|
| a03c606 | test(08-16): the fallback style of a band button still says Not available yet |
| 6a525db | feat(08-16): remove the last Not available yet from the window |
| 99bdbc7 | docs(08-16): SPEC, DECISIONS and the wishlist say what Phase 8 built |

## TDD Gate Compliance

- RED (`a03c606`): 18 tests, 1 failed, `Assert.Null() Failure` on the tooltip of an unmapped action, actual "Not available yet".
- The part of the test that walks every `BandAction` passed at red, because every value already had a trigger. To see that it looks at the buttons, the `CheckAgain` trigger was broken by a temporary XAML change: the test failed and named `CheckAgain`.
- A first form of the test built each button from the item template alone. No trigger applied there, so it was replaced before the commit by the realised band.
- The evidence was read from the test logs. `gsd_run check tdd-red-evidence` was not run (no adapter for `dotnet test` output).
- GREEN (`6a525db`). No refactor commit.

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- Task 1 filter: 70 passed, 0 failed. `git grep -l Phase8_NotAvailable -- src tests`: nothing, exit 1.
- Full App suite, two halves one after the other: views 253 passed, 0 failed; rest 1086 passed, 8 skipped, 0 failed.
- Task 2: `grep -cE "Phase 8 D-0[2345]" docs/DECISIONS.md` 4; `Alt access keys` in SPEC.md 1; `Not available yet` in SPEC.md 0.
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- The name of the profile folder does not occur in SPEC.md, DECISIONS.md or WISHLIST.md (T-08-31).
- Not run: Core tests and the acceptance suites (no Core file changed), and no real app check (the only change in the app is a tooltip no button reaches).

## Deviations from Plan

**1. [Rule 3] The plan's premise about D-01.** It asks to link D-01 to an existing session-only entry in DECISIONS.md; there is none. D-01 is noted on the `settings.json` row, in the SPEC theme bullet and on the wishlist item.

**2. BHV-UI-142 was not touched.** 08-08 had already rewritten it. The new walk has its own entry, BHV-UI-303.

**3. SPEC.md beyond the plan's list:** bullets for PCGamingWiki, About and dialog and menu scrolling; one sentence on the two buttons under the list; the non-goal about backup management now names the v2 detail pane. The comment at the top of `VerdictBandView.xaml` was corrected.

**4. The delete refusal is described as built,** wider than D-02: an unreadable or refused journal blocks deleting for every game (08-12).

## README.md: sentences about v1 that v2 changes (not edited, cutover is Phase 9)

| Line | What differs in v2 |
|------|--------------------|
| 22, 43, 109-110 | "Scan" is called "Find games" |
| 46 | drag and drop now opens "Add a game"; check the wording at cutover |
| 126-127 | "Switch theme" is now "Follow Windows", "Light", "Dark" in the Settings menu |

## Open

- Owner acceptance (08-18): read the new SPEC bullets. D-03, D-04 and D-05 are marked "owner to confirm" in DECISIONS.md.
- SPEC.md's High Contrast limitation in "Known limits" still describes v1's behaviour. What v2 shows under a High Contrast scheme was not checked.

APP-13 and APP-14 are not marked complete: 08-17 still holds them.

## Known Stubs

None.

## Threat Flags

None.

## Self-Check: PASSED

The three commits are ancestors of HEAD; the listed files exist.
