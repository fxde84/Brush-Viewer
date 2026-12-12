# Clip Studio Paint – Formatprüfung für 3.1

[English](sut-format-check.md) · **Deutsch** · [Handbuch](../README.de.md) · [Roadmap](roadmap.de.md)

## Lokale Windows-Prüfung

123 einzelne SUT-Dateien aus der [Sammlung von Shooting Stars](https://shooting-stars.org/cspbrush) ergaben 123 Pinselkarten mit Materialvorschau und 204 exportierbare Originalbilder. 24 Pinsel enthielten mehrere Spitzen, maximal sieben. Bei allen 204 PNGs stimmten Breite, Höhe und dekodierte Pixel in der Reihenfolge der aktiven Vorgabe mit der unabhängigen Auswertung überein.

| Pinsel | Maße der exportierten Spitzen in Pixeln |
| --- | --- |
| Droplets | 356 × 443, 566 × 523, 830 × 441, 444 × 206 |
| Small Ribbon Repeat 4 | 295 × 166 |
| Small Splatter | 286 × 354, 391 × 384, 412 × 396 |
| Spatter Spray | 1518 × 553 |

Bei Spatter Spray misst das Material-Miniaturbild 300 × 109 Pixel, die separate Leinwandvorschau 1000 × 365 Pixel. FX verwendet für den Export ausschließlich die gespeicherten Rasterkacheln der Materialebene.

## Erkenntnisse für 3.2a

| Bereich | Befund |
| --- | --- |
| Quelle und Vorgabe | Ein `Node` pro Datei. `NodeName` liefert den Namen, ersatzweise dient der Dateiname. Für die Bibliothek verwendet FX `NodeUuid` innerhalb der Quelle, ersatzweise den SHA-256 der Datei. `NodeVariantID` verweist auf die aktive `VariantID`. Die zurücksetzbare Ausgangsvorgabe `NodeInitVariantID` kann andere Materialien nennen. |
| Vorschau | Die Sammlung lieferte `thumbnail/thumbnail.png` im Materialarchiv. FX kennzeichnet diese Ansicht als Materialvorschau. Ein lesbares PNG in `NodeCustomIcon` hat Vorrang und wird als Werkzeugsymbol bezeichnet. Eine separate Strichvorschau war in den Beispielen nicht nachweisbar. |
| Spitzen | Die aktiven Einträge in `BrushPatternImageArray` liefern Reihenfolge, Namen und Pfade. FX ordnet sie über `MaterialFile.OriginalPath` zu. Ein fehlender oder mehrdeutiger Treffer bleibt sichtbar. FX öffnet keine externen Materialpfade. |
| Bilddaten | `FileData` enthält ein TAR-Archiv. Geprüft wurde eine eindeutige belegte Rasterebene in einer C2F-Datei mit 1024-Byte-Seiten, 256 × 256 Pixel großen Kacheln sowie 8-Bit-Grauwert und Alpha. Die Materialmaße können von den Leinwandmaßen abweichen. Andere Ebenen- und Farblayouts bleiben ohne Export. |
| Texturen | `TextureImage` war in allen 123 aktiven Vorgaben leer. Ein separater Verweis, die Zuordnung und der Export einer eingebetteten Textur wurden mit synthetischen Testdaten geprüft. Die Abnahme mit einer echten Textur ist offen. |
| Einstellungen | `BrushSize`, `BrushInterval`, `BrushUsePatternImage` und `BrushPatternOrderType` sind als Rohwerte lesbar. Bei Small Splatter betragen Größe und Intervall 250 und 165,5. `BrushSizeEffector` enthält Binärdaten unterschiedlicher Länge. Druckverlauf, Einheiten und Malverhalten sind nicht verifiziert. Der Strichvergleich verwendet die FX-Vorschauwerte. |

## Nachweis wiederholen

Der normale Lauf von `tests/Test-Sut.ps1` nutzt zwei künstliche, komprimierte SQLite-Dateien. Der Generator `tests/make-sut-fixtures.py` benötigt zum Neuerstellen Python ab 3.11 mit SQLite-Serialisierung. Die Windows-Tests selbst benötigen kein Python. Sie prüfen auch falsche Materialreihenfolge, zurückgesetzte Einstellungen, fehlende Verweise, eine abgeschnittene Ebene, eine beschädigte Datenbank und einen Pinsel ohne Spitze.

Für den optionalen Vergleich die [Originalsammlung](https://shooting-stars.org/csp/_all_CSP.zip) unter Beachtung der [Nutzungsbedingungen](https://shooting-stars.org/terms) lokal als `dist/examples.zip` bereithalten. Nach dem Build ausführen.

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Sut.ps1 -SampleArchive .\dist\examples.zip
```

Die Referenz entstand mit einer separaten Python-Auswertung über SQLite, TAR, zlib und Pillow. Sie folgt den aktiven Pfaden, setzt die Kacheln zusammen und begrenzt das Ergebnis auf die gespeicherten Ebenenmaße. Pro Bild gehen Breite und Höhe als zwei 32-Bit-Werte in Little-Endian sowie die unmultiplizierten Pixel in SHA-256 ein. Bei diesen Graubildern sind RGBA und BGRA identisch. Der Test vergleicht den SHA-256 der verketteten Bildprüfsummen in Archiv- und Vorgabenreihenfolge. Er prüft zuvor auch die Archivversion. Originalpinsel bleiben außerhalb des Repositorys.

Die Windows-Prüfung deckt die vorliegenden Dateien ab. Neuere SUT-Varianten, farbige Materialien und eine Gegenprüfung in Clip Studio Paint bleiben offen. Native SUT-Ausgabe und Übertragung der Pinseleinstellungen gehören zu einem späteren Schritt.
