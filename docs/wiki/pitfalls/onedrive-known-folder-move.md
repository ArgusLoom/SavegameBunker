---
type: pitfall
description: "Why a save folder written as %USERPROFILE%\\Documents is wrong on a machine where OneDrive or the user moved Documents or Saved Games, and what the pseudo-variables must do when the lookup fails"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/PathResolver.cs#L6-L24@v1.0.2
  - src/SavegameBunker/Services/PathResolver.cs#L40-L110@v1.0.2
  - src/SavegameBunker/Services/PathResolver.cs#L121-L175@v1.0.2
  - src/SavegameBunker/Services/KnownFolders.cs#L5-L56@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L334-L350@v1.0.2
  - CHANGELOG.md#L198-L201@v1.0.2
  - SPEC.md#data-model-gamesjson
  - 578badb
verified_by:
  - BHV-PATHS-002
  - BHV-PATHS-003
  - BHV-PATHS-005
  - BHV-PATHS-007
  - BHV-PATHS-014
  - BHV-PATHS-015
  - BHV-PATHS-021
  - BHV-PATHS-022
  - BHV-PATHS-023
  - BHV-PATHS-024
  - BHV-PATHS-025
  - BHV-PATHS-026
---

# OneDrive Known Folder Move

## Trap

Writing a save-folder template as `%USERPROFILE%\Documents\...` or `%USERPROFILE%\Saved Games\...`, on the assumption
that those folders sit under the profile. Windows lets the user move both, and OneDrive Known Folder Move moves
Documents to `%USERPROFILE%\OneDrive\Documents` on Windows 11 (`SPEC.md#data-model-gamesjson`).

## Symptom

- The game's row reads "no saves" or "save folder not found" while the game saves happily elsewhere, and a backup
  protects nothing.
- A failed lookup of a known folder, before `578badb`, substituted an empty string for `%DOCUMENTS%`. The result was a
  rootless path, and the error the user saw was the misleading "is not an absolute path".
- When Documents is under OneDrive, its folders may be online-only placeholders. A walk that treats every
  reparse-flagged folder as a link leaves them out of every backup, which is the separate trap on
  [Reparse points in save folders](reparse-points-in-save-folders.md).

## Why it happens

`%USERPROFILE%\Documents` is a convention, not a guarantee. The profile path is one value and Documents is another,
and only the shell knows where Documents currently is. `Environment.SpecialFolder.MyDocuments` follows the relocation.
Saved Games has no `SpecialFolder` member at all, so it needs `SHGetKnownFolderPath` through a P/Invoke
(`src/SavegameBunker/Services/KnownFolders.cs#L5-L56@v1.0.2`). The mechanics, with the failure table, are on
[Known folders](../concepts/known-folders.md).

## What works

- Two pseudo-variables, `%DOCUMENTS%` and `%SAVEDGAMES%`, substituted first from the shell and only when the token is
  present. Every template the app seeds or a dialog writes uses them, and the seeded catalog's example does
  (`src/SavegameBunker/Services/GameCatalog.cs#L334-L350@v1.0.2`).
- A lookup that fails leaves the token in place, so the unresolved-variable guard reports `unresolved variable
  %DOCUMENTS%` and names the real cause (`578badb`, BHV-PATHS-007).
- Converting a picked folder back into a template chooses the longest matching root, so `%SAVEDGAMES%` and
  `%DOCUMENTS%` beat `%USERPROFILE%` on a standard profile with no hand-ordered priority list
  (`src/SavegameBunker/Services/PathResolver.cs#L121-L175@v1.0.2`, BHV-PATHS-024, BHV-PATHS-025).
- A closed list of five variables. `Environment.ExpandEnvironmentVariables` is not used, so `%TEMP%` is an
  unresolved variable and not a silent expansion (BHV-PATHS-008).

## Rebuild checklist

- [ ] No template that the app writes, seeds or ships uses `%USERPROFILE%\Documents` or `%USERPROFILE%\Saved Games`;
  search the seed text, the dialogs and the known-games data for both strings.
- [ ] A failing known-folder lookup surfaces as the unresolved token, never as a rootless or relative path (BHV-PATHS-007),
  and a review or test covers the failing branch, since the machine running the tests has working folders.
- [ ] Tests take the expected Documents and Saved Games folders from the driver, not from a hard-coded profile path, so
  they pass on a machine where those folders are relocated (BHV-PATHS-002, BHV-PATHS-003).

## Distilled from

- [Known folders](../concepts/known-folders.md), [Path resolution](../behaviors/path-resolution.md)
- [OneDrive cloud folders were skipped as if they were links](../cases/2026-11-25-onedrive-cloud-folders-skipped-as-links.md)
- Commit `578badb` (fix commit ledger: [v1 fix history](../cases/README.md))
