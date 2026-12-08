# Brush Viewer 0.2.0

Windows-App zum Öffnen von Photoshop-Pinselsammlungen (`.abr`), GIMP-Pinseln (`.gbr`) und GIMP-Pinseln mit mehreren Spitzen (`.gih`). Die portable EXE enthält eine Beispielsammlung mit neun Pinselspitzen und läuft lokal unter Windows 10 und 11 mit .NET Framework 4.8. Alle Exportformate sind in der EXE enthalten.

## Start und Bedienung

1. [Brush Viewer.exe](dist/Brush%20Viewer.exe) auf GitHub über **Download raw file** herunterladen und unter Windows per Doppelklick starten.
2. **Pinsel öffnen** wählen oder eine `.abr`-, `.gbr`- oder `.gih`-Datei ins Fenster ziehen.
3. Eine Spitze in der Galerie auswählen. Ein Doppelklick öffnet die zoombare Detailansicht. Die Suche filtert nach Namen, die Sortierung bietet Dateireihenfolge, Namen und Bildgröße.
4. Unter **Export** das Dateiformat wählen. **Pinsel speichern** speichert die Spitze aus der Vorschau. Für mehrere Spitzen die Kontrollkästchen auf den gewünschten Kacheln anklicken. Die Export-Schaltfläche oben zeigt die Anzahl der markierten Spitzen.
5. Für alle Treffer einer Suche die Schaltfläche **Treffer exportieren** verwenden. Bei vorhandenen Markierungen bevorzugt die Schaltfläche die markierten Spitzen. Über den Pfeil daneben sind die Suchtreffer und die gesamte Sammlung weiterhin direkt erreichbar. Bereits belegte Dateinamen erhalten einen nummerierten Zusatz.

Markierungen bleiben beim Suchen und Sortieren erhalten. Die Galerie zeigt an, wie viele davon außerhalb der aktuellen Suche liegen. **Markierung aufheben** leert die Auswahl. **Strg+Klick** auf eine Kachel schaltet ihre Markierung um. **Strg+A** in der Galerie markiert alle sichtbaren Spitzen. Beim Öffnen einer anderen Datei startet die Auswahl leer.

| Exportformat | Ausgabe in Originalgröße |
| --- | --- |
| GBR | Wiederverwendbare GIMP-Pinselspitze mit Name und Spitzenabstand, als Deckkraftmaske oder in Farbe mit Alpha |
| WebP | Verlustfreies Bild mit Transparenz, einschließlich der Farbwerte vollständig transparenter Pixel |
| PNG und TIFF | Pinselspitze mit Transparenz |
| JPEG und BMP | Pinselspitze auf weißem Grund |

Bei einer GIH-Datei erhält jede enthaltene Spitze eine eigene Kachel. Beim Speichern steht ihre Position im vorgeschlagenen Dateinamen, etwa `002 - Blatt.webp`. So lässt sich die ursprüngliche Reihenfolge auch nach dem Sortieren oder Filtern wiederherstellen. Der im GBR gespeicherte Pinselname behält seinen ursprünglichen Wortlaut.

Die Ansicht **Pinselstrich** simuliert wiederholte Abdrücke der ausgewählten Spitze. Jede Exportdatei enthält die Spitze in ihrer Originalgröße. **Strg+O** öffnet eine Pinseldatei, **Strg+F** aktiviert die Suche und **Strg+S** speichert die Auswahl.

## Unterstützte Inhalte

Der Importer liest eingebettete Rasterspitzen aus ABR 1 und 2 sowie aus ABR 6, 7, 9 und 10 mit den Unterversionen 1 und 2. Er verarbeitet rohe und PackBits-komprimierte Masken mit 1, 8 oder 16 Bit. Für den Bildexport werden 16-Bit-Masken in 8-Bit-Deckkraft umgerechnet. Mehrere Photoshop-Vorgaben können dieselbe Spitze verwenden. Die Galerie zeigt jede eingebettete Maske einmal an.

GBR 1 und 2 unterstützen im Viewer Graustufenmasken und farbige RGBA-Spitzen. GBR 3 aus CinePaint mit Formatkennung 18 wird beim Einlesen in 8-Bit-Deckkraft umgerechnet. GIH-Dateien werden in der gespeicherten Reihenfolge gelesen. Die App schreibt GBR in Version 2 mit maximal 10.000 Pixeln pro Seite und bis zu 255 UTF-8-Bytes für den Pinselnamen. Fehlt ein Spitzenabstand, verwendet sie 25 Prozent. [GBR-Spezifikation](https://developer.gimp.org/core/standards/gbr/) · [GIH-Spezifikation](https://developer.gimp.org/core/standards/gih/)

Rein parametrische Photoshop-Pinsel enthalten keine extrahierbare Bildmaske. Die App zeigt Importhinweise bei erkannten parametrischen Vorgaben, unlesbaren Einträgen und Größenüberschreitungen. Die Obergrenzen beim Einlesen liegen bei 16.384 Pixeln pro Achse, 64 MiPixel pro Spitze und 512 MiB dekodierter Bilddaten pro Sammlung.

## Aus dem Quellcode bauen

Im Projektordner mit Windows PowerShell ausführen. Das Skript verwendet den C#-Compiler des installierten .NET Frameworks und schreibt die EXE nach `dist`.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Die Importtests erzeugen ihre Testdaten lokal. Der Oberflächentest lädt die gebaute EXE und prüft Galerie, Suche und Vorschau sowie die tatsächlich exportierten Dateien für Markierungen, Treffer und die gesamte Sammlung. Der zusätzliche WebP-Test verwendet FFmpeg als unabhängigen Decoder und vergleicht die Pixelwerte.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Abr.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Gimp.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-ImageExport.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Workbench.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-WebP.ps1
```

Zur Vorbereitung eines möglichen Procreate-Imports wurden zwei Einzelpinsel und ein Set untersucht. [Ergebnisse der Formatprüfung](docs/procreate-formatpruefung.md)
