# Restore a save

Restoring replaces the whole save folder of a game with the content of one backup. Close the game
first.

## Restore one backup

1. Select the game. Its backups are listed on the right, newest first. A long list is cut; a button such as
   **Show older backups (12 more)** shows the rest.
2. Click **Restore…** next to the backup you want.
3. Read the question and click **Restore backup**.

To restore the newest complete backup, right-click the game and choose **Restore newest backup…**, or
press **Ctrl+R**.

## What the question says

The question names the backup with its date, age and size, and the folder that will be replaced. It can
also warn you:

- that restoring undoes everything you played since the backup, when your saves are newer;
- that the save folder is a link, and which folder it points to;
- that the backup is incomplete, so the files that could not be read will be missing;
- that the list of files in the backup does not match its files.

The default button is **Cancel**. After **Cancel** nothing has been written.

## What happens after Restore backup

1. The safety copy: The app backs up your current saves first. If a backup already holds them, that
   one serves as the copy. If the copy fails, the restore stops and nothing changes.
2. Unpack and check: The chosen backup is unpacked beside your save folder and checked.
3. Swap: The old folder is moved aside and the new one takes its place.
4. Clean up: The old folder is deleted only when the safety copy is shown to hold every file in it.

You can click **Cancel** up to the swap. The swap takes a few seconds and can't be stopped.

## What the result says

After a restore the app names the game and the backup it restored from. When there was something to
copy, it also says that your saves from before the restore are kept as the newest backup.
**Show in folder** opens that copy, and the backup list marks it until you close the app.

If that copy is [too large for the app to restore](back-up-your-saves.md#very-large-backups), the
result says so. To get the earlier saves back, unzip the file by hand.

If the old folder could not be shown to be fully in the safety copy, or could not be deleted, it stays
beside the save folder. The game's details name it and offer **Open folder**. It may hold saves that are
in no backup, so check it before you delete it.

If the restore fails, the app says why. A failure before the swap leaves your saves as they were.

## When a restore doesn't go ahead

- The backup drive isn't connected.
- The save folder is the root of a drive, or the folder that should contain it is missing. On a new PC,
  start the game once, so that it can create its folders.
- The save folder overlaps the backup folder. See
  [Change the backup folder](change-the-backup-folder.md).
- A game still has the save folder open. Close it and try again.

## Restore several games

1. Select the games with **Ctrl+click** or **Shift+click**.
2. Click **Restore newest backups…**.
3. Answer for each game: **Restore backup**, **Skip this game** or **Cancel all**.

**Cancel all** is the default. Each game gets its newest complete backup. A game without one, or with an
unfinished restore, is left out and named.

## After an interruption

If a crash or a power cut stops a restore, the next start says **A restore was interrupted**. Depending
on what it finds on disk, the app offers some of these:

- **Finish restore** puts the chosen backup in place.
- **Put old saves back** returns to the saves you had before the restore.
- **Keep the folders and stop asking** leaves every folder where it is. This is always offered.

**Open folder** lets you look first. **Not now** changes nothing, and the question comes back at the next
start. Until you have dealt with it, you can't restore that game, but you can still back it up. When
nothing can be lost, the app tidies up without asking.

## Delete one backup

1. Click the delete button (the bin) next to the backup.
2. Click **Delete backup**.

This removes that one ZIP file from the backup folder for good. Your other backups and your saves stay
as they are. The app does not delete old backups by itself. While a restore of the game is unfinished,
its backups can't be deleted.

## If you went back to version 1

### The list of files does not match

The question may have one more line: "The list of files in this backup does not match its files." This
happens, for example, when version 1 of the app backs up saves that it restored from a version 2 backup,
and other causes are possible. The app then ignores the list: it can check each file for damage, but not
whether files are missing or were replaced.

### The folder .savegamebunker

When version 1 restores a version 2 backup, it leaves a folder `.savegamebunker` in the save folder.
Delete that folder before you restore with version 2. Otherwise the app keeps your old save folder
beside the new one.

## Other PCs and accounts

A game can refuse a save from another PC or another account, because many games tie saves to an account.
The app puts the files back exactly; it cannot make the game accept them. See
[Move to a new PC](move-to-a-new-pc.md).
