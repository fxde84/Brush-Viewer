# Procreate – Ergebnis der Formatprüfung

[English](procreate-format-check.md) · **Deutsch**

Für einen möglichen Import wurden zwei einzelne Pinsel und ein Set mit sechs Pinseln untersucht. Pinselform und Körnung ließen sich separat und pixelgenau auslesen, wenn die jeweilige Datei im Archiv eingebettet war.

| Testdatei | Pinselform | Körnung |
| --- | --- | --- |
| `Monopixel.brush` | 1 × 1 Pixel | Verweis auf `Brush-Preset-Blank.png` |
| `Canvas.brush` | Verweis auf `Brush-Preset-Hard.png` | Verweis auf `Brush-Preset-Canvas.jpg` |
| `cats-basics.brushset` | Sechs Hauptformen mit je 2048 × 2048 Pixeln und eine zusätzliche Form mit 1002 × 1002 Pixeln für einen Doppelpinsel | Drei Bilder (zweimal 2048 × 2048, einmal 500 × 500 Pixel). Die übrigen Hauptpinsel verweisen auf eine integrierte Standardkörnung. |

Die Testdateien stammen von [vtf6259](https://github.com/vtf6259/procreate-brushes/blob/a5a61b582274949960361d5c36493fa3b8c1a48d/Monopixel.brush), [aptcraft](https://github.com/aptcraft/FreeProcreateBrushes/blob/c20575efe02643d05b41da8caa58381159a8740e/texture/Canvas.brush) und aus [Catherine’s Basic Procreate Brushes](https://coborski.itch.io/catherines-basic-procreate-brushes).

## So wurde geprüft

1. Das ZIP-Verzeichnis jeder Datei lesen. Bei den Einzelpinseln liegen die Ressourcen an der Archivwurzel. Im getesteten Set bestimmt das Feld `brushes` aus `brushset.plist` die Reihenfolge der sechs Pinselordner.
2. Pro Pinsel `Shape.png`, `Grain.png` und die Referenzen `bundledShapePath` und `bundledGrainPath` im Wurzelobjekt von `Brush.archive` prüfen. Beim Doppelpinsel enthält `Sub01/Shape.png` die zweite Form.
3. Die acht eingebetteten Formen und drei Körnungen mit Pillow und dem Windows-WPF-Bilddecoder öffnen und die Prüfsummen der dekodierten Pixel vergleichen. Alle elf Vergleiche stimmten überein. Die separat gespeicherten Bilder unter `QuickLook/Thumbnail.png` zeigen die Vorschauen der Pinsel.

## Prüfung mit FX Brush Viewer 0.5.0-dev

Der Viewer öffnete alle drei Dateien. Der anschließende PNG-Export in Originalgröße ergab bei allen acht Formen und drei Körnungen dieselben dekodierten RGBA-Pixel wie bei den eingebetteten Bildern. Bei `Canvas.brush` blieben die Bibliotheksbilder als Verweise mit Ressourcennamen und QuickLook-Vorschau in den Importhinweisen sichtbar.

PhotoCraft 0.24.4 öffnete den OpenRaster-Export dieser elf Ressourcen mit elf benannten Pixelebenen auf einer Arbeitsfläche von 2048 × 2048 Pixeln. Über die PhotoCraft-CLI wurde die oberste Ebene um fünf Pixel nach rechts und sieben nach unten verschoben. Nach dem Speichern und erneuten Öffnen der Arbeitsdatei stimmten Namen, Reihenfolge und die Positionen aller zehn weiteren Ebenen mit dem Import überein.

## Abnahme des nativen Set-Exports

Der Windows-Test stellt das Set **FX Atelier** aus drei Quellen zusammen und öffnet es erneut in FX. Die Reihenfolge ist **Graphite ink** (Doppelpinsel aus Cat’s Basics), **Canvas** (Form und Körnung aus der Procreate-Bibliothek), **Monopixel** (eingebettete Form). Setname, Pinselnamen, Reihenfolge, Vorschaubilder und Ressourcen wurden geprüft. Für alle 24 kopierten Dateien stimmte der SHA-256-Wert mit dem jeweiligen Original überein. Dazu gehören die Einstellungen und Ressourcen beider Spitzen sowie die mitgelieferten Reset-Daten.

Die automatisierten Tests decken zusätzlich gleichnamige Pinsel mit derselben Ordnerkennung aus verschiedenen Sets, geänderte Quellen und beschädigte Archiveinträge ab. Der Oberflächentest prüft das Öffnen mehrerer Dateien, die Suche, die Exportreihenfolge und den Wechsel in die Spitzengalerie.

**iPad-Abnahme offen.** Importiere `FX Atelier.brushset` in Procreate über die Pinselbibliothek und **Importieren**. Prüfe Setname und Reihenfolge wie oben und zeichne mit jedem der drei Pinsel. Vergleiche den Strich des Doppelpinsels mit dem Original. [Procreate-Handbuch zum Import](https://help.procreate.com/procreate/handbook/5.4/brushes/brushes-share)
