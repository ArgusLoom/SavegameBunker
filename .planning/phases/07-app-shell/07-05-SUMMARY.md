---
phase: 07-app-shell
plan: 05
subsystem: ui
tags: [wpf, wpf-ui, theme-tokens, relative-time, size-format, game-state, status-vocabulary]

requires:
  - phase: 07-app-shell
    provides: 07-01 tracer (StaHost, RowViewModel, ViewModelBoundaryTests) and the amended 06-UI-SPEC.md
  - phase: 07-app-shell
    provides: 07-02 BackupRootPresence and StatusVerdict.SkippedCount
provides:
  - RelativeTimeFormat.Describe(then, now, culture), Absolute and Date; SizeFormat.Describe(bytes, culture) and Count (UI-SPEC 12.3, G5)
  - Themes/Tokens.Light.xaml and Tokens.Dark.xaml (21 tokens and 8 monogram hues, one Color and one brush each)
  - ThemeTokens.Attach(Application) and SystemThemeWatcher on MainWindow
  - GameState.From (nine states, reason, group, urgency, tone, counted flag) and GameStateText (list, detail, icon name, note)
  - BHV-UI-110 to 119
affects: [07-06 row list and detail pane, 07-07 window chrome, 07-08 to 07-14 every surface that shows a time, size, colour or status word]

actuals:
  tokens: 37700
  tasks: 3
  commits: 3

tech-stack:
  added: []
  patterns:
    - "Tokens are named SavegameBunker{Role}Color and {Role}Brush in two dictionaries with the same keys; ThemeTokens swaps the merged one"
    - "A pure state function over every enum value, with a theory over the whole product of verdict, root presence and save folder state"
    - "Texts reach view models as plain strings and icon names, never as window types"

key-files:
  created:
    - src/SavegameBunker.App/Themes/Tokens.Light.xaml
    - src/SavegameBunker.App/Themes/Tokens.Dark.xaml
    - src/SavegameBunker.App/Infrastructure/ThemeTokens.cs
    - src/SavegameBunker.App/ViewModels/GameState.cs
    - src/SavegameBunker.App/ViewModels/GameStateText.cs
    - tests/SavegameBunker.App.Tests/ThemeTokensTests.cs
    - tests/SavegameBunker.App.Tests/ViewModels/GameStateTests.cs
  modified:
    - src/SavegameBunker.App/Formatting/RelativeTimeFormat.cs
    - src/SavegameBunker.App/Formatting/SizeFormat.cs
    - src/SavegameBunker.App/Views/Converters/RelativeTimeConverter.cs
    - src/SavegameBunker.App/ViewModels/RowViewModel.cs
    - src/SavegameBunker.App/Properties/Strings.resx
    - src/SavegameBunker.App/Properties/Strings.Designer.cs
    - src/SavegameBunker.App/Themes/Styles.xaml
    - src/SavegameBunker.App/App.xaml
    - src/SavegameBunker.App/App.xaml.cs
    - src/SavegameBunker.App/Views/MainWindow.xaml.cs
    - tests/SavegameBunker.App.Tests/RelativeTimeConverterTests.cs
    - tests/SavegameBunker.App.Tests/SizeFormatTests.cs
    - tests/SavegameBunker.App.Tests/ResourceKeyTests.cs
    - docs/wiki/behaviors/ui-shell.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/index.md
    - docs/wiki/log.md

key-decisions:
  - "Relative times count days, weeks and months on local dates; the absolute date takes the day, month, year order of the culture's short date"
  - "GameState decides in the order path error, overlap, layout unknown, root offline or missing, root not chosen, verdict; Current is the only counted state"
  - "Not fully checked has urgency 3 with Changed (the section 3 amendment), not its own rank before Incomplete as the plan's behaviour list reads"
  - "A game in Checking has no group (Group is null): 07-06 keeps the row in its last known group"
  - "The two severity brushes stay in App.xaml and ThemeTokens sets their Color on every switch, because a DynamicResource inside a dictionary brush is read once"

