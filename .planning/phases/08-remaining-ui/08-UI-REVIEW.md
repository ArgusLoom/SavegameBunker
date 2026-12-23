# Phase 8: UI Review

**Audited:** 2026-12-23
**Baseline:** `.planning/phases/06-design/06-UI-SPEC.md` (the text wins over the artboards)
**Screenshots:** none captured in this audit (WPF app, no dev server, app not started). Renders of the real window from plans 08-01 to 08-15 were read; a selection of them, not every file.
**Interaction captures:** off. Findings on hover, keyboard and focus are derived from code.

## Pillar scores

| Pillar | Score | Key finding |
|--------|-------|-------------|
| 1. Copywriting | 3/4 | The delete refusals name no usable next step |
| 2. Visuals | 3/4 | Exclusive theme choice drawn as three check boxes |
| 3. Color | 3/4 | Keyboard highlight in the suggestion list is 1.2:1 against its surface |
| 4. Typography | 3/4 | The "Theme" caption is a disabled menu item, not a caption |
| 5. Spacing | 2/4 | Many values off the 4/8/12/16/24/32 scale, and 12 used outside its two allowed places |
| 6. Experience design | 3/4 | Switched-off buttons give no reason; errors without icon |

**Overall: 17/24.** No blocker: no finding stops a Phase 8 task. All defects below are warnings.

## Top 3 priority fixes

1. **Keyboard highlight and focus (findings 1, 2).** A keyboard user can hardly see which suggestion Enter will take. Add the 3 px accent bar of the game list to the highlighted suggestion row, and give `DisclosureRow` the `DefaultControlFocusVisualStyle`.
2. **Disabled reasons and refusal texts (findings 3, 5).** Give the delete, Add game and Find games buttons a reason tooltip while off. Say in the locked refusal that the app asks about the restore at the next start.
3. **Errors without an icon (finding 4).** Reuse the icon and text row of `FolderFieldTemplate` for the name, PCGamingWiki and guide error lines.

## Findings

Severity: **defect** = defect of a Phase 8 surface; **owner** = matter for the owner. Paths are relative to `src/SavegameBunker.App/`.

| # | Severity | UI-SPEC | File:line | What is there | What the spec says |
|---|----------|---------|-----------|---------------|--------------------|
| 1 | defect | §8, §10 | `Views/KnownGameNameBox.xaml:64` | The row Enter will take is marked by the `sel` fill only: 1.18:1 (light), 1.23:1 (dark) against `surf`. No bar, no outline. | §2 and §5 mark the selected row with `sel` and the 3 px accent bar. |
| 2 | defect (code-derived) | §8 | `Views/ShellDialog.xaml:216` | `DisclosureRow` replaces the template and sets no `FocusVisualStyle`, so the WPF theme default applies (a thin dark dashed line, about 1.4:1 on dark `surf`). Not rendered in any picture. | Tab reaches controls; focus visuals are "not drawn yet" (§14), so this needs a visible style. |
| 3 | defect | §12.8, §12.2 | `Views/DetailView.xaml:413`, `Views/MainWindow.xaml:250`, `:258` | The delete button's tooltip is "Delete the backup from ‹date›" also while it is off (drive missing, something runs). Add game and Find games have no tooltip. | "A disabled button's tooltip says why it is disabled." |
| 4 | defect | §9 | `Views/ShellDialog.xaml:505`, `:109`; `Views/AboutView.xaml:71` | Name refusal, PCGamingWiki failure and guide failure are red text without an icon. The folder refusal in the same dialog has one. | "Refusals and failures carry a warning or error icon." |
| 5 | defect | §9 | `Properties/Strings.resx:2035`, `:2043` | Locked refusal: "Finish or undo the restore first.", with only Close. The app offers that only at the next start, which the text does not say. The "can't check" refusal gives no next step at all. | Failures say the fix in plain words. |
| 6 | defect | §7, §2 | `Views/MainWindow.xaml:157` | "Theme" is a `MenuItem` with `IsEnabled="False"`: 14 px in the disabled colour, unlike the 12 px `t2` caption at the top of the same menu. | "caption Theme"; caption is 12/16. |
| 7 | defect | §7 | `Views/MainWindow.xaml:161-171` | Follow Windows, Light and Dark show as check boxes, two of them empty, although one choice excludes the others (renders 08-15). | One of three; artboard 21 draws a single check mark. |
| 8 | defect | §2, §10 | `Views/KnownGameNameBox.xaml:80` | A game already in the list is faded as a whole to 0.55 opacity, "In your list" included. Its path line falls to about 2.4:1 (light), 3.4:1 (dark). | Greyed; `t2` text is at least 4.5:1. The label that explains the greying should stay readable. |
| 9 | defect | §2 | `Views/ShellDialog.xaml:42`, `:54`, `:96`, `:110`, `:217`, `:226`, `:261`, `:322`, `:339`, `:463`, `:506`, `:699-744`, `:755`; `Views/AboutView.xaml:51`, `:53`; `Views/KnownGameNameBox.xaml:136`; `Views/MainWindow.xaml:446` | Gaps and padding of 2, 6, 10, 20, 28 and 36; 12 used for dialog body, content and link offsets. Part of the dialog template is older than Phase 8. Visible effect in the delete question: the last sentence sits 20 below the body and reads as detached, while other paragraphs are 8 apart. | Scale 4/8/12/16/24/32; 12 only for list-row padding and the facts grid. |
| 10 | owner | §6, §12.2 | `Views/DetailView.xaml:85-96` | Switched-off delete button, dark: it is greyed, but by a small step. Estimated from the delete-question render with the dimming removed: about 3:1 on the card, against about 6.5:1 enabled. The label button beside it drops from a far brighter start (white), so its change reads much more clearly. Light: about 2.5:1 against 6.6:1. | "Greyed"; 40 % opacity is named for Back up. A stronger step (40 % on the icon) is possible, a weaker colour than `t2` when enabled is not wanted. |
| 11 | owner | §16 | `Properties/Strings.resx` (Phase 8 keys) | The texts worded in Phase 8 (delete refusals, Find games busy, taken and left-out texts, drop, remove variants, guide and wiki results) are not listed in §16 for confirmation. | A later plan's undecided texts are drafts, listed for the owner. |
| 12 | owner | §10 | `Views/ShellDialog.xaml:401-430` | "Already in your list n" opens to "Not added again." without the games' names. "Left out n" lists them. | Both are "collapsed rows with the reason". The view model cites D-06 for leaving the names out; confirm. |
| 13 | owner | §9 | `Properties/Strings.resx:1779`, `:1884`, `:1892` | "Could not open …" where the rest of the app writes "couldn't"; the raw Windows error text is appended and no next step is given. The wiki link's tooltip ("Find game on PCGamingWiki") words the act differently from its label. | Plain words; wording is the owner's. |

