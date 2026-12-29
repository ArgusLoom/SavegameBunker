# SavegameBunker

[![Tests](https://github.com/ArgusLoom/SavegameBunker/actions/workflows/test.yml/badge.svg)](https://github.com/ArgusLoom/SavegameBunker/actions/workflows/test.yml)
[![Latest release](https://img.shields.io/github/v/release/ArgusLoom/SavegameBunker?label=release&color=4dd300)](https://github.com/ArgusLoom/SavegameBunker/releases/latest)
![Windows 11](https://img.shields.io/badge/Windows%2011-64--bit-0078D4?logo=windows11&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**Keep your save games safe — and get them back when you need them.**

A bad patch, a corrupted file, an uninstall that takes too much with it: hundreds of hours can be gone in a
second. SavegameBunker copies your PC game saves to a folder you choose and puts them back when you ask.
One window, no account, nothing to install.

![SavegameBunker's main window: the games grouped by what needs you, and the selected game with its backups](docs/screenshot-dark.png)

**[⬇ Download the latest version](https://github.com/ArgusLoom/SavegameBunker/releases/latest)** ·
[User guide](https://argusloom.github.io/SavegameBunker/en/) ·
[Deutsche Anleitung](https://argusloom.github.io/SavegameBunker/de/)

## What it does for you

- 👀 **One look tells you if you're safe.** The top of the window says it in one sentence, and the games that
  need you come first in the list.
- 🔎 **It knows where more than 1,000 games keep their saves.** **Find games** looks for them on your PC, and
  you choose which ones to add. Any other game is added in a moment: drag its save folder onto the window.
- 💾 **One click backs up everything that needs it.** Games that haven't changed are skipped, so your
  drive doesn't fill up with copies of the same save.
- ✅ **Every backup is checked.** SavegameBunker reads each new backup again and compares it with your saves
  before it counts.
- ↩️ **Go back to any earlier backup.** Pick it by date. Your current saves are backed up first, so you can
  change your mind later.
- 🛟 **Prepared for a crash or a power cut.** If a restore is interrupted, the next start tells you and helps you
  finish it or put your old saves back.
- 🔌 **Your backups stay yours.** They are plain ZIP files on a USB stick, an external drive, a network share
  or any other folder. No cloud, no account.
- 🕹️ **The game doesn't have to be installed.** Keep the saves of a game you removed, and bring them back
  when you play it again.

## Get started in a minute

1. **[Download the latest version](https://github.com/ArgusLoom/SavegameBunker/releases/latest)**, unzip it and
   run `SavegameBunker.exe`. You need Windows 11 and nothing else.

   > Windows may say "Windows protected your PC" the first time, because the app isn't code-signed.
   > Choose **More info**, then **Run anyway**.

2. Click **Find games on this PC**, untick what you don't want and add the rest.
3. Click the button at the top, for example **Back up 3 games**. The first time, you choose where your
   backups go.

That's it — your saves are safe. 🎉

**Game not found?** Click **Add game** and pick its save folder. If you don't know where that is,
**Look up the save location on PCGamingWiki** in the same dialog helps.

## Getting your saves back

Select the game, click **Restore…** next to the backup you want, and confirm. SavegameBunker then:

1. backs up your current saves, and stops if that fails,
2. unpacks and checks the backup you picked, before it touches your save folder,
3. swaps it in, and deletes the old folder only when the copy from step 1 is proven to hold every file.

If you'd lose newer progress, the question says so first. **Cancel** is the default, and then nothing changes.

## Good to know

**Does it back up by itself?**
No. You decide when. If games need a backup, SavegameBunker asks once when you start it.

**I have Steam Cloud. Do I need this?**
Cloud sync keeps your *latest* save on every PC, and that can include a broken or overwritten one. A backup
keeps the earlier ones too.

**Where should my backups go?**
Best on a different drive. A folder on the same drive is fine against accidents and bad patches, but not
if that drive fails.

**Should I close the game first?**
Yes. A game that is writing a save during the backup can leave you with files that don't fit together.

**Can I move to a new PC?**
Yes: take the app, your `games.json` and your backup folder along
([how to](https://argusloom.github.io/SavegameBunker/en/how-to/move-to-a-new-pc.html)). Some games tie their saves to one account or PC. SavegameBunker
puts the files back exactly, but it can't make a game accept them.

**Does it ever delete anything?**
Backups go only one at a time, when you ask for it and confirm. Removing a game from the list deletes neither
its saves nor its backups.

**What can't it do?**
It has no support for High Contrast, screen readers or Alt access keys. Save folders with online-only OneDrive
files were not tested with a real OneDrive client. A backup or games list from someone else deserves the same
care as any file from a stranger. The guide has [the full list](https://argusloom.github.io/SavegameBunker/en/reference/limitations.html).

## Coming from version 1?

Close the app and unzip version 2 over the old folder. Your games list and your backups carry over. What is new,
where things moved and how to go back is in the
[release notes of 2.0.0](https://github.com/ArgusLoom/SavegameBunker/releases/tag/v2.0.0).

## More help

- **[User guide](https://argusloom.github.io/SavegameBunker/en/)**, step by step, also [in German](https://argusloom.github.io/SavegameBunker/de/). It is in the
  download too and works offline: **Settings**, **About SavegameBunker**, **User guide**.
- **[Keyboard shortcuts](https://argusloom.github.io/SavegameBunker/en/reference/keyboard-shortcuts.html)**: **Ctrl+B** backs up the selected game,
  **Ctrl+R** restores its newest backup.
- **[Portable use and the games list file](https://argusloom.github.io/SavegameBunker/en/reference/games-list-format.html)**: run everything from a USB
  stick, or keep several lists.
- **Something wrong, or an idea?** [Open an issue](https://github.com/ArgusLoom/SavegameBunker/issues).
  **Copy version** in the About window gives you the details to paste. For a security problem, see the
  [security policy](SECURITY.md).

## For developers

SavegameBunker is a WPF app on .NET 10. [Building and releasing](docs/BUILDING.md) ·
[Specification](SPEC.md) · [Design decisions](docs/DECISIONS.md) · [Changelog](CHANGELOG.md)

## License

[MIT](LICENSE) — free to use, share and change. The download also carries the notices of the components
inside it, in `THIRD-PARTY-NOTICES.txt`.
