# Erste Schritte

## Herunterladen und starten

[Laden Sie die neueste Version herunter](https://github.com/ArgusLoom/SavegameBunker/releases/latest),
entpacken Sie sie und starten Sie `SavegameBunker.exe`. Es muss nichts installiert werden.

Wenn Windows „Der Computer wurde durch Windows geschützt“ meldet, ist das SmartScreen: Der Filter ist
vorsichtig bei einer App, die nicht code-signiert ist. Wählen Sie **Weitere Informationen** und dann
**Trotzdem ausführen** (auf einem englischen Windows **More info** und **Run anyway**).

## Das erste Fenster

Beim ersten Start legt die App eine Datei `games.json`, Ihre Spieleliste, neben der `.exe` an. Das
Fenster zeigt **Keep your game saves safe** (Bringen Sie Ihre Spielstände in Sicherheit) und bietet
zwei Wege an, Spiele hinzuzufügen:

- **Find games on this PC** (Spiele auf diesem PC suchen)
- **Add a game manually…** (ein Spiel von Hand hinzufügen)

Sie können auch einen Spielstand-Ordner auf das Fenster ziehen.

## Ihre Spiele finden

1. Klicken Sie auf **Find games on this PC**.
2. SavegameBunker prüft seine eingebaute Liste bekannter Spiele gegen diesen PC. Jedes gefundene
   Spiel ist angehakt.
3. Entfernen Sie die Haken bei den Spielen, die Sie nicht möchten, und klicken Sie dann auf die
   Schaltfläche zum Hinzufügen, zum Beispiel **Add 3 games** (3 Spiele hinzufügen).

Vor diesem letzten Klick wird nichts hinzugefügt. Später finden Sie dieselbe Suche als Schaltfläche
**Find games** (Spiele suchen) unter der Liste.

## Ein Spiel hinzufügen, das die App nicht gefunden hat

Klicken Sie unter der Liste auf **Add game** (Spiel hinzufügen), geben Sie den Namen ein und wählen
Sie den Spielstand-Ordner mit **Browse…** (Durchsuchen) aus. Siehe
[Ein Spiel hinzufügen](how-to/add-a-game.md).

## Ihre erste Sicherung

1. Klicken Sie auf die Schaltfläche oben, zum Beispiel **Back up 3 games** (3 Spiele sichern).
2. Beim ersten Mal fragt die App **Where should backups go?** (Wohin sollen die Sicherungen?).
   Klicken Sie auf **Browse…**, wählen Sie einen Ordner und klicken Sie dann auf **Use this folder**
   (diesen Ordner verwenden).

Ein zweites Laufwerk, zum Beispiel eine externe Festplatte oder ein USB-Laufwerk, erhält Ihre
Sicherungen, wenn das Laufwerk dieses PCs ausfällt. Ein Ordner auf demselben Laufwerk ist ebenfalls
erlaubt. Siehe [Den Sicherungsordner ändern](how-to/change-the-backup-folder.md).

!!! warning "Spiel vorher schließen"
    Ein laufendes Spiel kann schreiben, während die Sicherung liest, und dann passen die kopierten
    Dateien möglicherweise nicht zueinander. Sichern Sie erst, nachdem Sie das Spiel beendet haben.

## Die Liste lesen

Die Spiele sind danach gruppiert, was sie von Ihnen brauchen:

| Gruppe | Was Sie dort finden |
|---|---|
| **Needs you** (braucht Sie) | Spiele, die gesichert werden sollten, und Spiele, bei denen etwas zu beheben ist |
| **Can't check right now** (zurzeit nicht prüfbar) | Die Sicherungen oder die Ordner sind nicht erreichbar. Ist das Laufwerk angeschlossen? |
| **Backed up** (gesichert) | Nichts zu tun. Die Zeile sagt, wann zuletzt gesichert wurde. |
| **No save data yet** (noch keine Spielstände) | Es gibt keinen Spielstand-Ordner, oder er ist leer |

Ein Spiel unter **Needs you** sagt, warum:

| Status | Was er bedeutet |
|---|---|
| **Changed** (geändert) | Die Spielstände weichen von der Sicherung ab |
| **Never backed up** (noch nie gesichert) | Von diesem Spiel gibt es noch keine Sicherung |
| **Last backup incomplete** (letzte Sicherung unvollständig) | Bei der letzten Sicherung konnten einige Dateien nicht gelesen werden |
| **Not fully checked** (nicht vollständig geprüft) | Die App sieht nicht genug, um sagen zu können, dass sich nichts geändert hat |
| **Blocked** (blockiert) | Erst muss etwas behoben werden, zum Beispiel ein Spielstand-Ordner, der sich mit dem Sicherungsordner überschneidet |

Wählen Sie ein Spiel aus, um seinen Spielstand-Ordner, seine Spielstände und seine Sicherungen zu
sehen. Wenn einige Dateien nicht gelesen werden können, nennt dort eine **Note** (Hinweis) diese
Dateien. Sie werden nicht gezählt und würden nicht gesichert.

Die App prüft die Spiele bei jedem Start. Um erneut zu prüfen, klicken Sie unten rechts auf
**Settings** (Einstellungen) und dann auf **Refresh** (Aktualisieren).

## Die Erinnerung beim Start

Wenn beim Start der App ein Spiel eine Sicherung braucht, fragt sie möglicherweise einmal nach, zum
Beispiel **3 games need a backup** (3 Spiele brauchen eine Sicherung). **Back up 3 games** sichert
sie. **Not now** (jetzt nicht) ändert nichts.

## Nächste Schritte

- [Spielstände sichern](how-to/back-up-your-saves.md)
- [Einen Spielstand wiederherstellen](how-to/restore-a-save.md)
- [Tastenkombinationen](reference/keyboard-shortcuts.md)
- [Was SavegameBunker nicht tut](reference/limitations.md)
