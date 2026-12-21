---
last_mapped_commit: a901839af973db327fd11d7a880b048a02631b8a
last_mapped_at: 2026-12-21
---
# External Integrations

**Analysis Date:** 2026-12-21

SavegameBunker is an offline desktop app. It has no backend, makes no HTTP request, holds no
credentials and never reads or writes the registry (banned in every v2 project by
`build/BannedSymbols.Registry.txt`).

## Filesystem

| What | Where | Written by |
|------|-------|------------|
| Catalog | `games.json` beside the exe, or the path given on the command line | `CatalogSession` (temp, replace, one `.bak` per session) |
| Save folders | expanded from `saveDirTemplate` by `PathResolver` | restore only, through `RestoreEngine` |
| Backups | `<backupRoot>/<game id>/*.zip`, each with a `.savegamebunker/` manifest entry | `BackupEngine`, `ArchiveRelocator` |
| Restore journals | `%LOCALAPPDATA%\SavegameBunker\journals\*.json` | `JournalStore` (write-once) |
| Settings | `%LOCALAPPDATA%\SavegameBunker\settings.json` | `SettingsStore` (temp and replace) |
| Log | `%LOCALAPPDATA%\SavegameBunker\logs\savegamebunker.log`, 1 MB, five files | `FileLog` |
| Open-catalog marker | in the local data root, for the second-copy notice | `CatalogService` |

Every mutation goes through `IFileOperations`. Its one implementation, `PhysicalFileOperations`, is the
only file where the banned mutation APIs may be called (`src/.editorconfig`).

## Windows platform (App only)

- Known folders: `SHGetKnownFolderPath` and `CoTaskMemFree` in `Infrastructure/KnownFolders.cs`.
- Path resolution: two `kernel32` calls in `Infrastructure/WindowsPathCanonicalizer.cs` (final path of a link).
- Single instance: a per-user mutex in `Infrastructure/SingleInstanceGuard.cs`.
- Startup failures: `MessageBoxW` through `user32` in `StartupErrorBox.cs`, the one exempt file (OD22).
- Shell: `Process.Start` with shell execute in `Infrastructure/ShellPlatform.cs` opens folders, the
  catalog in the default editor, and links. Core bans `System.Diagnostics.Process`.
- Folder picker: `Microsoft.Win32.OpenFolderDialog` in `ShellPlatform`, behind `IShellPlatform`.

## Links (opened in the browser, never fetched)

- PCGamingWiki: `https://www.pcgamingwiki.com/`, built and allowlisted by `Core/KnownGames/WikiUrl.cs`.
  Not wired in v2 until Phase 8 (Add game).
- User guide: `https://argusloom.github.io/SavegameBunker/` (`App/Platform/HelpPath.cs`).

## CI and hosting

- GitHub repository `ArgusLoom/SavegameBunker`; GitHub Releases for the zip and its `.sha256`; GitHub
  Pages for the guide. Actions are pinned to commit SHAs. The release job uses the built-in
  `GITHUB_TOKEN` and OIDC; no repository secrets.
- `.github/dependabot.yml`: monthly grouped NuGet and Actions updates.

---

*Integration audit: 2026-12-21*