patterns-established:
  - "Theme switch in a test: ApplicationThemeManager.Apply(theme, WindowBackdropType.None, updateAccent: false) after ThemeTokens.Attach, then FindResource on the app"
  - "A view-model test class that is public takes enum parameters as strings when the enum is internal"

requirements-completed: []

duration: about 55min (estimated; the start time was not captured)
completed: 2026-12-17
plan_head_before: b638ef62ea9e0b1575c753cc79e6b6063cce9b6f
plan_head_after: f17ab901dd1e0c3dee9ece8c41ff819598428395
commits: 3
status: complete
---

# Phase 7 Plan 05: Formats, indigo tokens and the status vocabulary Summary

**Every time and size follows UI-SPEC 12.3, the window carries the indigo tokens in light and dark and follows Windows, and `GameState.From` is the one table-tested function that turns a status report, a layout verdict and the backup root presence into one of nine states with its words.**

`requirements-completed` is empty on purpose: APP-03 is shared with later plans, so the ready-ids gate holds it back until its last plan.

## Accomplishments

- **Times and sizes (Task 1, G5).** "just now", minutes, hours within the calendar day, "yesterday", days to 6, weeks for 7 to 34 days, calendar months to 11, "over a year ago", each with a singular. A future time reads as the absolute date in the order of the culture ("25 Nov 2026, 21:14", "Nov 25, 2026, 9:14 PM"). Sizes run KB to TB, one decimal below 10 and none from 10 up, a value that rounds to 1024 moves to the next unit, and the decimal and thousands separators are the culture's. 22 relative-time rows, 3 absolute-date rows, 17 size rows, 3 culture rows, 4 count rows.
- **Tokens (Task 2).** `Tokens.Light.xaml` and `Tokens.Dark.xaml` hold the 21 tokens of section 2 and the eight monogram hues. `ThemeTokens.Attach` applies the Windows theme at start and swaps the merged token dictionary on every `ApplicationThemeManager.Changed`; the indigo accent of the new theme goes to `ApplicationAccentColorManager`. `MainWindow` calls `SystemThemeWatcher.Watch` on load. `App.xaml` lost the v1 green brushes; `Styles.xaml` is down to four text roles on the token brushes.
- **State (Task 3).** `GameState` (9 kinds, reason, group, urgency, tone, counted flag, data for the words) and `GameStateText` (list text, detail line, icon name, the one computed note). 84 combinations of verdict, root presence and save folder state each give exactly one state; a path error beats every layout and root; an overlap carries relation and both paths.

## Task Commits

1. **Task 1: Times and sizes per UI-SPEC 12.3 (G5)** - `86af741` (feat)
2. **Task 2: Indigo tokens, light and dark, following Windows** - `d2a3f52` (feat)
3. **Task 3: One state per game, with its words** - `f17ab90` (feat)

`plan_head_before: b638ef62ea9e0b1575c753cc79e6b6063cce9b6f`, `plan_head_after: f17ab901dd1e0c3dee9ece8c41ff819598428395`, 3 commits measured with `git rev-list --count`.

## Verification run (as printed)

| Command | Result |
|---------|--------|
| `dotnet build SavegameBunker.sln -c Release -warnaserror` (after each task and at the end) | 0 Warning(s), 0 Error(s) |
| Task 1 verify: App tests `RelativeTimeConverterTests, SizeFormatTests, ElapsedFormatTests, ResxCoverageTests` | Passed 77, Failed 0 |
| Task 1: `grep -c "RelativeTime_Yesterday" Strings.resx` / `grep -c "Size_Terabytes" Strings.resx` | 1 / 1 |
| Task 2 verify: App tests `ThemeTokensTests, ResourceKeyTests, ShellTracerTests` | Passed 12, Failed 0 |
| Task 2: `grep -ci "4F46C8" Tokens.Light.xaml` / `grep -ci "ADA4FF" Tokens.Dark.xaml` | 1 / 1 |
| Task 2: `git status --porcelain -- legacy` | prints nothing |
| Task 3 verify: App tests `GameStateTests, ViewModelBoundaryTests, ResxCoverageTests` | Passed 120, Failed 0 |
| `pwsh -NoProfile -File scripts/lint-wiki.ps1` (after each task) | 0 error(s), 0 warning(s) |
| `dotnet test SavegameBunker.sln -c Release --no-build` | V1 373 (348 passed, 25 skipped), Acceptance 423 (417 passed, 6 skipped), App.Tests 373 (365 passed, 8 skipped), Core.Tests 1487 (1465 passed, 22 skipped); 0 failed, exit 0 |
| Mutation: the path-error early return of `GameState.From` disabled | `GameStateTests` Failed 38 of 109; source restored |
| Words check: added lines of `Strings.resx` searched for "verified" and "protected" | no match |

