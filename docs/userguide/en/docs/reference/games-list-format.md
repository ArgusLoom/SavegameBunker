# Games list file format

Your games and your backup folder live in one JSON file, the games list. By default it is `games.json`
next to `SavegameBunker.exe`. The app edits it for you; you can also edit it by hand.

The download holds no games list. When there is none, the app writes a commented one at the start.

```json
{
  "backupRoot": "SavegameBunkerBackups",
  "games": [
    {
      "id": "example-quest",
      "displayName": "Example Quest",
      "saveDirTemplate": "%DOCUMENTS%/Example Quest/Saves"
    }
  ]
}
```

## Fields

| Field | Meaning |
|---|---|
| `backupRoot` | The backup folder. A full path such as `E:/Backups`, or a relative one, looked up next to the games list. Placeholders work here too. Optional: without it, the first backup asks. |
| `games[].id` | The name of the game's folder inside the backup folder. Only `a-z`, `0-9` and `-`. Don't change it, or the game loses its backups. |
| `games[].displayName` | The name shown in the window. |
| `games[].saveDirTemplate` | The one save folder of the game. A game with two save folders needs two entries. |

## Path placeholders

- `%DOCUMENTS%`: your Documents folder, also when OneDrive has moved it
- `%SAVEDGAMES%`: your Saved Games folder
- `%APPDATA%`
- `%LOCALAPPDATA%`
- `%USERPROFILE%`

No other variable is expanded. Forward slashes work everywhere. A backslash must be doubled in JSON.

## Edit the file by hand

Click **Settings**, then **Open games list in editor**. After saving, click **Settings**, then
**Refresh**.

- When the app changes the list, your comments are lost. The file as it was is kept as
  `games.json.bak`.
- Entries the app does not know are kept.
- If the file changed since the app loaded it, the app does not overwrite it. It reloads the list, and
  you repeat your change.
- If an entry is damaged, the app skips it and changes nothing in the file until you fix it.

## Use another games list

```powershell
SavegameBunker.exe E:\retro-games.json
```

The bar at the bottom names the list that is open. A normal start never loads the list from last time.
**Settings**, then **Reopen last games list** opens it again.

## When the file is missing or broken

- Missing: the app writes a new commented list and starts empty.
- Broken: the app says so and leaves the file as it is. It never overwrites it.
- Its folder is missing or can't be reached: the app says so and creates nothing.

## Settings and log

The app keeps a few files of its own on each PC, under `%LOCALAPPDATA%\SavegameBunker`:

| File or folder | What is in it |
|---|---|
| `settings.json` | The window's place and selected game, the last games list (only as an offer to reopen it) and the log level (`error`, `warning`, `info` or `debug`) |
| `logs` | The log: paths, game ids, counts and error codes, never file contents. **Settings**, then **Open log folder** opens it. |
| `journals` | Records of restores that have not finished |
| `proven-equal.txt` | Which saves were already checked against a backup, as hashes |
| `open-catalog.txt` | The open games list, only while the app runs |

Don't add comments to `settings.json`. The app then can't read it, uses the defaults and leaves the file
as it is.

The theme is not stored. **Settings**, then **Theme** offers **Follow Windows**, **Light** and **Dark**;
your choice lasts until you close the app.

A run from a USB stick leaves these files on each PC it runs on. The `.exe` also unpacks some of its own
files under `%TEMP%\.net`.
