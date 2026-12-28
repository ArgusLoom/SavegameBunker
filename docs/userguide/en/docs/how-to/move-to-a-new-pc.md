# Move to a new PC

Two things move with you: your games list (`games.json`) and your backup folder. The window settings
stay on the old PC.

## The portable way: everything on one stick

Keep `SavegameBunker.exe`, `games.json` and the backups on a USB stick or external drive, with a
relative `backupRoot` in the games list. A relative path is looked up next to the games list, so it
works whatever drive letter Windows gives the stick. See
[Games list file format](../reference/games-list-format.md).

On the new PC, run the `.exe` on the stick. A games list that is not next to the `.exe` goes on the
command line:

```powershell
SavegameBunker.exe E:\games.json
```

## The manual way

1. On the old PC, back up every game you care about.
2. Unzip SavegameBunker on the new PC.
3. Copy `games.json` next to `SavegameBunker.exe`. The download holds no `games.json`. If the app has
   already written an empty one, close the app and replace it.
4. Copy the backup folder to the new PC, or connect the drive that holds it.
5. Start the app. If the backup folder is now in another place, click **Settings**, then
   **Change backup folder…**, and pick it.

## Restore your games

1. Install each game and start it once, so that it can create its folders.
2. Select the game and click **Restore…** next to the backup you want. A game under
   **No save data yet** can be restored too.

For several games at once, select them and click **Restore newest backups…**. See
[Restore a save](restore-a-save.md).

If a game keeps its saves in another folder on the new PC, for example because you bought it in another
store, right-click it and choose **Change save folder…**.

## Will the game accept the save?

The app puts the files back exactly. Whether the game accepts them is up to the game:

- Same PC and same account: this is the case that always works.
- Another PC or another account: some games refuse the save, because they tie saves to an account.
