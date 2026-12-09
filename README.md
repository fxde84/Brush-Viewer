# FX Brush Viewer

Öffne Photoshop- und GIMP-Pinseldateien unter Windows, prüfe ihre Spitzen und exportiere sie in der gewünschten Größe. Aus mehreren Sammlungen kannst du dir ein eigenes Brush Pack zusammenstellen.

## Download

**[FX Brush Viewer für Windows herunterladen](https://github.com/fxde84/Brush-Viewer/releases/latest/download/FX-Brush-Viewer.exe)** · [Alle Releases](https://github.com/fxde84/Brush-Viewer/releases)

Die portable EXE läuft lokal unter Windows 10 und 11 mit .NET Framework 4.8. Lade sie herunter und starte sie per Doppelklick.

## Atelier-Oberfläche

Beide Ansichten zeigen die Galerie mit einer geöffneten ABR-Datei.

### Hell

![FX Brush Viewer im hellen Atelier mit Pinselgalerie, Detailvorschau und Exportbereich](docs/screenshots/atelier-hell.png)

### Dunkel

![FX Brush Viewer im dunklen Atelier mit Pinselgalerie, Detailvorschau und Exportbereich](docs/screenshots/atelier-dunkel.png)

## Pinsel öffnen und exportieren

![Startansicht von FX Brush Viewer mit einer Dropzone für ABR-, GBR- und GIH-Dateien](docs/screenshots/dropzone.png)

1. Ziehe eine oder mehrere `.abr`-, `.gbr`-, `.gih`- oder `.png`-Dateien ins Fenster oder markiere sie im Dialog **Pinsel öffnen** mit Strg oder Umschalt. Jeder weitere Import ergänzt die Bibliothek. Mit **Alle Quellen** lässt sich eine einzelne Datei in der gemeinsamen Galerie anzeigen.
2. Wähle eine Spitze in der Galerie. **Strich** zeigt eine Vorschau aus wiederholten Abdrücken. Per Doppelklick auf eine Kachel öffnest du die Detailansicht mit Zoom.
3. Wähle im Bereich **Export** den Umfang und das Dateiformat. Du kannst die aktuelle Spitze, markierte Spitzen, Suchtreffer oder die gesamte Sammlung speichern.
4. Wähle unter **Auflösung** eine Vorgabe oder gib die gewünschte Länge der längsten Kante in Pixeln ein. Die App berechnet die andere Seite proportional und berücksichtigt die Transparenz an den Kanten. Für die Originalgröße bleibt das Feld leer.

Beim PNG-Import kannst du Farbe und Transparenz behalten, die Transparenz als Deckkraftmaske verwenden oder eine Helligkeitsmaske aus den dunklen Bildbereichen erstellen. Die Vorschau zeigt die gewählte Variante. Leere Ränder lassen sich zuschneiden.

Die Galerie lässt sich nach Namen oder Bildgröße sortieren. Markierungen bleiben beim Suchen, Filtern und Sortieren erhalten. **Bibliothek leeren** führt zurück zur Dropzone und behält die Spitzen in **Eigenes Pack**. Oben wechselst du zwischen hellem und dunklem Atelier sowie über **DE / EN** zwischen Deutsch und Englisch. Die App merkt sich beide Einstellungen.

| Einzel- und Stapelexport | Ausgabe |
| --- | --- |
| PNG und TIFF | Bild mit Transparenz |
| WebP | Verlustfreies Bild mit Transparenz |
| JPEG und BMP | Bild auf weißem Grund |
| GBR | GIMP-Pinselspitze mit Name und Spitzenabstand, als Deckkraftmaske oder in Farbe mit Alpha |

## Eigenes Brush Pack zusammenstellen

Über **Zum Pack hinzufügen** sammelst du die aktuelle Spitze. Mit **Markierte zum Pack** übernimmst du mehrere auf einmal. Öffne weitere Dateien und ergänze deine Auswahl. Im Fenster **Eigenes Pack** kannst du Spitzen umbenennen, verschieben und entfernen.

- **Projekt speichern** legt eine bearbeitbare `.fxbrushpack`-Datei mit den eingebetteten Spitzen in ihrer jeweiligen Größe, ihrer Reihenfolge und den Exportvorgaben an. Über **Projekt öffnen** kannst du sie auch ohne die Quelldateien weiterbearbeiten.
- **Vorschaubogen exportieren** erstellt eine nummerierte PNG-Übersicht mit Namen und Originalgrößen. Für mehr als 60 Spitzen enthält ein ZIP mehrere PNG-Seiten.
- **Pack exportieren** erzeugt die Dateien für andere Programme. Dafür kannst du Format und Auflösung wählen.

![Fenster Eigenes Brush Pack im dunklen Atelier mit drei Pinselspitzen aus zwei Dateien](docs/screenshots/eigenes-pack.png)

| Pack-Format | Ausgabe |
| --- | --- |
| ZIP | Einzeldateien als PNG, WebP, TIFF, JPEG, BMP oder GBR |
| ABR v2 | Legacy-Pinseldatei für Rastermasken mit Spitzenabstand |
| GIH | GIMP-Pinselgruppe für Masken und Farbspitzen, die beim Zeichnen nacheinander verwendet werden |

## Tastenkürzel

| Kürzel | Aktion |
| --- | --- |
| **Strg+O** | Pinseldatei öffnen |
| **Strg+F** | Pinsel suchen |
| **Strg+S** | Aktuell angezeigte Spitze speichern |
| **Strg+Klick** | Markierung einer Kachel umschalten |
| **Strg+A** in der Galerie | Alle sichtbaren Spitzen markieren |

<details>
<summary>Formatdetails und Größenlimits</summary>

- **ABR-Import.** Liest eingebettete Rasterspitzen aus ABR 1 und 2 sowie ABR 6, 7, 9 und 10 mit den Unterversionen 1 und 2. Unterstützt werden rohe und PackBits-komprimierte Masken mit 1, 8 oder 16 Bit. Für den Bildexport werden 16-Bit-Masken in 8-Bit-Deckkraft umgerechnet. Gemeinsam genutzte Masken erscheinen einmal in der Galerie. Bei rein parametrischen Pinseln und übersprungenen Einträgen zeigt die App Importhinweise.
- **GBR und GIH.** GBR 1 und 2 unterstützen Masken und RGBA-Spitzen. GBR 3 aus CinePaint wird mit Formatkennung 18 in 8-Bit-Deckkraft umgerechnet. GIH-Spitzen werden in der gespeicherten Reihenfolge angezeigt. Beim Einzelexport aus einer GIH bleibt die Position im Dateinamen erkennbar, etwa `002 - Blatt.webp`. Die App schreibt GBR 2 mit bis zu 255 UTF-8-Bytes für den Pinselnamen. Fehlt der Spitzenabstand, verwendet sie 25 Prozent. [GBR-Spezifikation](https://developer.gimp.org/core/standards/gbr/) · [GIH-Spezifikation](https://developer.gimp.org/core/standards/gih/)
- **Auflösung.** Es gelten bis zu 16.384 Pixel pro Kante und 64 MiPixel pro Spitze. Für GBR und GIH sind es höchstens 10.000 Pixel pro Kante. Beim Vergrößern werden Zwischenpixel aus den vorhandenen Daten berechnet. Beim Import gelten bis zu 512 MiB dekodierte Bilddaten pro Sammlung.
- **Dateinamen.** Bereits belegte Dateinamen erhalten beim Stapelexport einen nummerierten Zusatz. ZIP-Packs nummerieren die Einträge in der Reihenfolge des Packs.

</details>

## Aus dem Quellcode bauen

Führe den Build im Projektordner mit Windows PowerShell aus. Er verwendet den C#-Compiler des installierten .NET Frameworks und schreibt `dist/FX Brush Viewer.exe`.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Die Tests decken Import, Bildexport, Skalierung, Dropzone und Pack-Export ab. Der WebP-Test verwendet FFmpeg als unabhängigen Decoder.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Abr.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Gimp.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-ImageExport.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Workbench.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-BrushPack.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-WebP.ps1
```

Zur Vorbereitung eines möglichen Procreate-Imports wurden zwei Einzelpinsel und ein Set untersucht. [Ergebnisse der Formatprüfung](docs/procreate-formatpruefung.md)

## Lizenz

FX Brush Viewer steht unter der MIT-Lizenz. [Lizenztext](LICENSE)
