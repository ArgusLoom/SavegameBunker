# Was SavegameBunker nicht tut

## Entscheidungen

Diese sind bewusst so getroffen.

- Die App sichert nicht von selbst. Jede Sicherung starten Sie. Höchstens fragt sie einmal beim Start,
  wenn Spiele eine Sicherung brauchen.
- Sie löscht keine alten Sicherungen. Sie löschen sie einzeln.
- Sie ist keine Cloud-Synchronisierung und kein Steam Cloud. Sie kopiert Ihre Spielstand-Ordner in den
  Ordner, den Sie gewählt haben.
- Sie ist kein Launcher. Sie startet nie Spiele oder Programme aus Ihrer Liste oder Ihren Sicherungen.
- Sie liest nicht die Windows-Registrierung. Sie muss nicht wissen, ob ein Spiel installiert ist.
- Die Liste bekannter Spiele ist von Hand geprüft und wird mit der App ausgeliefert. Sie wird nicht
  online aktualisiert, deshalb fehlen neuere Spiele und verschobene Spielstand-Ordner bis zur
  nächsten Version. Siehe [Ein Spiel hinzufügen](../how-to/add-a-game.md).

## Grenzen, die Sie kennen sollten

- Schließen Sie zuerst das Spiel. Ein Spiel, das während einer Sicherung schreibt, kann Sie mit
  Dateien zurücklassen, die nicht zueinander passen.
- Eine Sicherung auf demselben Laufwerk wie Ihre Spielstände übersteht den Ausfall dieses Laufwerks
  nicht.
- OneDrive: Spielstand-Ordner mit OneDrive-Dateien, die nur online verfügbar sind, wurden nicht mit
  einem echten OneDrive-Client geprüft.
- Synchronisierte Ordner: Nach einer Wiederherstellung in einen synchronisierten Ordner lädt der
  Synchronisierungsclient die Änderung wieder hoch.
- Anderer PC oder anderes Konto: Ein Spiel kann den Spielstand ablehnen, weil viele Spiele
  Spielstände an ein Konto binden.
- Eine ZIP-Sicherung enthält Ihre Dateien, deren letzte Änderungszeiten und leere Ordner. Sie enthält
  keine Dateiattribute, Zugriffsrechte, festen Verknüpfungen (Hardlinks) oder alternativen
  Datenströme.
- Von Hand entpacken: Der Explorer kann bei Pfaden mit mehr als 260 Zeichen scheitern. Stellen Sie mit
  der App wieder her oder entpacken Sie in einen kurzen Pfad.
- Sehr große Sicherungen: Die App kann eine Sicherung mit mehr als 100.000 Dateien, mehr als 100.000
  leeren Ordnern oder mehr als 32 GiB nicht wiederherstellen. Die Sicherung wird trotzdem erstellt, und
  die App sagt das dabei; entpacken Sie sie von Hand. Eine Wiederherstellung sagt es auch, wenn die
  Kopie, die sie von Ihren jetzigen Spielständen anlegt, so groß ist. Siehe
  [Spielstände sichern](../how-to/back-up-your-saves.md).
- Verknüpfungen: Einer Junction oder symbolischen Verknüpfung innerhalb eines Spielstand-Ordners wird
  nicht gefolgt. Was sie zeigt, ist also nicht in der Sicherung.
- Ordner, in denen zwischen Groß- und Kleinschreibung unterschieden wird, werden nicht unterstützt.
- „Changed“ (geändert) nach einer Wiederherstellung: Eine wiederhergestellte Sicherung der Version 1,
  eine Spielstand-Datei mit einem Datum in der Zukunft oder ein Spielstand-Ordner auf FAT32 oder exFAT
  kann dazu führen, dass ein Spiel als geändert markiert bleibt. Eine Sicherung erledigt das.
- Dateien von anderen: Behandeln Sie eine Spieleliste oder Sicherung von jemand anderem wie jede Datei
  von einem Fremden. Die App stellt wieder her, was immer Sie auswählen.

## Noch nicht unterstützt

Der Windows-Kontrastmodus (High Contrast) und Bildschirmleseprogramme.
