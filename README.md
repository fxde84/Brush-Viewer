# FX Brush Viewer

Windows-App zum Öffnen von Photoshop-Pinselsammlungen (`.abr`), GIMP-Pinseln (`.gbr`) und GIMP-Pinseln mit mehreren Spitzen (`.gih`). Die portable EXE läuft lokal unter Windows 10 und 11 mit .NET Framework 4.8. Alle Exportformate sind in der EXE enthalten.

## Start und Bedienung

1. [FX Brush Viewer.exe](dist/FX%20Brush%20Viewer.exe) auf GitHub über **Download raw file** herunterladen und unter Windows per Doppelklick starten.
2. Eine `.abr`-, `.gbr`- oder `.gih`-Datei auf der Dropzone ablegen oder über **Datei auswählen** öffnen. Bei geöffneter Sammlung kann eine weitere Datei ins Fenster gezogen werden.
3. Eine Spitze in der Galerie auswählen. Ein Doppelklick öffnet die zoombare Detailansicht. Die Suche filtert nach Namen, die Sortierung bietet Dateireihenfolge, Namen und Bildgröße.
4. Unter **Export** Umfang und Dateiformat wählen. Verfügbar sind die aktuelle Spitze, markierte Spitzen, Suchtreffer bei aktiver Suche und die gesamte Sammlung. Der Exportumfang folgt zunächst der aktuellen Vorschau, aktiven Suche oder Markierung und kann gezielt gewählt werden. Bereits belegte Dateinamen erhalten beim Stapelexport einen nummerierten Zusatz.
5. Über **Dunkel** in der Titelleiste zwischen den beiden Atelier-Farbschemata wechseln. Die Einstellung wird lokal gespeichert und beim nächsten Start wiederhergestellt.

Markierungen bleiben beim Suchen und Sortieren erhalten. Die Galerie zeigt an, wie viele davon außerhalb der aktuellen Suche liegen. **Markierung aufheben** leert die Auswahl. **Strg+Klick** auf eine Kachel schaltet ihre Markierung um. **Strg+A** in der Galerie markiert alle sichtbaren Spitzen. Beim Öffnen einer anderen Datei startet die Auswahl leer.

| Exportformat | Ausgabe |
| --- | --- |
| GBR | Wiederverwendbare GIMP-Pinselspitze mit Name und Spitzenabstand, als Deckkraftmaske oder in Farbe mit Alpha |
| WebP | Verlustfreies Bild mit Transparenz, einschließlich der Farbwerte vollständig transparenter Pixel |
| PNG und TIFF | Pinselspitze mit Transparenz |
| JPEG und BMP | Pinselspitze auf weißem Grund |

Bei einer GIH-Datei erhält jede enthaltene Spitze eine eigene Kachel. Beim Speichern steht ihre Position im vorgeschlagenen Dateinamen, etwa `002 - Blatt.webp`. So lässt sich die ursprüngliche Reihenfolge auch nach dem Sortieren oder Filtern wiederherstellen. Der im GBR gespeicherte Pinselname behält seinen ursprünglichen Wortlaut.

Die Ansicht **Strich** simuliert wiederholte Abdrücke der ausgewählten Spitze. **Strg+O** öffnet eine Pinseldatei, **Strg+F** aktiviert die Suche und **Strg+S** speichert die aktuell angezeigte Spitze.

## Wunschauflösung und eigene Packs

- Unter **Auflösung** die gewünschte Länge der längsten Kante in Pixeln eingeben oder eine Vorgabe wählen. Die andere Seite wird proportional berechnet. Ein leeres Feld verwendet die Originalgröße. Die Skalierung berücksichtigt die Deckkraft der Pixel. Beim Vergrößern werden Zwischenpixel berechnet. Die Grenze liegt bei 16.384 Pixeln pro Kante und 64 MiPixeln pro Spitze. Für GBR und GIH sind es höchstens 10.000 Pixel pro Kante.
- **Zum Pack hinzufügen** übernimmt die Spitze aus der Vorschau. **Markierte zum Pack** übernimmt alle markierten Spitzen der geöffneten Datei. Beim Öffnen weiterer Dateien bleiben die gesammelten Spitzen bis zum Schließen der App im Pack. **Eigenes Pack** öffnet die Liste zum Prüfen, Entfernen und Speichern.
- Ein Pack lässt sich als ZIP mit PNG, WebP, TIFF, JPEG, BMP oder GBR speichern. Die Dateinamen beginnen mit der Position im Pack. Die Pack-Ansicht bietet eine eigene Einstellung für die Auflösung.
- Native Packs sind als Legacy-ABR v2 für Masken oder als GIMP-Pinselgruppe (GIH) verfügbar. GIH erhält auch farbige Spitzen und verwendet die Spitzen beim Zeichnen nacheinander. ABR speichert die Rastermasken und Spitzenabstände der Pinsel. [GIH-Spezifikation](https://developer.gimp.org/core/standards/gih/)

## Unterstützte Inhalte

Der Importer liest eingebettete Rasterspitzen aus ABR 1 und 2 sowie aus ABR 6, 7, 9 und 10 mit den Unterversionen 1 und 2. Er verarbeitet rohe und PackBits-komprimierte Masken mit 1, 8 oder 16 Bit. Für den Bildexport werden 16-Bit-Masken in 8-Bit-Deckkraft umgerechnet. Mehrere Photoshop-Vorgaben können dieselbe Spitze verwenden. Die Galerie zeigt jede eingebettete Maske einmal an.

GBR 1 und 2 unterstützen im Viewer Graustufenmasken und farbige RGBA-Spitzen. GBR 3 aus CinePaint mit Formatkennung 18 wird beim Einlesen in 8-Bit-Deckkraft umgerechnet. GIH-Dateien werden in der gespeicherten Reihenfolge gelesen. Die App schreibt GBR in Version 2 mit maximal 10.000 Pixeln pro Seite und bis zu 255 UTF-8-Bytes für den Pinselnamen. Fehlt ein Spitzenabstand, verwendet sie 25 Prozent. [GBR-Spezifikation](https://developer.gimp.org/core/standards/gbr/) · [GIH-Spezifikation](https://developer.gimp.org/core/standards/gih/)

Rein parametrische Photoshop-Pinsel enthalten keine extrahierbare Bildmaske. Die App zeigt Importhinweise bei erkannten parametrischen Vorgaben, unlesbaren Einträgen und Größenüberschreitungen. Die Obergrenzen beim Einlesen liegen bei 16.384 Pixeln pro Achse, 64 MiPixel pro Spitze und 512 MiB dekodierter Bilddaten pro Sammlung.

## Aus dem Quellcode bauen

Im Projektordner mit Windows PowerShell ausführen. Das Skript verwendet den C#-Compiler des installierten .NET Frameworks und schreibt die EXE nach `dist`.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Die Importtests erzeugen ihre Testdaten lokal. Der Oberflächentest lädt die gebaute EXE und prüft den Start in der Dropzone, den Import per Drag-and-drop, Galerie, Suche und Vorschau sowie die tatsächlich exportierten Dateien für Markierungen, Treffer und die gesamte Sammlung. Der zusätzliche WebP-Test verwendet FFmpeg als unabhängigen Decoder und vergleicht die Pixelwerte.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Abr.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Gimp.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-ImageExport.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Workbench.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-BrushPack.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-WebP.ps1
```

Zur Vorbereitung eines möglichen Procreate-Imports wurden zwei Einzelpinsel und ein Set untersucht. [Ergebnisse der Formatprüfung](docs/procreate-formatpruefung.md)