## Deviations from Plan

**1. [Process] Red phases were compile errors again.** For Tasks 1 and 3 the tests were written first and failed to compile (`Describe` with a culture, `Count`, `GameState`, `GameStateText` did not exist); they were not run red against stubs. Task 1 had one wrong row of my own (a 70-minute span across midnight I had worded as 10 minutes), fixed in the test. Task 3 passed on the first run, so I disabled the path-error return of `From` as a mutation: 38 tests failed, then I restored it. Task 2's theme-switch test did run red for a real reason, see 2.

**2. [Rule 1 - Bug in my own first design] The two severity brushes did not follow the theme.** I first wrote `SavegameBunkerDangerBrush` and `SavegameBunkerCautionBrush` in `App.xaml` as `SolidColorBrush Color="{DynamicResource SavegameBunkerBadColor}"`. `ThemeTokensTests` showed the window background and the accent switching while the Danger brush stayed `#FFB42318` after the dark switch: a DynamicResource inside a brush that sits in a dictionary is read once. `ThemeTokens.Apply` now sets the two brushes' `Color` from the new token dictionary, and the test asserts it. The plan said to keep the two names in `App.xaml` with the bad and warn values; they are there and now theme-correct.

**3. [Interpretation] Urgency of "Not fully checked".** The plan's behaviour list orders "not fully checked, incomplete, changed", but the section 3 text as amended (and the section 16 draft) says it sorts with Changed. I followed the spec: Attention 0, Unknown 1, Partial 2, Changed and Not fully checked 3, Never 4. Unknown has urgency 1 and its own group (`CantCheck`), as the plan's "section 3's own group wins" says.

**4. [Interpretation] Checking has no group.** `GameState.Checking.Group` is null, because 07-06 says a row keeps its last known group until its first check. No group is invented for it.

**5. [Interpretation] Unknown for a reachable root.** A verdict `BackupFolderNotAvailable` with a root that is `Available` (an archive folder that could not be listed) reads Unknown with reason `BackupFolder`, group "Can't check right now". The plan names only offline and missing roots; this case has to land somewhere and "Never backed up" would overstate.

**6. [Small additions] `GameStateTone`, `GameStateReason` and `GameGroup` enums,** and `RelativeTimeFormat.Date`. The tone is the colour column of the section 3 table, which no view should decide; `Date` is the date part of `Absolute`, used for "restored the Nov 25, 2026 backup". `RowViewModel` passes `CultureInfo.CurrentCulture` to `Describe`, the one call site.

**7. [Interpretation] Styles.xaml.** The v2 window uses none of the v1 styles yet, so the file is cut to the four text roles it already had (`HeadingText`, `BodyText`, `LabelText`, `NumericText`) on the token brushes. Everything else (grid, overflow, severity, dialog footer, spacing and radius resources) went with the v1 window; later plans add styles with their first use. The Styles.xaml row left the byte-identical theory, with a comment naming this plan.

No Rule 4 change. No package added.

## Decisions Made

