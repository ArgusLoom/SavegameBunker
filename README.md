# SavegameBunker

[![Latest release](https://img.shields.io/github/v/release/ArgusLoom/SavegameBunker?label=release&color=4dd300)](https://github.com/ArgusLoom/SavegameBunker/releases/latest)
![Windows 11](https://img.shields.io/badge/Windows%2011-64--bit-0078D4?logo=windows11&logoColor=white)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

SavegameBunker backs up your PC game saves and puts them back when you need them. It is a small, free Windows
app for people who have lost a save to a bad patch, a corrupted file or an uninstall, or would rather not find
out what that feels like.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
  <img src="docs/screenshot.png" alt="SavegameBunker's main window: the games that need a backup first, and the selected game with its backups">
</picture>

- Backs up one game or all games that need a backup, and skips games that haven't changed.
- Checks every new backup against your saves, file by file.
- Keeps every backup until you delete it, so you can go back further than the last save.
- Writes plain ZIP files to any folder you choose: another drive, a USB stick, a network share.
- Works without an account, a cloud service or an installer.

## Get started

You need Windows 11, 64-bit.

1. [Download the latest version](https://github.com/ArgusLoom/SavegameBunker/releases/latest), unzip it and run
   `SavegameBunker.exe`. The first time you start it, Windows may say "Windows protected your PC", because the
   app has no digital signature. Choose **More info**, then **Run anyway**.
2. Click **Find games on this PC** and choose the games to add. Later, the button is called **Find games**.
3. Close your games, then click the button at the top, for example **Back up 3 games**. The first time, the app
   asks where your backups should go.

To get a save back, select the game and click **Restore…** next to the backup you want. The app asks first, then
backs up your current saves before it replaces them.

The [user guide](https://argusloom.github.io/SavegameBunker/en/) explains the rest
([auf Deutsch](https://argusloom.github.io/SavegameBunker/de/)). It also comes with the download and works offline.

## Questions

**Does it back up by itself?**
No. You start every backup. If games need a backup, the app asks when you open it.

**I have Steam Cloud. Do I need this?**
Steam Cloud keeps your latest save in sync, even if that save is broken. SavegameBunker keeps the older ones too.

**Does it send anything over the internet?**
No. The app has no telemetry and no update check. Links, such as the one to PCGamingWiki, open in your browser.

**How do I get updates?**
Look at the [releases page](https://github.com/ArgusLoom/SavegameBunker/releases) now and then, because the app
doesn't tell you about new versions. To update, close the app and unzip the new version over the old folder. You
keep your games list.

**Where should my backups go?**
Best on a different drive. A folder on the same drive protects you from a bad patch or a mistake, but not if
the drive fails.

**Should I close the game first?**
Yes. A game that is saving during the backup can leave you with files that don't fit together.

**Can I move to a new PC?**
Yes, [the guide shows how](https://argusloom.github.io/SavegameBunker/en/how-to/move-to-a-new-pc.html). Some games
tie their saves to one account or PC, and the app can't change that.

## Limits

- **Find games** knows a built-in list of more than 1,000 games. It doesn't look for other games, and the list only
  changes with a new version. Add any other game by dragging its save folder onto the window.
- Saves that a game keeps in the Windows registry are not backed up.
- Save folders with online-only OneDrive files (in the cloud, not on your PC) haven't been tested.
- High Contrast, screen readers and keyboard shortcuts that use Alt are not supported.
- Treat a games list or backup from someone else like any file from a stranger.

If you need automatic backups, registry saves, Linux support or a much larger list of games, take a look at
[Ludusavi](https://github.com/mtkennerly/ludusavi).

The guide has [the full list of limits](https://argusloom.github.io/SavegameBunker/en/reference/limitations.html).

## Help and feedback

[Open an issue](https://github.com/ArgusLoom/SavegameBunker/issues) for a bug or an idea. **Copy version** in the
About window copies the details to paste into your report. Report security problems as described in the
[security policy](SECURITY.md).

The [releases page](https://github.com/ArgusLoom/SavegameBunker/releases) lists what changed in each version and how
to upgrade from 1.0.x.

## For developers

[![Tests](https://github.com/ArgusLoom/SavegameBunker/actions/workflows/test.yml/badge.svg)](https://github.com/ArgusLoom/SavegameBunker/actions/workflows/test.yml)

A WPF app on .NET 10. Start with [Building and releasing](docs/BUILDING.md). The
[specification](SPEC.md) says what the app does, [Design decisions](docs/DECISIONS.md) says why, and the
[changelog](CHANGELOG.md) lists every change.

## License

[MIT](LICENSE). The notices of the bundled components are in `THIRD-PARTY-NOTICES.txt` in the download.
