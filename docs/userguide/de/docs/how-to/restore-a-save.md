# Einen Spielstand wiederherstellen

Beim Wiederherstellen wird der gesamte Spielstand-Ordner eines Spiels durch den Inhalt einer
Sicherung ersetzt. Schließen Sie vorher das Spiel.

## Eine Sicherung wiederherstellen

1. Wählen Sie das Spiel aus. Seine Sicherungen stehen rechts, die neueste zuerst. Eine lange Liste
   ist gekürzt; eine Schaltfläche wie **Show older backups (12 more)** (ältere Sicherungen anzeigen,
   12 weitere) zeigt den Rest.
2. Klicken Sie neben der gewünschten Sicherung auf **Restore…** (Wiederherstellen).
3. Lesen Sie die Frage und klicken Sie auf **Restore backup** (Sicherung wiederherstellen).

Um die neueste vollständige Sicherung wiederherzustellen, klicken Sie mit der rechten Maustaste auf
das Spiel und wählen Sie **Restore newest backup…** (neueste Sicherung wiederherstellen) oder drücken
Sie **Ctrl+R**.

## Was die Frage sagt

Die Frage nennt die Sicherung mit Datum, Alter und Größe sowie den Ordner, der ersetzt wird. Sie kann
Sie außerdem warnen:

- dass das Wiederherstellen alles rückgängig macht, was Sie seit der Sicherung gespielt haben, wenn
  Ihre Spielstände neuer sind;
- dass der Spielstand-Ordner eine Verknüpfung ist, und auf welchen Ordner sie zeigt;
- dass die Sicherung unvollständig ist, sodass die Dateien fehlen werden, die nicht gelesen werden
  konnten;
- dass die Dateiliste in der Sicherung nicht zu ihren Dateien passt.

Die Standardschaltfläche ist **Cancel** (Abbrechen). Nach **Cancel** wurde nichts geschrieben.

## Was nach Restore backup passiert

1. Die Sicherheitskopie: Die App sichert zuerst Ihre aktuellen Spielstände. Wenn eine Sicherung sie
   bereits enthält, dient diese als Kopie. Schlägt die Kopie fehl, bricht die Wiederherstellung ab
   und nichts ändert sich.
2. Entpacken und prüfen: Die gewählte Sicherung wird neben Ihrem Spielstand-Ordner entpackt und
   geprüft.
3. Tauschen: Der alte Ordner wird beiseitegeschoben und der neue tritt an seine Stelle.
4. Aufräumen: Der alte Ordner wird nur dann gelöscht, wenn nachgewiesen ist, dass die
   Sicherheitskopie jede Datei darin enthält.

Bis zum Tausch können Sie auf **Cancel** klicken. Der Tausch dauert ein paar Sekunden und kann nicht
gestoppt werden.

## Was das Ergebnis sagt

Nach einer Wiederherstellung nennt die App das Spiel und die Sicherung, aus der wiederhergestellt
wurde. Wenn es etwas zu kopieren gab, sagt sie auch, dass Ihre Spielstände von vor der
Wiederherstellung als neueste Sicherung aufbewahrt werden. **Show in folder** (im Ordner anzeigen)
öffnet diese Kopie, und die Liste der Sicherungen markiert sie, bis Sie die App schließen.

