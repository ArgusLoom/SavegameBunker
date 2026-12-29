# Spielstände sichern

Schließen Sie das Spiel, bevor Sie es sichern, damit es keinen Spielstand schreibt, während die App
liest.

## Ein einzelnes Spiel sichern

Wählen Sie das Spiel aus und klicken Sie auf **Back up** (Sichern). Sie können auch mit der rechten
Maustaste auf das Spiel klicken und **Back up** wählen oder **Ctrl+B** drücken.

## Mehrere Spiele sichern

1. Wählen Sie die Spiele mit **Ctrl+Klick** oder **Shift+Klick** aus.
2. Klicken Sie auf **Back up selected** (ausgewählte sichern).

## Alle Spiele sichern, die es brauchen

Klicken Sie auf die Schaltfläche oben, zum Beispiel **Back up 3 games** (3 Spiele sichern). Sie nimmt
jedes Spiel, das geändert, noch nie gesichert, unvollständig gesichert oder nicht vollständig geprüft
ist.

Schlägt die Sicherung eines Spiels fehl, hält das die anderen nicht auf. Eine Zeile oben zählt danach,
was gesichert wurde, und nennt die Spiele, bei denen es nicht geklappt hat. Sie bleibt stehen, bis Sie sie
schließen oder etwas anderes starten.

## Die erste Sicherung

Wenn noch kein Sicherungsordner festgelegt ist, fragt die App **Where should backups go?** (Wohin
sollen die Sicherungen?). Wählen Sie mit **Browse…** (Durchsuchen) einen Ordner und klicken Sie auf
**Use this folder** (diesen Ordner verwenden). Wenn Sie abbrechen, wird nichts gesichert.

## „Already backed up“

Wenn die Spielstände genau mit denen der neuesten Sicherung übereinstimmen, schreibt die App keine
neue („Already backed up“ heißt „bereits gesichert“). Sie sagt das, zum Beispiel
**Already backed up · nothing in Example Quest changed since 25 Nov. 2027, 18:30** (bereits
gesichert, seit diesem Zeitpunkt hat sich in Example Quest nichts geändert).

**Back up anyway** (trotzdem sichern) schreibt auf jeden Fall eine neue Sicherung. Sie finden es in
dieser Meldung und im Rechtsklick-Menü des Spiels. Nutzen Sie es, wenn Sie eine weitere Kopie mit
dem heutigen Datum möchten oder der letzten nicht trauen.

## Fortschritt und Abbrechen

Während eine Sicherung läuft, zeigt der obere Bereich des Fensters, wie viel erledigt ist und wie
schnell es geht. Klicken Sie auf **Cancel** (Abbrechen), um sie zu stoppen. Eine abgebrochene
Sicherung hinterlässt keine halb geschriebene ZIP-Datei.

## Wenn eine Datei nicht gelesen werden kann

Ein laufendes Spiel oder fehlende Zugriffsrechte können eine Datei gesperrt halten. Die Sicherung
enthält dann die anderen Dateien, und die App sagt das, zum Beispiel
**Backed up Example Quest, but 2 files couldn't be read.** (Example Quest wurde gesichert, aber 2
Dateien konnten nicht gelesen werden).

- Das Spiel zeigt dann **Last backup incomplete** (letzte Sicherung unvollständig) oder
  **Not fully checked** (nicht vollständig geprüft), es sei denn, eine frühere vollständige Sicherung
  stimmt noch mit Ihren Spielständen überein.
- Die Sicherung bleibt in der Liste und Sie können sie wiederherstellen, aber sie zählt nie als
  vollständige Sicherung.
- Schließen Sie das Spiel und sichern Sie erneut.

Wenn gar keine Datei gelesen werden kann, wird keine Sicherung erstellt.

## Sehr große Sicherungen

Eine Sicherung mit mehr als 100.000 Dateien, mehr als 100.000 leeren Ordnern oder mehr als 32 GiB kann
die App nicht wiederherstellen. Sie erstellt eine solche Sicherung trotzdem, prüft und behält sie und
sagt Ihnen: **This backup is too large for the app to restore.** (Diese Sicherung ist zu groß, als dass
die App sie wiederherstellen könnte). Um diese Spielstände zurückzubekommen, entpacken Sie die Datei
von Hand. **Show in folder** (im Ordner anzeigen) in dieser Meldung führt zu ihr.
