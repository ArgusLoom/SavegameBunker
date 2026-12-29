# Back up your saves

Close the game before you back it up, so it isn't writing a save while the app reads.

## Back up one game

Select the game and click **Back up**. You can also right-click the game and choose **Back up**, or
press **Ctrl+B**.

## Back up several games

1. Select the games with **Ctrl+click** or **Shift+click**.
2. Click **Back up selected**.

## Back up every game that needs it

Click the button at the top, for example **Back up 3 games**. It takes every game that is changed, never
backed up, incomplete or not fully checked.

One game that fails does not stop the others. A line at the top then counts what was backed up and
names the games that failed. It stays until you dismiss it or start something else.

## The first backup

If no backup folder is set yet, the app asks **Where should backups go?** Pick a folder with
**Browse…** and click **Use this folder**. If you cancel, nothing is backed up.

## "Already backed up"

If the saves are exactly the same as in the newest backup, the app writes no new one. It says so, for
example **Already backed up · nothing in Example Quest changed since 25 Nov 2027, 18:30**.

**Back up anyway** writes a new backup regardless. You find it in that message and in the game's
right-click menu. Use it when you want another copy with today's date, or when you doubt the last one.

## Progress and Cancel

While a backup runs, the top of the window shows how much is done and how fast. Click **Cancel** to
stop. A cancelled backup leaves no half-written ZIP file behind.

## When a file can't be read

A running game or missing access rights can keep a file locked. The backup then holds the other files,
and the app says so, for example **Backed up Example Quest, but 2 files couldn't be read.**

- The game then reads **Last backup incomplete** or **Not fully checked**, unless an earlier complete
  backup still matches your saves.
- The backup stays in the list and you can restore it, but it never counts as a full backup.
- Close the game and back up again.

If no file at all can be read, no backup is made.

## Very large backups

The app can't restore a backup with more than 100,000 files, more than 100,000 empty folders or more
than 32 GiB. It still makes such a backup, checks it and keeps it, and it tells you: **This backup is
too large for the app to restore.** To get these saves back, unzip the file by hand. **Show in folder**
in that message leads to it.
