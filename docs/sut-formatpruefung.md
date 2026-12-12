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

## Vergleich mit Clip Studio Paint EX 5.2.1

Unter Windows wurden [SAH_BrushSmear.sut](https://github.com/MCMaricopaAZ/Brushes/blob/3d206ece05e1efc12a048f9759f1abca1841abb5/SAH_BrushSmear.sut) und [sample.sut](https://github.com/tohsakarat/Brush-Converter/blob/bbf495805566adb938df33e2033d7ed060974689/sample.sut) in eine eigene Gruppe importiert. Die Tool-Details bestätigten die beiden Spitzen- und Texturpaare bei Sample sowie die separate Textur bei Smear. Der Farbpinsel **Perlenkette** wurde in Clip Studio Paint als SUT exportiert. Alle drei Pinsel zeichneten auf einer neuen Leinwand.

| Datei | In FX geprüfte Originale in Pixeln |
| --- | --- |
| Smear.sut | Spitze `flat-vertical 03` 268 × 660 und Textur `Marble` 1000 × 1000 |
| Sample.sut | Spitze `*Soft*` 628 × 628 und Textur `Fine textured02` 500 × 500. Zweiter Pinsel mit `*Soft* A` 584 × 571 und `Drawing paper` 1000 × 1000 |
| Perlenkette.sut | Drei farbige Spitzen mit Transparenz, 1617 × 852, 1021 × 852 und 892 × 852 |

Alle neun PNGs stimmten in Breite, Höhe und allen vier Farb- und Alphakanälen mit den separat dekodierten Materialien überein. Für Sample und Perlenkette waren die eingebetteten Ebenen zudem bytegleich mit den über die aktiven Verweise identifizierten installierten Materialien. Insgesamt wurden damit **126 SUT-Dateien und 213 PNGs** geprüft. Die Pixelprüfung betrifft die Originalbilder. Die Zeichenprobe belegt die Verwendbarkeit in Clip Studio Paint. Ein identisches Malverhalten in FX wurde nicht geprüft.

In der deutschen Oberfläche verwendete Clip Studio Paint beim Import die Dateinamen Smear und Sample. FX zeigt die gespeicherten Namen `SAH_BrushSmear` und `测试 2` sowie die Quelldatei.

## Erkenntnisse für 3.2a

| Bereich | Befund |
| --- | --- |
| Quelle und Vorgabe | Ein `Node` pro Datei. `NodeName` liefert den Namen, ersatzweise dient der Dateiname. Für die Bibliothek verwendet FX `NodeUuid` innerhalb der Quelle, ersatzweise den SHA-256 der Datei. `NodeVariantID` verweist auf die aktive `VariantID`. Die zurücksetzbare Ausgangsvorgabe `NodeInitVariantID` kann andere Materialien nennen. |
| Vorschau | Die Sammlung lieferte `thumbnail/thumbnail.png` im Materialarchiv. FX kennzeichnet diese Ansicht als Materialvorschau. Ein lesbares PNG in `NodeCustomIcon` hat Vorrang und wird als Werkzeugsymbol bezeichnet. Eine separate Strichvorschau war in den Beispielen nicht nachweisbar. |
| Spitzen | Die aktiven Einträge in `BrushPatternImageArray` liefern Reihenfolge, Namen und Pfade. FX ordnet sie über `MaterialFile.OriginalPath` zu. Ein fehlender oder mehrdeutiger Treffer bleibt sichtbar. FX öffnet keine externen Materialpfade. |
| Bilddaten | `FileData` enthält ein TAR-Archiv. Geprüft wurde eine eindeutige belegte Rasterebene in einer C2F-Datei mit 1024-Byte-Seiten, 256 × 256 Pixel großen Kacheln und 8-Bit-Kanälen. Die Kacheln enthalten eine Alphamaske, optional mit Grauwert oder BGRX-Farbdaten. FX übernimmt die Deckkraft aus der separaten Alphamaske. Die Materialmaße können von den Leinwandmaßen abweichen. Andere Ebenen- und Farblayouts bleiben ohne Export. |
| Texturen | `TextureImage` war in den ersten 123 Vorgaben leer. Smear und Sample liefern separate Texturen. Bei aktivem `UseDualBrush` gehören `DualPatternImageArray` und `DualTextureImage` zum zweiten Pinsel. |
| Fehlende Pfade | In Sample fehlen in allen Materialzeilen `OriginalPath`, `CatalogPath` und `MaterialUuid`. Für solche Dateien prüft FX die aktiven `.:Install:`-Verweise gegen den Typ in `icedata/layerData.xml` und den Ebenennamen im Archiv (`material.layer` oder `material_0.layer`). Nur bei vollständiger, beidseitig eindeutiger Zuordnung zeigt FX die Bilder mit entsprechendem Hinweis an. Die Zeilenreihenfolge spielt keine Rolle. |
| Einstellungen | `BrushSize`, `BrushInterval`, `BrushUsePatternImage` und `BrushPatternOrderType` sind als Rohwerte lesbar. Bei Small Splatter betragen Größe und Intervall 250 und 165,5. `BrushSizeEffector` enthält Binärdaten unterschiedlicher Länge. Druckverlauf, Einheiten und Malverhalten sind nicht verifiziert. Der Strichvergleich verwendet die FX-Vorschauwerte. |

## Nachweis wiederholen

Der normale Lauf von `tests/Test-Sut.ps1` nutzt fünf künstliche, komprimierte SQLite-Dateien. Der Generator `tests/make-sut-fixtures.py` benötigt zum Neuerstellen Python ab 3.11 mit SQLite-Serialisierung. Die Windows-Tests selbst benötigen kein Python. Sie prüfen auch falsche Materialreihenfolge, zurückgesetzte Einstellungen, fehlende Verweise, eine abgeschnittene Ebene, eine beschädigte Datenbank und einen Pinsel ohne Spitze.

Für den optionalen Vergleich die [Originalsammlung](https://shooting-stars.org/csp/_all_CSP.zip) unter Beachtung der [Nutzungsbedingungen](https://shooting-stars.org/terms) lokal als `dist/examples.zip` bereithalten. Nach dem Build ausführen.

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Sut.ps1 -SampleArchive .\dist\examples.zip
```

Die Referenz entstand mit einer separaten Python-Auswertung über SQLite, TAR, zlib und Pillow. Sie folgt den aktiven Pfaden, setzt die Kacheln zusammen und begrenzt das Ergebnis auf die gespeicherten Ebenenmaße. Pro Bild gehen Breite und Höhe als zwei 32-Bit-Werte in Little-Endian sowie die unmultiplizierten Pixel in SHA-256 ein. Bei diesen Graubildern sind RGBA und BGRA identisch. Der Test vergleicht den SHA-256 der verketteten Bildprüfsummen in Archiv- und Vorgabenreihenfolge. Er prüft zuvor auch die Archivversion. Originalpinsel bleiben außerhalb des Repositorys.

Für die neun weiteren Bilder die drei oben genannten SUT-Dateien unter den angegebenen Dateinamen lokal ablegen. Perlenkette lässt sich in der deutschen Version unter **Dekoration → Kleidung → Perlenkette** mit **Tool(s) exportieren** speichern. Ergänze den Befehl um `-MaterialFolder .\dist\SUT-Pruefung-3-1` oder gib deinen eigenen Ordner an. Der Test prüft die drei Karten, die Suche und die SHA-256-Werte je Datei in BGRA-Reihenfolge einschließlich der Farben unter transparenten Pixeln.

Die Prüfung gilt für die beschriebenen Varianten. Native SUT-Ausgabe und Übertragung der Pinseleinstellungen gehören zu einem späteren Schritt.