Ist diese Kopie [zu groß, als dass die App sie wiederherstellen kann](back-up-your-saves.md#sehr-groe-sicherungen),
sagt das Ergebnis das. Um die früheren Spielstände zurückzubekommen, entpacken Sie die Datei von Hand.

Wenn nicht nachgewiesen werden konnte, dass der alte Ordner vollständig in der Sicherheitskopie
steckt, oder wenn er sich nicht löschen ließ, bleibt er neben dem Spielstand-Ordner liegen. Die
Details des Spiels nennen ihn und bieten **Open folder** (Ordner öffnen) an. Er kann Spielstände
enthalten, die in keiner Sicherung stehen. Prüfen Sie ihn deshalb, bevor Sie ihn löschen.

Schlägt die Wiederherstellung fehl, sagt die App, warum. Ein Fehler vor dem Tausch lässt Ihre
Spielstände so, wie sie waren.

## Wenn eine Wiederherstellung nicht startet

- Das Sicherungslaufwerk ist nicht angeschlossen.
- Der Spielstand-Ordner ist das Stammverzeichnis eines Laufwerks, oder der Ordner, der ihn enthalten
  soll, fehlt. Starten Sie auf einem neuen PC das Spiel einmal, damit es seine Ordner anlegen kann.
- Der Spielstand-Ordner überschneidet sich mit dem Sicherungsordner. Siehe
  [Den Sicherungsordner ändern](change-the-backup-folder.md).
- Ein Spiel hat den Spielstand-Ordner noch geöffnet. Schließen Sie es und versuchen Sie es erneut.

## Mehrere Spiele wiederherstellen

1. Wählen Sie die Spiele mit **Ctrl+Klick** oder **Shift+Klick** aus.
2. Klicken Sie auf **Restore newest backups…** (neueste Sicherungen wiederherstellen).
3. Antworten Sie für jedes Spiel: **Restore backup**, **Skip this game** (dieses Spiel überspringen)
   oder **Cancel all** (alle abbrechen).

**Cancel all** ist die Standardschaltfläche. Jedes Spiel erhält seine neueste vollständige Sicherung.
Ein Spiel ohne eine solche oder mit einer unterbrochenen Wiederherstellung wird ausgelassen und
genannt.

## Nach einer Unterbrechung

Wenn ein Absturz oder ein Stromausfall eine Wiederherstellung unterbricht, meldet der nächste Start
**A restore was interrupted** (eine Wiederherstellung wurde unterbrochen). Je nachdem, was die App auf
der Festplatte vorfindet, bietet sie einige dieser Möglichkeiten an:

- **Finish restore** (Wiederherstellung abschließen) setzt die gewählte Sicherung ein.
- **Put old saves back** (alte Spielstände zurücklegen) kehrt zu den Spielständen zurück, die Sie vor
  der Wiederherstellung hatten.
- **Keep the folders and stop asking** (Ordner behalten und nicht mehr fragen) lässt jeden Ordner, wo
  er ist. Diese Möglichkeit wird immer angeboten.

Mit **Open folder** (Ordner öffnen) können Sie zuerst nachsehen. **Not now** (jetzt nicht) ändert
nichts, und die Frage kommt beim nächsten Start wieder. Solange Sie die Sache nicht erledigt haben,
können Sie dieses Spiel nicht wiederherstellen, aber weiterhin sichern. Wenn nichts verloren gehen
kann, räumt die App auf, ohne zu fragen.

## Eine Sicherung löschen

1. Klicken Sie neben der Sicherung auf die Lösch-Schaltfläche (den Papierkorb).
2. Klicken Sie auf **Delete backup** (Sicherung löschen).

Das entfernt genau diese eine ZIP-Datei endgültig aus dem Sicherungsordner. Ihre anderen Sicherungen
und Ihre Spielstände bleiben, wie sie sind. Die App löscht alte Sicherungen nicht von selbst. Solange
eine Wiederherstellung des Spiels nicht abgeschlossen ist, können seine Sicherungen nicht gelöscht
werden.

## Wenn Sie zur Version 1 zurückgegangen sind

### Die Dateiliste passt nicht

Die Frage kann eine weitere Zeile enthalten: „The list of files in this backup does not match its
files.“ (Die Dateiliste dieser Sicherung passt nicht zu ihren Dateien.) Das passiert zum Beispiel,
wenn Version 1 der App Spielstände sichert, die sie aus einer Sicherung der Version 2
wiederhergestellt hat, und auch andere Ursachen sind möglich. Die App ignoriert die Liste dann: Sie
kann jede Datei auf Beschädigung prüfen, aber nicht, ob Dateien fehlen oder ersetzt wurden.

### Der Ordner .savegamebunker

Wenn Version 1 eine Sicherung der Version 2 wiederherstellt, hinterlässt sie im Spielstand-Ordner
einen Ordner `.savegamebunker`. Löschen Sie diesen Ordner, bevor Sie mit Version 2 wiederherstellen.
Sonst behält die App Ihren alten Spielstand-Ordner neben dem neuen.

## Andere PCs und Konten

Ein Spiel kann einen Spielstand von einem anderen PC oder einem anderen Konto ablehnen, weil viele
Spiele Spielstände an ein Konto binden. Die App legt die Dateien exakt zurück; sie kann das Spiel
nicht dazu bringen, sie zu akzeptieren. Siehe [Umzug auf einen neuen PC](move-to-a-new-pc.md).
