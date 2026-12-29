# What SavegameBunker doesn't do

## Choices

These are deliberate.

- It does not back up by itself. You start every backup. At most it asks once at the start when games
  need one.
- It does not delete old backups. You delete them one at a time.
- It is not cloud sync or Steam Cloud. It copies your save folders to the folder you chose.
- It is not a launcher. It never starts games or programs from your list or your backups.
- It does not read the Windows registry. It doesn't need to know whether a game is installed.
- The list of known games is checked by hand and ships with the app. It is not updated online, so
  newer games and moved save folders are missing until the next release. See
  [Add a game](../how-to/add-a-game.md).

## Limits to know about

- Close the game first. A game that writes during a backup can leave you with files that don't fit
  together.
- A backup on the same drive as your saves does not survive that drive failing.
- OneDrive: save folders with online-only OneDrive files were not checked with a real OneDrive
  client.
- Synced folders: after a restore into a synced folder, the sync client uploads the change again.
- Another PC or account: a game can refuse the save, because many games tie saves to an account.
- A ZIP backup holds your files, their last-write times and empty folders. It does not hold file
  attributes, access rights, hard links or alternate data streams.
- Unzipping by hand: Explorer can fail on paths longer than 260 characters. Restore with the app, or
  unzip into a short path.
- Very large backups: the app can't restore a backup with more than 100,000 files, more than 100,000
  empty folders or more than 32 GiB. The backup is still made, and the app says so then; unzip it by
  hand. A restore says it too when the copy it makes of your current saves is that large. See
  [Back up your saves](../how-to/back-up-your-saves.md).
- Links: a junction or symbolic link inside a save folder is not followed, so what it points to is not
  in the backup.
- Case-sensitive folders are not supported.
- "Changed" after a restore: a restored backup of version 1, a save file dated in the future or a save
  folder on FAT32 or exFAT can leave a game marked as changed. One backup settles it.
- Files from others: treat a games list or backup from someone else like any file from a stranger. The
  app restores whatever you pick.

## Not supported yet

High Contrast and screen readers.
