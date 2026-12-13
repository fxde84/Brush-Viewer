# Krita-Import und Pixelvergleich

[English](krita-format-check.md) · **Deutsch** · [Anleitung](../README.de.md)

**12. Dezember 2026 · Schritt 3.2** – Der lokale Windows-Test ergab 261 Vorgaben mit Vorschau und 370 PNG-Exporte in Originalgröße. Alle Maße und dekodierten Pixel stimmten mit der unabhängigen Auswertung überein. Zusätzlich wurden zehn Vorschauen mit Krita 5.3.5 verglichen.

## Geprüfte Dateien

Die Zahlen zählen Bilder pro Verwendung. Mehrere GIH-Bilder derselben Vorgabe erscheinen einzeln. Eine gemeinsam verwendete Spitze zählt bei jeder Vorgabe.

| Datei im [Krita-Quellbaum](https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/) | Vorgaben | Spitzen | Maskenspitzen | Texturen |
| --- | ---: | ---: | ---: | ---: |
| [1] `Krita_3_Default_Resources.bundle` | 131 | 120 | 0 | 8 |
| [1] `Krita_4_Default_Resources.bundle` | 117 | 192 | 2 | 21 |
| [1] `RGBA_brushes.bundle` | 6 | 14 | 1 | 4 |
| [2] `b)_Basic-5_Size_default.kpp` | 1 | 0 | 0 | 0 |
| [2] `j)_WaterC_Basic_Lines-Dry.kpp` | 1 | 0 | 0 | 1 |
| [2] `j)_WaterC_Basic_Lines-Wet-Pattern.kpp` | 1 | 0 | 0 | 1 |
| [3] `test-embedded-resources-2.2.kpp` | 1 | 0 | 0 | 1 |
| [3] `test-embedded-resources-5.0.kpp` | 1 | 1 | 0 | 1 |
| [3] `test-embedded-resources-bad-md5.kpp` | 1 | 1 | 0 | 1 |
| [4] `preset-stripes-vert-v2.kpp` | 1 | 0 | 0 | 1 |
| **Gesamt** | **261** | **328** | **3** | **39** |

[1]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/krita/data/bundles
[2]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/krita/data/paintoppresets
[3]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/libs/image/tests/data
[4]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/libs/image/tests/data/conflicting-patterns

## Befunde und Grenzen

- Die KPP-Vorschau bleibt auf der Karte. Bei Basic-5 berechnet Krita die Spitze. Die beiden WaterC-Vorgaben enthalten eine Textur und verweisen auf externe Spitzen. FX öffnet keine externen Pfade.
- Im Krita-3-Bundle fehlt `Special_dyna_dots.kpp` im Manifest. FX zeigt die vorhandene Vorgabe mit einem Hinweis an. Im Krita-4-Bundle enthält `fairy-dust.gih` nur eines der vier angekündigten Bilder. FX liest das vollständige Bild mit 128 × 128 Pixeln und meldet die Abweichung. Für die SVG-Spitze von Stamp Leaves steht kein Rasteroriginal zur Verfügung.
- Von neun aktiven Maskenpinseln der Bundles haben drei gespeicherte Rasterspitzen und vier berechnete Spitzen. Beim RGBA-Bundle fehlen `rake_sparse.png` und `rock_pitted.gih`.
- Die 2.2-Datei enthält eine doppelt Base64-kodierte Textur. Bei der Datei mit fehlerhaftem MD5-Feld überspringt FX den veralteten CDATA-Wert von `PatternMD5`. Die Prüfungen der Ressourcen und des Manifests bleiben aktiv.
- Der Test vergleicht 8-Bit-Farbwerte einschließlich Transparenz. PNG-Originale mit mehr als acht Bit pro Kanal bleiben vom Export ausgeschlossen. FX übernimmt keine ICC-Profile. Programme mit Farbmanagement können das Ergebnis daher anders darstellen.

## Vergleich mit Krita 5.3.5 unter Windows

Für den Vergleich wurden die drei Einzelvorgaben Basic-5 Size, WaterC Basic Lines-Dry und WaterC Basic Lines-Wet-Pattern sowie das Krita-4- und das RGBA-Bundle aus der portablen Version verwendet. Der SHA-256-Wert jeder dieser fünf Dateien stimmte mit dem der oben genannten Testdatei überein.

