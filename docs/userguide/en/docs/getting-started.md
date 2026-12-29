# Getting started

## Download and run

[Download the latest release](https://github.com/ArgusLoom/SavegameBunker/releases/latest), unzip it,
and run `SavegameBunker.exe`. There is nothing to install.

If Windows shows "Windows protected your PC", that is SmartScreen being careful about an app that is
not code-signed. Choose **More info**, then **Run anyway**.

## The first window

At the first start the app writes a `games.json` file, your games list, next to the `.exe`. The window
says **Keep your game saves safe** and offers two ways to add games:

- **Find games on this PC**
- **Add a game manually…**

You can also drag a save folder onto the window.

## Find your games

1. Click **Find games on this PC**.
2. SavegameBunker checks its built-in list of known games against this PC. Every game it finds is
   ticked.
3. Untick the games you don't want, then click the add button, for example **Add 3 games**.

Nothing is added before that last click. Later, the same search is the **Find games** button under the
list.

## Add a game it didn't find

Click **Add game** under the list, type the name and choose the save folder with **Browse…**. See
[Add a game](how-to/add-a-game.md).

## Make your first backup

1. Click the button at the top, for example **Back up 3 games**.
2. The first time, the app asks **Where should backups go?** Click **Browse…** and pick a folder, then
   click **Use this folder**.

A second drive, such as an external or USB drive, keeps your backups if this PC's drive fails. A folder
on the same drive is allowed too. See
[Change the backup folder](how-to/change-the-backup-folder.md).

!!! warning "Close the game first"
    A running game can write while the backup reads, and then the copied files may not fit together.
    Back up after you have quit the game.

## Read the list

The games are grouped by what they need from you:

| Group | What you find there |
|---|---|
| **Needs you** | Games to back up, and games with something to fix |
| **Can't check right now** | The backups or the folders can't be reached. Is the drive plugged in? |
| **Backed up** | Nothing to do. The row says when the last backup was made. |
| **No save data yet** | There is no save folder, or nothing in it |

A game in **Needs you** says why:

| Status | What it means |
|---|---|
| **Changed** | The saves differ from the backup |
| **Never backed up** | No backup of this game yet |
| **Last backup incomplete** | Some files could not be read at the last backup |
| **Not fully checked** | The app can't see enough to say that nothing changed |
| **Blocked** | Something has to be fixed first, for example a save folder that overlaps the backup folder |

Select a game to see its save folder, its save data and its backups. If some files cannot be read, a
**Note** there names them. They are not counted and would not be backed up.

The app checks the games at every start. To check again, click **Settings** at the bottom right, then
**Refresh**.

## The reminder at the start

If a game needs a backup when you start the app, it may ask once, for example **3 games need a
backup**. **Back up 3 games** backs them up. **Not now** changes nothing.

## Next steps

- [Back up your saves](how-to/back-up-your-saves.md)
- [Restore a save](how-to/restore-a-save.md)
- [Keyboard shortcuts](reference/keyboard-shortcuts.md)
- [What SavegameBunker doesn't do](reference/limitations.md)
