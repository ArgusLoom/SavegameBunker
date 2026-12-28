# Format der Spieleliste

Ihre Spiele und Ihr Sicherungsordner stehen in einer einzigen JSON-Datei, der Spieleliste.
Standardmäßig ist das `games.json` neben `SavegameBunker.exe`. Die App bearbeitet sie für Sie; Sie
können sie auch von Hand bearbeiten.

Der Download enthält keine Spieleliste. Wenn keine vorhanden ist, schreibt die App beim Start eine
kommentierte.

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

## Felder

| Feld | Bedeutung |
|---|---|
| `backupRoot` | Der Sicherungsordner. Ein vollständiger Pfad wie `E:/Backups` oder ein relativer, der neben der Spieleliste gesucht wird. Platzhalter funktionieren auch hier. Optional: Fehlt er, fragt die erste Sicherung danach. |
| `games[].id` | Der Name des Ordners dieses Spiels im Sicherungsordner. Nur `a-z`, `0-9` und `-`. Ändern Sie ihn nicht, sonst verliert das Spiel seine Sicherungen. |
| `games[].displayName` | Der im Fenster angezeigte Name. |
| `games[].saveDirTemplate` | Der eine Spielstand-Ordner des Spiels. Ein Spiel mit zwei Spielstand-Ordnern braucht zwei Einträge. |

## Pfad-Platzhalter

- `%DOCUMENTS%`: Ihr Dokumente-Ordner, auch wenn OneDrive ihn verschoben hat
- `%SAVEDGAMES%`: Ihr Ordner „Gespeicherte Spiele“
- `%APPDATA%`
- `%LOCALAPPDATA%`
- `%USERPROFILE%`

Andere Variablen werden nicht ersetzt. Schrägstriche funktionieren überall. Ein Backslash muss in
JSON verdoppelt werden.

## Die Datei von Hand bearbeiten

Klicken Sie auf **Settings** (Einstellungen) und dann auf **Open games list in editor** (Spieleliste
im Editor öffnen). Klicken Sie nach dem Speichern auf **Settings** und dann auf **Refresh**
(Aktualisieren).

- Wenn die App die Liste ändert, gehen Ihre Kommentare verloren. Die Datei, wie sie vorher war,
  bleibt als `games.json.bak` erhalten.
- Einträge, die die App nicht kennt, bleiben erhalten.
- Wurde die Datei geändert, seit die App sie geladen hat, überschreibt die App sie nicht. Sie lädt
  die Liste neu, und Sie wiederholen Ihre Änderung.
- Ist ein Eintrag beschädigt, überspringt die App ihn und ändert nichts an der Datei, bis Sie ihn
  reparieren.

## Eine andere Spieleliste verwenden

```powershell
SavegameBunker.exe E:\retro-games.json
```

Die Leiste unten nennt die geöffnete Liste. Ein normaler Start lädt nie die Liste vom letzten Mal.
**Settings**, dann **Reopen last games list** (letzte Spieleliste wieder öffnen), öffnet sie erneut.

## Wenn die Datei fehlt oder fehlerhaft ist

- Sie fehlt: Die App schreibt eine neue kommentierte Liste und startet leer.
- Sie ist fehlerhaft: Die App sagt das und lässt die Datei, wie sie ist. Sie überschreibt sie nie.
- Ihr Ordner fehlt oder ist nicht erreichbar: Die App sagt das und legt nichts an.

## Einstellungen und Protokoll

Die App führt auf jedem PC einige eigene Dateien unter `%LOCALAPPDATA%\SavegameBunker`:

| Datei oder Ordner | Inhalt |
|---|---|
| `settings.json` | Position des Fensters und ausgewähltes Spiel, die letzte Spieleliste (nur als Angebot, sie wieder zu öffnen) und die Protokollstufe (`error`, `warning`, `info` oder `debug`) |
| `logs` | Das Protokoll: Pfade, Spiel-Kennungen, Anzahlen und Fehlercodes, nie Dateiinhalte. **Settings**, dann **Open log folder** (Protokollordner öffnen), öffnet es. |
| `journals` | Aufzeichnungen zu Wiederherstellungen, die nicht abgeschlossen sind |
| `proven-equal.txt` | Welche Spielstände bereits gegen eine Sicherung geprüft wurden, als Hashwerte |
| `open-catalog.txt` | Die geöffnete Spieleliste, nur während die App läuft |

Fügen Sie in `settings.json` keine Kommentare ein. Die App kann die Datei dann nicht lesen, verwendet
die Standardwerte und lässt die Datei, wie sie ist.

Das Farbschema wird nicht gespeichert. **Settings**, dann **Theme** (Farbschema), bietet
**Follow Windows** (wie Windows), **Light** (hell) und **Dark** (dunkel); Ihre Wahl gilt, bis Sie die
App schließen.

Ein Start von einem USB-Stick hinterlässt diese Dateien auf jedem PC, auf dem die App läuft. Außerdem
entpackt die `.exe` einige ihrer eigenen Dateien unter `%TEMP%\.net`.
