---
type: concept
description: "Why catalog templates use the %DOCUMENTS% and %SAVEDGAMES% pseudo-variables, how they are resolved, and why %USERPROFILE%\\Documents is wrong on a relocated machine"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - src/SavegameBunker/Services/KnownFolders.cs#L5-L56@v1.0.2
  - src/SavegameBunker/Services/PathResolver.cs#L6-L24@v1.0.2
  - src/SavegameBunker/Services/PathResolver.cs#L40-L110@v1.0.2
  - src/SavegameBunker/Services/PathResolver.cs#L121-L175@v1.0.2
  - SPEC.md#data-model-gamesjson
  - CLAUDE.md#L116-L126@v1.0.2
  - src/SavegameBunker/Services/GameCatalog.cs#L334-L350@v1.0.2
---

# Known folders

Windows lets the user move Documents and Saved Games away from their default place. A save folder written as
`%USERPROFILE%\Documents\...` then points at a folder that exists but is not where the game saves, so the
status reads "no saves" and a backup protects nothing. The catalog therefore has two pseudo-variables that
ask Windows where the folder currently is. The tests that hold the behaviour are in
[Path resolution](../behaviors/path-resolution.md) (BHV-PATHS-002 to 005, 014 to 026); this page holds the reasons
and the mechanics.

## Why not `%USERPROFILE%`

`%DOCUMENTS%` and `%SAVEDGAMES%` are not Windows environment variables, and `%USERPROFILE%\Documents` or
`%USERPROFILE%\Saved Games` is wrong wherever the folder was relocated. The two named cases in the code and in the
spec are OneDrive Known Folder Move, which puts Documents at `%USERPROFILE%\OneDrive\Documents` on Windows 11, and a
manual move of Saved Games to another drive (`SPEC.md#data-model-gamesjson`,
`src/SavegameBunker/Services/PathResolver.cs#L6-L24@v1.0.2`). The project rule, in `CLAUDE.md`, is to prefer the
pseudo-variables in every template, and the commented example in a seeded catalog follows it
(`src/SavegameBunker/Services/GameCatalog.cs#L334-L350@v1.0.2`).

## How each is resolved

| Token | Resolved from | Failure |
|-------|---------------|---------|
| `%DOCUMENTS%` | `Environment.SpecialFolder.MyDocuments` | `GetFolderPath` gives an empty string when the folder cannot be resolved; the token is then left in place |
| `%SAVEDGAMES%` | `SHGetKnownFolderPath` for the Saved Games known-folder ID, called with no flags and no user token, so for the current user | The call returns a failure or a null pointer; `KnownFolders.SavedGames` returns null and the token is left in place |
| `%APPDATA%`, `%LOCALAPPDATA%`, `%USERPROFILE%` | `Environment.GetFolderPath` for `ApplicationData`, `LocalApplicationData`, `UserProfile` | not guarded: the code substitutes whatever the call returns |

- `%SAVEDGAMES%` needs a P/Invoke into `shell32` because the BCL has no `SpecialFolder` member for it. The path
  string the shell allocates is freed with `CoTaskMemFree` on every outcome
  (`src/SavegameBunker/Services/KnownFolders.cs#L5-L56@v1.0.2`).
- The two pseudo-variables are substituted first, each only when its token is present, so the common template that
  uses neither never pays for a shell call. The remaining three tokens are then expanded, case-insensitively.
- A token that is still in `%...%` form afterwards is reported as `unresolved variable ...` and the resolution
  fails (BHV-PATHS-007). It is deliberately not turned into a relative path, which would resolve against the
  application folder and point somewhere plausible and wrong. For the same reason a failed Known Folder lookup
  surfaces as the unresolved token, naming the folder Windows could not find, instead of as a rootless path
  (`src/SavegameBunker/Services/PathResolver.cs#L40-L110@v1.0.2`).
- Only those five variables expand. `Environment.ExpandEnvironmentVariables` is not used, so `%TEMP%` or `%PATH%`
  in a template is an unresolved variable and not a silent expansion (BHV-PATHS-008). A lone `%` that is not
  part of a pair is a literal percent sign (BHV-PATHS-009).
- Forward slashes are accepted in every template and are the form the seeded template shows; they are turned into
  the platform separator before the path is made absolute (BHV-PATHS-001).

## Converting a path back into a template

When the user picks a folder in a dialog, `PathResolver.ToTemplate` stores a template instead of the machine's path,
so a catalog still works after Documents or AppData move, on a new machine, or under a new account. The candidates
are the five tokens; the one whose resolved root is the longest prefix of the picked folder wins
(`src/SavegameBunker/Services/PathResolver.cs#L121-L175@v1.0.2`).

- Longest-match is the only rule. It makes `%SAVEDGAMES%` and `%DOCUMENTS%` beat `%USERPROFILE%` on a standard
  profile, where all three nest (BHV-PATHS-024 and 025), with no hand-ordered priority list to drift.
- A relocated folder needs no special case: once Documents moves out of the profile, `%USERPROFILE%` no longer
  prefixes it and only the relocated candidate matches.
- A folder under none of the roots is not an error. It comes back as an absolute path with forward slashes
  (BHV-PATHS-019). A drive root stays a root, `E:/`, because `E:` alone means the current directory on that drive
  (BHV-PATHS-020).
- A sibling that only shares a name prefix with a root, such as `Documents2` next to `Documents`, is not inside it
  (BHV-PATHS-018, BHV-PATHS-028).

## What carries over to v2

Everything on this page is a requirement for the rebuild, because the catalog format is shared: a `games.json`
written by v1 holds these tokens and v2 must read it. The rebuild must keep the five-variable list closed, the
unresolved-variable failure, the longest-match template conversion and the lookup through the shell rather than the
profile path. The tests for them run against both drivers through the acceptance suite, with expected folders taken
from the driver and not from the machine.