## Detailed findings

### 1. Copywriting (3/4)
Titles, buttons and bodies of Add a game, Remove from list, Find games (scanning, none) and Delete one backup match §9 and §11. Buttons are specific verbs; no bare OK, Save or Yes. The add button counts the ticks and is off at zero. The suggestion list has the literal "no known game matches" line and the "n of m matches" line. Gaps: findings 5, 11, 13.

### 2. Visuals (3/4)
Dialogs share one template with a clear title, body and button order in both themes. The drop overlay has the tint, dashed border and card with the path. Find games keeps title and buttons in view at the smallest size. Gaps: finding 7. Observation without a finding number: at the smallest size the drop overlay's dashed border runs through the status bar text and the caption buttons (render 08-06 `drop-min-Dark`).

### 3. Color (3/4)
Token pairs computed: `t2` on `surf` 6.4 (light) and 7.7 (dark), accent links 6.7 and 6.7, `bad` 6.4 and 6.7, `ok` 5.2 and 7.8, text on the Delete button 6.6 and 8.2, monogram white at least 4.6. Delete is the only red button and the default stays Cancel. Accent use in Phase 8 is links, the dialog's default button, progress bars, the drop target and the information icon of dialogs. Gaps: findings 1, 8, 10.

### 4. Typography (3/4)
Phase 8 surfaces use 12, 14, 20 (and 22 in the detail pane) with Regular and Semibold. The icon sizes are not type. Gap: finding 6.

### 5. Spacing (2/4)
The card, row and button gaps of 4, 8 and 16 hold. Finding 9 lists the rest. The 44 px Find games row is a component size (not on the spacing scale by rule) and is not counted.

### 6. Experience design (3/4)
Covered: live folder check with disabled Add game; Enter does not press a button that is off; an open suggestion list takes Enter and Esc itself; scan with progress and Cancel; nothing-found dialog with a manual route; delete refusals that fail closed; default Cancel on Delete and Remove; drop refused while Add game could not start; guide result said inside About. Gaps: findings 2, 3, 4, 12.

Keyboard focus was not verified visually. The `focus` renders of plan 08-12 are pixel-identical to the `card` renders in both themes: focus was set from code, and WPF draws the focus visual only after keyboard input. They are no evidence either way. This belongs in the owner's acceptance steps: Tab through a backup row, the Find games dialog and About in the dark theme.

## Render artefacts, not defects

- Scanning renders (08-08) show a negative checked count: the render script reports a total of 7,000 against a bundled table of 1,015.
- Forward or mixed slashes in paths (remove question, suggestions, overlap sentence) come from the fake engine; the real path resolver converts to backslashes.
- A greyed "Open log folder" in the menu renders and the missing build date in About come from the test setup (no log, no release stamp).

## Accepted, not reported

Scrolling in Add a game and one visible game in Find games at 150 % in the smallest window; High Contrast, screen reader support and Alt access keys; no band state for scanning and deleting.

## Registry safety

Not applicable (no component registry).

## Files audited

`Views/ShellDialog.xaml` and `.cs`, `Views/DetailView.xaml`, `Views/MainWindow.xaml` and `.cs` (parts), `Views/KnownGameNameBox.xaml` and `.cs`, `Views/AboutView.xaml`, `Views/DialogHost.cs`, `Views/DropTarget.cs`, `Views/GameListView.xaml`, `Views/StatusBarView.xaml`, `Themes/*.xaml`, `Properties/Strings.resx`, the Add, Remove, Find, Delete, About, Theme and scan progress view models, UI-SPEC, artboards 21 and 31, renders under `.git/gsd-handoff/shots/08-01` to `08-15`.