- **Sizes keep the literal rule:** 0 bytes reads "0.0 KB" (one decimal below 10), as the old test had it. A plan reader who wants "0 KB" for an empty folder has to say so.
- **Monogram hues** are not in the spec; I chose eight muted colours (`4F6BA8 2F7F8C 3F7F4F 8A6414 A0524E 8A5A9B 5A5F8A 7A5A3C`) with white text at 4.63 to 1 or more, the same in both themes. The owner may reword them at acceptance.
- **High contrast takes the dark column** in `ThemeTokens`; its own palette is not part of this plan.
- **The accent is the token's indigo, not the Windows accent colour** (`updateAccents: false` at the watcher and `updateAccent: false` at attach).
- **The contrast test measures** text on win, surf, card2, sel, ctl and accBg; t2 on win, surf, card2; accent on win, surf, card2, sel, accBg; onAcc on accent; onBad on bad; each status colour on its tint and on win, surf, card2; white on the eight hues. All pass in both themes (lowest 4.63, white on `2F7F8C`).

## Draft texts (PA-22)

Written here, owner confirms at acceptance, and 07-13 adds them to section 16:

- `State_Unknown_List` "Last {0}" (the spec table's "Last 2 days ago"; it reads awkwardly for "just now" and "yesterday") and `State_Unknown_ListNoTime` "Can't check".
- `State_Current_Restored` "Backed up · restored the {0} backup" (date only, in the culture's order, without "just now").
- `State_NoSaves_Detail` keeps the spec's "the save folder doesn't exist yet" although a `NoSaves` state also covers an empty folder.
- The note texts reuse v1's wording (BHV-UI-016): `Note_UnusuallyLarge`, `Note_UnreadablePath(s)`, `Note_NamesAndMore`. v1's third note (left-out `.savegamebunker` subfolders) is not written: in v2 that case is an overlap and reads Attention.
- All other state texts are the section 3 words verbatim. Neither "verified" nor "protected" is in any new text (reviewed in the diff of `Strings.resx`).

## Known Stubs

None. `RelativeTimeConverter` is still registered in `App.xaml` and bound by no view yet.

## Threat Flags

None. T-07-15 is mitigated by the total function, the 84-combination theory and the mutation run; T-07-16 by `Both_themes_define_the_same_keys...` and `ResourceKeyTests`.

## Issues Encountered

- **Not run:** the app itself (`dotnet run`). It would write the open-catalog marker into the real `%LOCALAPPDATA%`, which the brief rules out. `ThemeTokens.Attach` and the token swap run in the STA test host, which does not run `App.OnStartup`; `App.OnStartup` calls `Attach` before the window is created and `MainWindow` calls `SystemThemeWatcher.Watch` on `Loaded`, but a real change of the Windows setting while the app runs was not observed. The tests drive the same `ApplicationThemeManager.Changed` path through `ApplicationThemeManager.Apply`.
- **WPF culture trap for later plans:** a binding passes the element's `Language` (en-US by default), not the user's culture, to a converter. `RelativeTimeConverter` uses the culture it is given for the absolute date of a future time, so a view that binds it should set `ConverterCulture` or the element's `Language`. No view binds it yet.
- The text of the Designer comments for new entries holds the same non-ASCII characters as the resx (the middle dot, the ellipsis, an em dash); the file stays valid UTF-8.

## Flagged assumptions (probe backstops)

- APP-03: the closed set of nine states with the table of section 3 as amended is taken as the complete status vocabulary; transient states (percent, Waiting, Restoring, No changes) are 07-06's.
- APP-03: the relative-time rule counts on local dates, so a backup at 23:00 reads "yesterday" at 01:00 and not "2 hours ago".

## Next Phase Readiness

Ready for 07-06: `GameState.From` and `GameStateText` give a row everything it shows for a status, the token brushes are named for the surfaces (`SavegameBunkerSelBrush`, `SavegameBunkerWarnBrush`, ...), and `ThemeTokens` is attached at start.

## Self-Check: PASSED

Created files exist (`Tokens.Light.xaml`, `Tokens.Dark.xaml`, `ThemeTokens.cs`, `GameState.cs`, `GameStateText.cs`, `ThemeTokensTests.cs`, `GameStateTests.cs`), and `86af741`, `d2a3f52` and `f17ab90` are ancestors of HEAD.

---
*Phase: 07-app-shell*
*Completed: 2026-12-17*
