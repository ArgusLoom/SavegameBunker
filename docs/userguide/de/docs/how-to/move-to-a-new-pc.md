# Umzug auf einen neuen PC

Zwei Dinge ziehen mit Ihnen um: Ihre Spieleliste (`games.json`) und Ihr Sicherungsordner. Die
Fenstereinstellungen bleiben auf dem alten PC.

## Der portable Weg: alles auf einem Stick

Bewahren Sie `SavegameBunker.exe`, `games.json` und die Sicherungen auf einem USB-Stick oder einer
externen Festplatte auf, mit einem relativen `backupRoot` in der Spieleliste. Ein relativer Pfad wird
neben der Spieleliste gesucht; er funktioniert also unabhängig davon, welchen Laufwerksbuchstaben
Windows dem Stick gibt. Siehe
[Format der Spieleliste](../reference/games-list-format.md).

Starten Sie auf dem neuen PC die `.exe` auf dem Stick. Eine Spieleliste, die nicht neben der `.exe`
liegt, geben Sie auf der Kommandozeile an:

```powershell
SavegameBunker.exe E:\games.json
```

## Der manuelle Weg

1. Sichern Sie auf dem alten PC jedes Spiel, das Ihnen wichtig ist.
2. Entpacken Sie SavegameBunker auf dem neuen PC.
3. Kopieren Sie `games.json` neben `SavegameBunker.exe`. Der Download enthält keine `games.json`. Hat
   die App schon eine leere angelegt, schließen Sie die App und ersetzen Sie die Datei.
4. Kopieren Sie den Sicherungsordner auf den neuen PC, oder schließen Sie das Laufwerk an, auf dem er
   liegt.
5. Starten Sie die App. Liegt der Sicherungsordner jetzt an einem anderen Ort, klicken Sie auf
   **Settings** (Einstellungen), dann auf **Change backup folder…** (Sicherungsordner ändern), und
   wählen Sie ihn aus.

## Ihre Spiele wiederherstellen

1. Installieren Sie jedes Spiel und starten Sie es einmal, damit es seine Ordner anlegen kann.
2. Wählen Sie das Spiel aus und klicken Sie neben der gewünschten Sicherung auf **Restore…**
   (Wiederherstellen). Auch ein Spiel unter **No save data yet** (noch keine Spielstände) lässt sich
   wiederherstellen.

Für mehrere Spiele auf einmal wählen Sie diese aus und klicken auf **Restore newest backups…**
(neueste Sicherungen wiederherstellen). Siehe [Einen Spielstand wiederherstellen](restore-a-save.md).

Wenn ein Spiel seine Spielstände auf dem neuen PC in einem anderen Ordner ablegt, zum Beispiel weil
Sie es in einem anderen Store gekauft haben, klicken Sie mit der rechten Maustaste darauf und wählen
Sie **Change save folder…** (Spielstand-Ordner ändern).

## Akzeptiert das Spiel den Spielstand?

Die App legt die Dateien exakt zurück. Ob das Spiel sie akzeptiert, entscheidet das Spiel:

- Gleicher PC und gleiches Konto: Das ist der Fall, der immer funktioniert.
- Anderer PC oder anderes Konto: Manche Spiele lehnen den Spielstand ab, weil sie Spielstände an ein
  Konto binden.
