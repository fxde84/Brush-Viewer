# Procreate – Ergebnis der Formatprüfung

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

Für eine erste Importfunktion bieten sich die eingebetteten Formen und Körnungen an. Bei einer Bibliotheksreferenz könnte der Viewer den Ressourcennamen und die vorhandene Vorschau anzeigen. Der Test deckt die genannten Dateien ab.