Kritas `kritarunner` (Build `1706bc8`) lieferte über `Krita.instance().resources("preset")` die Namen und über `image()` die Vorschaubilder. Bei den drei Einzelvorgaben, Stamp Sparkles und allen sechs RGBA-Vorgaben stimmten die Maße von 200 × 200 Pixeln und die SHA-256-Werte der dekodierten BGRA-Pixel mit FX überein. Krita ersetzt in diesen Anzeigenamen die gespeicherten Unterstriche durch Leerzeichen. FX zeigt den gespeicherten Namen.

Kritas Ressourcenliste enthält `fairy-dust.gih` mit einer Vorschau von 128 × 128 Pixeln sowie `rake_sparse.png` und `rock_pitted.gih`. Die letzten beiden Dateien stehen Krita außerhalb des RGBA-Bundles zur Verfügung. Beim Öffnen des Bundles allein meldet FX deshalb die externen Maskenspitzen bei Rake und Impasto. Der Vergleich prüft Ressourcen und Vorschauen. Eine Zeichenprobe oder übereinstimmendes Malverhalten ist damit nicht belegt.

## Zuordnung der Ressourcen

FX liest den Namen aus `Preset/@name` mit dem Dateinamen als Ersatz, die Engine aus `paintopid` und die Vorschau aus dem KPP-Bild. Quelle und interner KPP-Pfad unterscheiden Bundle-Vorgaben. Bei einzelnen KPP-Dateien dient der SHA-256-Dateiwert zur Wiedererkennung. Die Spitze allein reicht dafür nicht aus.

`brush_definition`, aktive `Texture/Pattern/`-Felder und `MaskingBrush/Preset/` bei aktivierter Maske bestimmen die Rollen. FX berücksichtigt eingebettete Bilder und im Manifest deklarierte Ressourcen im passenden Ordner. Je nach Datei liefern Prüfsumme, Pfad oder eindeutiger Dateiname die Zuordnung. Mehrdeutige Treffer bleiben offen. Bei fehlenden oder beschädigten KPP-Einträgen im Manifest bleibt der Name aus dem Pfad erhalten. Einstellungen wie Druckkurven und Mischverhalten werden nicht in die FX-Strichvorschau übertragen. [Die Übertragung nach Krita](krita-export.de.md) ist separat geprüft.

## Prüfung wiederholen

Lege die zehn Dateien aus den verlinkten Ordnern des angegebenen Commits direkt in `dist/krita` ab. Die Originale sind nicht im Repository enthalten.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Krita.ps1 -SampleFolder .\dist\krita
```

Ohne `-SampleFolder` nutzt der Test nur die mitgelieferten Beispiele aus [make-krita-fixtures.py](../tests/make-krita-fixtures.py). Sie prüfen unter anderem beschädigte Dateien, mehrdeutige Pfade, eine als PNG getarnte KPP-Vorschau und zwei Vorgaben mit derselben Spitze und getrennten Favoriten und Schlagwörtern.

Die unabhängige Referenz wurde mit Python, Pillow und den Rohdaten aus GBR, GIH und GPAT ermittelt. Pro Bild umfasst SHA-256 Breite und Höhe als je vier Bytes in Little-Endian-Reihenfolge und anschließend die BGRA-Bytes ohne Vormultiplikation. Ein zweiter SHA-256-Wert fasst die binären Bildprüfsummen pro Quelldatei zusammen. Es gilt die Reihenfolge im Manifest, danach folgen weitere KPP-Dateien in Archivreihenfolge. Pro Vorgabe kommen zuerst Spitzen und Textur, danach die Bilder der aktiven Maske. [Test-Krita.ps1](../tests/Test-Krita.ps1) dekodiert die exportierten PNGs und vergleicht die Ergebnisse mit diesen Referenzen.

Weitere Informationen im Krita-Handbuch zu [Pinselvorgaben](https://docs.krita.org/en/reference_manual/resource_management/paintoppresets.html) und [Ressourcen](https://docs.krita.org/en/reference_manual/resource_management.html).
