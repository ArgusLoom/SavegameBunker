# SavegameBunker

[![Tests](https://github.com/ArgusLoom/SavegameBunker/actions/workflows/test.yml/badge.svg)](https://github.com/ArgusLoom/SavegameBunker/actions/workflows/test.yml)
[![Latest release](https://img.shields.io/github/v/release/ArgusLoom/SavegameBunker?label=release&color=4dd300)](https://github.com/ArgusLoom/SavegameBunker/releases/latest)
![Windows 11](https://img.shields.io/badge/Windows%2011-64--bit-0078D4?logo=windows11&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**Keep your save games safe — and get them back when you need them.**

Hundreds of hours in a save file deserve better than hoping nothing goes wrong. SavegameBunker copies
your PC game saves to a folder you choose and puts them back when you ask. One window,
no account, nothing to install.

![SavegameBunker's main window: the games grouped by what needs you, and the selected game with its backups](docs/screenshot-dark.png)

## Why you'll like it

- 👀 **You see at a glance what needs attention.** A band at the top answers whether everything is
  safe, and the list puts the games that need you first.
- 📚 **A curated save-path library is built in.** We hand-check where popular games keep their
  saves and ship that library with the app. **Find games** checks it against your PC and
  offers to add what it finds — ready to back up. Nothing is added before you say so. Games outside
  the library you add by hand (see below).
- 💾 **Backing up is one click** — for one game, for the ones you select, or for every game that
  needs it.
- ↩️ **Restoring is careful.** SavegameBunker asks before it touches anything, and makes a safety copy
  of your current saves before it replaces them. Say no, and nothing happens.
- 🔌 **Your backups go where you want** — a USB stick, an external drive, a network share, or
  simply another folder.
- 🧳 **No installer, no account, no cloud.** The app is a single file. Your saves stay yours.

## Get started in a minute

1. **[Download the latest release](https://github.com/ArgusLoom/SavegameBunker/releases/latest)**,
   unzip it, and run `SavegameBunker.exe`. That's all — no installer and nothing else to download.

   > Windows may show a "Windows protected your PC" notice the first time. That's SmartScreen
   > being cautious about a new app that isn't code-signed; choose **More info → Run anyway**.

2. Click **Find games on this PC**. (Later the button under the list is called **Find games**.)
   SavegameBunker looks for the save folders it knows. Untick the games you don't want and add the rest.

   Game not found? Click **Add game**, type its name and pick its save folder with **Browse…** — or
   just drag the save folder onto the window. Not sure where a game keeps its saves? **Look up the
   save location on PCGamingWiki** in that dialog opens a web search for you.

3. Click **Back up n games** at the top, where n is the number of games that need it. The first time,
   SavegameBunker asks where your backups should go and remembers the answer.

That's it — your saves are safe. 🎉

## Reading the list

The games are grouped by what they need from you:

| Group | What you find there |
|---|---|
| **Needs you** | Games to back up, and games with something to fix |
| **Can't check right now** | The backups or the folders can't be reached — is the drive plugged in? |
| **Backed up** | Nothing to do. The row says when the last backup was made. |
| **No save data yet** | There's nothing in the save folder — maybe you haven't played yet. |

A row in the first group says why it is there:

| You see | What it means |
|---|---|
| **Changed** | The saves differ from the backup. A good moment to back up. |
| **Never backed up** | This game has saves but no backup at all yet. |
| **Last backup incomplete** | Some files could not be read at the last backup. |
| **Not fully checked** | SavegameBunker can't see enough to say that nothing changed. |
| **Blocked** | Something has to be changed first, for example a save folder that overlaps the backup folder. |

Select a game to see its save folder, the size of its saves, when they last changed and its backups.

## Backing up

- **One game:** select it and click **Back up**, or use its right-click menu.
- **Every game that needs it:** click **Back up n games** at the top.
- **Just the ones you pick:** Ctrl+click or Shift+click the games, then click **Back up selected**.

If nothing changed since the last backup, no new one is written and you are told so. **Back up anyway**,
in the menu of a game, writes one regardless. A running backup shows how far it is and can be cancelled.

Have a long list? Type in the search box to narrow it down.

**One tip:** close the game before you back it up, so it isn't in the middle of writing a save.

## Getting your saves back

Select a game and click **Restore…** next to the backup you want — each one is listed with its date,
age and size. SavegameBunker then works in this order:

1. **It asks first.** The question names the backup and the folder that will be replaced, and warns you
   if your current saves are *newer* than the backup. The default is **Cancel**, and after **Cancel**
   nothing has been written.
2. **It makes a safety copy** of your current saves — after you chose **Restore backup**, not before. A
   backup that already holds them serves as the copy. If the copy fails, nothing changes.
3. **It swaps the backup in.** The backup is unpacked beside your save folder and checked, the old folder
   is moved aside and the new one takes its place.
4. **It cleans up only with proof.** The old folder is deleted when the safety copy is shown to hold every
   file in it. Otherwise it stays, and you are told where.

If something fails, the app says what. A problem before the swap leaves your saves as they were. If the
restore is cut off by a crash or a power cut, the next start tells you and offers what is safe in that
situation: **Finish restore**, **Put old saves back** or **Keep the folders and stop asking**. You can
cancel a restore up to the swap; the swap itself takes a few seconds and can't be stopped.

Restoring several games? Select them and click **Restore newest backups…**. Each game gets its newest
backup, and SavegameBunker asks about every game separately: **Restore backup**, **Skip this game** or
**Cancel all**.

**Moving to a new PC?** Bring the app, your `games.json` and your backup folder along, then restore. One
honest caveat: some games tie their saves to a particular Steam account or machine. SavegameBunker puts
the files back faithfully, but it can't make a game accept them.

## Good to know

- **SavegameBunker backs up when you tell it to.** There's no automatic backup. If games need one, it
  asks once at startup; **Not now** is a fine answer.
- **For real peace of mind, back up to a different drive.** A backup on the same disk as your
  saves protects you from accidents and bad patches, but not from that disk failing.
- **A backup of unchanged saves is not written twice.**
- **The backup folder and a save folder must be apart.** Neither may lie inside the other.
- **Removing a game from the list deletes nothing.** Your saves and backups stay where they are.
  Backups are deleted only one at a time, when you ask for it and confirm.
- **OneDrive:** save folders with online-only OneDrive files were not checked with a real OneDrive client.
- **The app keeps a few files on each PC**, under `%LOCALAPPDATA%\SavegameBunker`: its settings, its log,
  a small file of finished checks, the record of an interrupted restore and, while it runs, the path of
  the open games list. It does so also when you run it from a USB stick.
- **The built-in game list is hand-maintained and never fetched.** It ships as a fixed snapshot inside
  `SavegameBunker.exe`, so newly released games and games that move their save folder are not in it until
  the next release. **Find games** finds only what that list knows. If an entry looks off, choose
  **Change save folder…** in the menu of the game.
- **A backup is a plain ZIP.** You can unzip it by hand if you ever need to. Explorer can fail on very
  long paths.
- **It only does saves.** SavegameBunker isn't a launcher and isn't cloud sync. It copies the folders
  you point it at, and nothing else.
- **Not included:** High Contrast, screen reader support and Alt access keys.
- **Got a games list or backups from someone else?** Treat them like any other file from a
  stranger. SavegameBunker never runs programs from them — but it will restore whatever you pick.

## Coming from 1.0.x

Close the old app, then unzip the new version over its folder, or unzip it anywhere and copy your
`games.json` next to it. The download holds no `games.json`, so your list stays as it is, and your old
backups are listed and can be restored.

You can go back: [1.0.2](https://github.com/ArgusLoom/SavegameBunker/releases/tag/v1.0.2) reads the same
games list and can restore backups made by version 2. Finish an interrupted restore in version 2 first.
After a restore with 1.0.2, delete the `.savegamebunker` folder it leaves in the save folder. Before you
switch, read what going back costs in the
[2.0.0 release notes](https://github.com/ArgusLoom/SavegameBunker/releases/tag/v2.0.0).

## Keyboard shortcuts

| Keys | What happens |
|---|---|
| **Ctrl+B** | Back up the focused game |
| **Ctrl+R** | Restore the newest backup of the focused game |
| **Ctrl+click**, **Shift+click** | Select several games |

The **Settings** menu at the bottom right holds **Change backup folder…**, **Refresh**, **Open games list
in editor**, **Reopen last games list**, **Open log folder**, **Theme** and **About SavegameBunker**. The
theme is **Follow Windows** unless you pick **Light** or **Dark**; that choice holds for this run only.
The menu of a game holds, among others, **Open save folder**, **Change save folder…** and **Remove from
list…**.

## Want more detail?

The [user guide](https://argusloom.github.io/SavegameBunker/) walks through the tasks step by
step — in [English](https://argusloom.github.io/SavegameBunker/en/) and in
[German](https://argusloom.github.io/SavegameBunker/de/). The same guide ships inside the download and
opens offline: **About SavegameBunker** in the **Settings** menu, then **User guide**.

## For the curious

<details>
<summary>Where SavegameBunker keeps its settings</summary>

Your games and your backup folder live in one small file, `games.json`, next to `SavegameBunker.exe`.
The download does not contain it: the app writes a commented template at the first start when there is
none. The app edits the file for you. You can edit it by hand too (**Open games list in editor** opens
it). Comments don't survive a change made from the app; the file as it was is kept as `games.json.bak`.

```json
{
  "backupRoot": "SavegameBunkerBackups",
  "games": [
    {
      "id": "witcher3",
      "displayName": "The Witcher 3: Wild Hunt",
      "saveDirTemplate": "%DOCUMENTS%/The Witcher 3/gamesaves"
    }
  ]
}
```

Save folders can use `%DOCUMENTS%`, `%SAVEDGAMES%`, `%APPDATA%`, `%LOCALAPPDATA%` and
`%USERPROFILE%`, and forward slashes work everywhere.

A second file, `%LOCALAPPDATA%\SavegameBunker\settings.json`, holds what belongs to the PC and not to the
list: the window's place, the last games list (only as an offer to reopen it) and the log level. It never
chooses which list loads.

**Portable setup:** start SavegameBunker with another list — `SavegameBunker.exe D:\retro-games.json` — and
a relative `backupRoot` is looked up next to that file. Put the exe, the list and the backups on
one USB stick, and it works on another PC, whatever drive letter Windows gives it.

</details>

<details>
<summary>Building from source</summary>

You need the .NET 10 SDK. The app has two shipped NuGet packages, WPF-UI 4.3.0 and
CommunityToolkit.Mvvm 8.4.2, plus a build-only analyzer that never reaches the output. `dotnet build`
works on Windows, Linux and macOS; running the app needs Windows.

```powershell
dotnet build SavegameBunker.sln
dotnet test SavegameBunker.sln
dotnet run --project src/SavegameBunker.App
```

`dotnet test` on the whole solution needs Windows. The tests of `SavegameBunker.Core` and the acceptance
suite are portable and also run on Linux; the app tests run on Windows only.

The single-file publish command is in [Releasing](#releasing). The exe it makes runs without the SDK or a
.NET runtime.

### Releasing

Releases are built by CI ([`release.yml`](.github/workflows/release.yml)) when a `v*` tag is
pushed. Before pushing the tag:

- make sure the test suite is green. [`test.yml`](.github/workflows/test.yml) runs it for every push and
  pull request (and on demand from the Actions tab), and the release workflow runs it again and stops if
  it fails;
- confirm the CHANGELOG has a `## [<Version>] - YYYY-MM-DD` section (it becomes the release
  notes) and the `<Version>` in `src/SavegameBunker.App/SavegameBunker.App.csproj` matches the tag.

The workflow has these jobs:

1. `test` runs the test suite.
2. `guide` builds the user guide in English and German.
3. `package` publishes the exe, adds the guide as `help/`, `LICENSE.txt` and `THIRD-PARTY-NOTICES.txt`
   (the license and notice files of every package inside the exe), and zips it with a SHA-256 file.
4. `release` creates the GitHub release, `attest` attaches build provenance and `pages` publishes the
   guide. These three run for a tag only.

Starting the workflow by hand on a branch is a dry run: it tests, builds and packs the whole download
and publishes nothing.

The exe of a release can be rebuilt byte for byte from its tag on the same CI image with the same SDK
version; the release notes name the SDK version and the image. The help pages and the ZIP are not part of
this claim, and neither is a build on another system.

To publish the single-file exe locally, use the flags of the workflow (which also stamps the release date
with `-p:BuildDate`):

```powershell
dotnet publish src/SavegameBunker.App/SavegameBunker.App.csproj -c Release -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:EnableWindowsTargeting=true -p:DebugType=none -p:DebugSymbols=false -o publish
```

</details>

## License

[MIT](LICENSE) — free to use, share and change. The download also carries the notices of the components
inside it, in `THIRD-PARTY-NOTICES.txt`.
