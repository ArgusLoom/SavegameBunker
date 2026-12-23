---
phase: 08-remaining-ui
plan: 13
subsystem: ui
tags: [theme, settings-menu, wpf-ui, accent]
status: complete

requires:
  - phase: 08-remaining-ui
    provides: "The Settings menu and CommandGate.MakeWindowAction (phase 7); ThemeTokens (07-02)"
provides:
  - "ThemeSwitcher, ThemeChoice and ShellViewModel.Theme"
  - "ThemeApplier.Apply(window, choice)"
  - "The accent of the library's brushes follows a theme change, also one made by Windows"
affects: [08-14, 08-17]

requirements: [APP-13]
requirements-completed: []
plan_head_before: 9dc34532a7f3f5350bb8081ce8717be7508556a8
plan_head_after: c9932e5a1d8a3c7b832d80bab0a48e58d4f91d57
commits: 5
actuals:
  tokens: 10900
  tasks: 2
  commits: 5

key-files:
  created:
    - src/SavegameBunker.App/ViewModels/ThemeSwitcher.cs
    - src/SavegameBunker.App/Infrastructure/ThemeApplier.cs
    - tests/SavegameBunker.App.Tests/Views/ThemeSwitchTests.cs
  modified:
    - src/SavegameBunker.App/ViewModels/ShellViewModel.cs
    - src/SavegameBunker.App/Infrastructure/ThemeTokens.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - tests/SavegameBunker.App.Tests/ViewModels/AboutTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/log.md

key-decisions:
  - "A2 held: SystemThemeWatcher.UnWatch stops the watcher, so the fallback that re-applies the theme was not built"
  - "UnWatch runs before every Watch, because the library adds one more hook on each Watch"
  - "ThemeTokens loads the library's theme dictionary again when the accent changes, because its brushes take the accent once"
  - "A choice whose theme is already shown does not paint the window again (Light or Dark); Follow Windows always applies the setting"

coverage:
  - id: D1
    description: "The Settings menu offers Follow Windows, Light and Dark and checks the one in place; the entries stay usable during an operation and are off while a dialog is open"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "ThemeSwitchTests (BHV-UI-294), AboutTests (BHV-UI-225)"
        status: pass
    human_judgment: false
  - id: D2
    description: "A chosen theme repaints the window at once and stays; Follow Windows follows the setting again"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "ThemeSwitchTests (BHV-UI-295)"
        status: pass
    human_judgment: true
    rationale: "No real change of the Windows setting was made; the theme message was sent to the app's own window"
  - id: D3
    description: "The choice is never written (D-01)"
    requirement: "APP-13"
    verification:
      - kind: unit
        ref: "ThemeSwitchTests.The_chosen_theme_is_not_written_and_the_next_window_follows_Windows (BHV-UI-296)"
        status: pass
    human_judgment: false
---

# Phase 8 Plan 13: Theme switch for the session

The Settings menu switches between Follow Windows, Light and Dark for the running session, and a theme switch now also carries the accent to the library's primary buttons.

## Performance

- Tasks: 2 of 2. Commits: 5. About 35 minutes.

## Commits

| Hash | Subject |
|------|---------|
| 4973f1f | test(08-13): failing tests for the theme choice of the Settings menu |
| 920a275 | feat(08-13): the Settings menu offers Follow Windows, Light and Dark with the one in place checked |
| 559eb99 | test(08-13): failing tests for applying the chosen theme to the window |
| 470de97 | feat(08-13): apply the chosen theme to the window for the session only |
| c9932e5 | fix(08-13): set the backdrop and title bar of the switched window, whichever window the application calls its main one |

## A2 and the message

A2 held. After `UnWatch` a theme message leaves the chosen theme in place. The tests send `WM_THEMECHANGED` (0x031A) with `SendMessage` to the handle of their own window. A control step in the same test shows that the message reaches the watcher while the app follows Windows. The watcher of WPF-UI 4.3.0 also answers `WM_DWMCOLORIZATIONCOLORCHANGED`, `WM_SYSCOLORCHANGE` and `WM_SETTINGCHANGE` with "ImmersiveColorSet" (read in the decompiled library).

## TDD Gate Compliance

- Task 1 red (4973f1f): the build passed with a stub; 4 tests failed, 10 passed.
- Task 2 red (559eb99): the build passed; 3 tests failed, 6 passed. The Follow Windows, "choice in place" and D-01 cases passed already, because nothing applied or wrote a theme yet.
- The evidence was read from the test log. `gsd_run check tdd-red-evidence` was not run.

## Verification

- `dotnet build SavegameBunker.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- Task 1 filter: Passed 30, Failed 0. Task 2 filter: Passed 34, Failed 0.
- Full App suite in two halves: views 227 passed; rest 1057 passed, 8 skipped, 0 failed.
- `scripts/lint-wiki.ps1`: 0 errors, 0 warnings.
- `grep -c "Phase8_NotAvailable" MainWindow.xaml`: 0. `grep -c "only_the_theme_is_off" AboutTests.cs`: 0. `grep -c "ThemeApplier.Apply" MainWindow.xaml.cs`: 1.
- Not run: the Core tests and the two acceptance suites (no Core file changed).

### Real app check

The Release app on a temp games list, driven by UI Automation, closed by its own window. Follow Windows was checked at the start; Light, Dark, Light and Follow Windows were chosen, and each time the menu checked that entry alone. Window, title bar, band button and menu were looked at on screenshots in light and dark. Dark stayed after theme messages sent to the app's window only. After a close with Dark chosen, `settings.json` had the entries `lastCatalog`, `logLevel` and `windowState`, and the restarted app showed Follow Windows checked. `settings.json` and `open-catalog.txt` were restored byte for byte.

Owner check, not done: a real change of the Windows light or dark setting, once while Dark is chosen and once while Follow Windows is chosen (entry 4 in `WINDOWS.md`). The Windows setting of this PC was not touched.

## Deviations from Plan

**1. [Rule 1] Primary buttons kept the accent of the previous theme.** After a switch to Light, the band's button was filled with the dark theme's light violet and white text. The library builds its theme dictionary before the new accent is set, and a brush in it takes the accent once. A change made by Windows while the app runs goes the same way, so the defect was there before this plan. `ThemeTokens` now loads that dictionary again when the accent changes. `ThemeSwitchTests.After_a_switch_the_window_and_its_menus_look_as_if_they_were_opened_in_that_theme` asserts the button's fill and was seen to fail with the fix switched off.

**2. [Rule 1] `ThemeApplier` sets backdrop and title bar itself.** A theme change puts the opaque background of the window style back, and the library removes it only for `Application.MainWindow`. In the shipped app that is this window. The window test showed the difference for a window that is not the main one.

**3. The menu entries are checkable, and the view model raises the flags on every choice.** A click on a checkable item flips its check before the command runs, so without the raise a click on the checked entry would clear it. A test clicks the entry through automation.

**4. Task 1 also created `ThemeSwitchTests`,** which the plan lists for task 2 only; the view model tests of task 1 needed a home.

## Look of the checked entries

The library draws a check box beside each of the three entries, ticked for the one in place. They look like check boxes although only one can be chosen. No template of my own was added. For the owner to confirm at acceptance.

## Open

- UIA-053 in `ui-acceptance-script.md` still says the entries are disabled. Plan 08-17 rewrites the "Phase 8" items.

## Known Stubs

None.

## Self-Check: PASSED

4973f1f, 920a275, 559eb99, 470de97 and c9932e5 are ancestors of HEAD; `ThemeSwitcher.cs`, `ThemeApplier.cs` and `ThemeSwitchTests.cs` exist.
