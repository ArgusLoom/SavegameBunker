---
phase: 08-remaining-ui
plan: 14
subsystem: ui
tags: [about, user-guide, shell-platform, accessibility]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: "The Scaling helper and the form of ScalingTests (08-02); the https start of the platform (08-05)"
provides:
  - "IShellPlatform.OpenGuide() and GuideOpen"
  - "AboutViewModel.OpenGuideCommand, GuideStatus and GuideStatusIsError"
  - "The link 'Open the user guide' and its status line in About"
affects: [08-17, 09-cutover]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 159c55e32676752349aeb5e7719a06587ece76d3
plan_head_after: ae1bbe9f3ac0d2d4983cb5ef720ab865bfa4160e
commits: 4
actuals:
  tokens: 8800
  tasks: 1
  commits: 4

key-files:
  modified:
    - src/SavegameBunker.App/ViewModels/IShellPlatform.cs
    - src/SavegameBunker.App/Infrastructure/ShellPlatform.cs
    - src/SavegameBunker.App/ViewModels/AboutViewModel.cs
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/Views/AboutView.xaml
    - src/SavegameBunker.App/Views/AboutView.xaml.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - tests/SavegameBunker.App.Tests/Harness/FakePlatform.cs
    - tests/SavegameBunker.App.Tests/ViewModels/AboutTests.cs
    - tests/SavegameBunker.App.Tests/Views/ScalingTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/log.md

key-decisions:
  - "One start of a web address in ShellPlatform with two separate rules: OpenHttps still allows PCGamingWiki only (BHV-UI-266 unchanged), the guide link allows the guide site only"
  - "The guide address is checked on the parsed address: https, host, default port, no user info, path under /SavegameBunker/; the checked form is what is started"
  - "ShellPlatform takes the process start as a constructor argument, so no test starts a browser or a help file"
  - "The status line is a polite live region and raises LiveRegionChanged on every press; where the dialog is too low to show it, it is scrolled into view"

coverage:
  - id: D1
    description: "About has the link 'Open the user guide' left of the log folder link; About stays open and says which copy it opened, or why it did not open, in the error colour"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "AboutTests (BHV-UI-297), ScalingTests (BHV-UI-258, 297)"
        status: pass
    human_judgment: true
    rationale: "That a screen reader speaks the line was not checked"
  - id: D2
    description: "Only the help index beside the app or an address of the guide site is started"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "AboutTests (BHV-UI-298)"
        status: pass
    human_judgment: true
    rationale: "No real browser and no real help file was started"
---

# Phase 8 Plan 14: The user guide link in About Summary

About opens the user guide again, the offline copy beside the app first and else the guide on the web, and says inside the dialog what it opened or why it could not.

## Performance

- Tasks: 1 of 1. Commits: 4. About 35 minutes.

## Commits

| Hash | Subject |
|------|---------|
| 3671e84 | test(08-14): failing tests for the user guide link in About |
| 3f3f8cd | feat(08-14): open the user guide from About, offline first, and say inside About what was opened |
| e77b2d7 | test(08-14): failing test for the guide line below the fold at 150 percent |
| ae1bbe9 | fix(08-14): scroll the guide line into view where the dialog is too low to show it |

## The offline copy does not exist in a v2 build yet

The v2 app ships no `help` folder: `SavegameBunker.App.csproj` copies none, and `release.yml` packs `help/en` and `help/de` beside the v1 executable only. A real v2 build therefore always opens the guide on the web today, and About says that no offline copy was found. Shipping the help pack with v2 was not part of this plan. It belongs to Phase 9 (cutover: release build and user guide, REL-01). The guide on the web is still the v1 guide until Phase 9 rewrites it.

## TDD Gate Compliance

- Red (3671e84): the build passed with stubs; 20 tests failed on assertions or on the missing control, 90 passed. The refusal cases of `An_address_outside_the_guide_site_is_not_started` passed at red, because the stub started nothing. They were then run against a plain text prefix check: the two cases with `..` failed (2 failed, 12 passed).
- Second red (scroll into view): both themes failed, the line at 116.7 in a view 108.7 high.
- The evidence was read from the test logs. `gsd_run check tdd-red-evidence` was not run.

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- Plan filter after the last change: Passed 138, Failed 0.
- Full App suite in two halves after the last commit: views 235 passed; rest 1085 passed, 8 skipped, 0 failed.
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- `grep -c "AboutOpenGuide" AboutView.xaml`: 1. `grep -c "not shown until Phase 8" ui-shell.md`: 0.
- Not run: the Core tests and the two acceptance suites (no Core file changed).

### Look

The Release app on a temp games list, About opened in Light and in Dark: both links are readable and stand side by side as on artboard 40. It was closed by its own window, and `settings.json` and `open-catalog.txt` were restored byte for byte. The link was not pressed there, because that starts a browser. The status line was rendered with a temporary test over the fake platform, removed afterwards: at 100 percent the neutral line and the error line are readable in both themes. At 150 percent in the smallest window the dialog scrolls, and the line was below the fold; that led to the fix.

## Deviations from Plan

**1. [Rule 2] The line is scrolled into view.** At 150 percent in 1000 x 500 a failure appeared below the visible part of the dialog. `AboutView` now brings the line into view. The new About row of `ScalingTests` scrolls back to the top before its fit check, because that shared check expects a dialog at its top; the scroll has its own test.

**2. [Rule 2] The line is announced.** No status line of a dialog in v2 sets a live region, so there was no form to copy. The About line has `LiveSetting` Polite and `AboutView.xaml.cs` raises the event; WPF does not do that by itself. This file is not in the plan's list. The other status lines of dialogs (folder status, PCGamingWiki message) are still not announced. That is UNOWNED.

**3. The address check is stricter than the plan's "starts with `OnlineGuideBase`",** and the parts of the parsed address are compared.

**4. The links have icons,** as on artboard 40; the log folder link had none before.

**5. Two wiki entries instead of one:** BHV-UI-297 (what About shows and says) and BHV-UI-298 (what is started).

## Open

- Owner check: press "Open the user guide" in a real build, with and without a `help` folder beside the app (entry 5 in `WINDOWS.md`).
- Owner check: a screen reader speaks the line (entry 6 in `WINDOWS.md`).
- UIA-049 in `ui-acceptance-script.md` still carries the v1 steps and says the link comes in Phase 8. Plan 08-17 rewrites the "Phase 8" items.
- APP-13 is not marked complete: sibling plans still hold it.

## Known Stubs

None.

## Self-Check: PASSED

3671e84, 3f3f8cd, e77b2d7 and ae1bbe9 are ancestors of HEAD; the listed files exist.
