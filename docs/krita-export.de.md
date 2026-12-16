# Photoshop → Krita unter Windows

[English](krita-export.en.md) · **Deutsch** · [Anleitung](../README.de.md)

## Was in Krita ankommt

Bei Rasterspitzen enthält eine einzelne KPP die eingebettete GBR-Spitze. Ein Bundle kann mehrere Vorgaben mit derselben GBR-Spitze verbinden. Ab v0.10.0 unterstützt FX zusätzlich berechnete runde oder elliptische Spitzen über Kritas `auto_brush`. Die 200 × 200 Pixel große Vorschau illustriert die Hauptspitze. Kritas Pixelpinsel berechnet die Form selbst aus den Parametern.

| Eigenschaft | Ergebnis |
| --- | --- |
| Name | Unterstriche werden zu Leerzeichen. Bei gleichem Namen erhält die nächste Vorgabe einen Zähler. Die Speicherpfade im Bundle sind unabhängig vom Anzeigenamen. |
| Hauptspitze | Breite, Höhe und 8-Bit-Deckkraft bleiben erhalten. Bei 16-Bit-Quellen verwendet FX die beim Einlesen umgerechnete Maske und kennzeichnet die Annäherung. |
| Berechnete Spitze | Rundheit bestimmt das Achsenverhältnis. Die Härte steuert den Kantenverlauf beider Achsen. Die Annäherung muss vor dem Export bestätigt werden. |
| Abstand | Ein aktiver Abstand von 1 bis 1.000 % wird durch 100 geteilt. Die automatische Abstandsberechnung bleibt aus. Bei fehlendem, deaktiviertem oder unbrauchbarem Wert verwendet FX ausgewiesene 25 %. |
| Durchmesser und Winkel | Bei Rasterspitzen bestimmt die längere Kante den Maßstab. Ohne nutzbaren Wert gelten die Originalgröße und 0°. FX wandelt Winkel in Bogenmaß um. Die visuelle Entsprechung in Photoshop ist offen. |
| Druck | Größe und Deckkraft folgen bei erkanntem Stiftdruck einer linearen Annäherung mit lesbarem Minimum. Eigene Druckkurven, Deckkraftzufall und Flussdynamik entfallen. |
| Zufall pro Abdruck | FX nähert Größen- und Winkelvariation sowie Streuung quer zur Bahn oder auf beiden Achsen an. Streuung ist auf 500 % begrenzt. Die Anzahl bleibt bei einem Abdruck pro Schritt. |
| Weitere Einstellungen | Rundheit und Härte von Rasterspitzen werden nicht separat übertragen. Unbekannte Felder bleiben als Unsicherheit ausgewiesen. |
| Gesperrte Vorgaben | Fehlende oder mehrdeutige Hauptmasken bleiben gesperrt. Berechnete Spitzen brauchen Durchmesser (1 bis 10.000 Pixel), positive Rundheit, Winkel und Härte im gültigen Bereich. |

**Übernommen** bezieht sich auf den jeweiligen lesbaren Wert. Für eingeschränkte Einträge ist eine Bestätigung erforderlich. Bei mehr als knapp 12 MiB für beide Masken und Textur zusammen (dekodierte Bilddaten) wählt FX ein Bundle. Für die Sammlung gilt ein Speicherlimit von 512 MiB. Masken zählen pro Verwendung, gemeinsam genutzte PNG-Muster im Bundle einmal pro Ressource. Ändert sich eine Quelldatei vor der Prüfung beim Speichern, muss sie neu geöffnet werden.

## 3.3a.5 · Vergleich mit v0.14.0

**Die technische Prüfung in Krita ist abgeschlossen.** Der direkte Vergleich mit Photoshop, ein vollständig von Hand bedienter Import und ein physischer Stift bleiben offen. Die Messungen belegen die Wirkung in Krita. Eine Übereinstimmung mit Photoshop lässt sich daraus nicht ableiten.

![Sieben Krita-Pinsel mit Einzelabdruck, Gerade, Kurve, Druckrampe und doppeltem Auftrag](screenshots/krita-strokes-de.png)

Die Grafik zeigt Ausschnitte der gemessenen Alphakanäle als Schwarz auf Weiß im gleichen Maßstab. Bei **FXMinSize** ändert sich die Größe, bei **FXMinOpacity** die Deckkraft. **FXMltp** und **FXDualPaper** unterscheiden sich nur durch die zusätzliche Papiertextur.

### Import und Neustart

Am 15. Dezember 2026 unter Windows entstand mit der [veröffentlichten EXE](https://github.com/fxde84/Brush-Viewer/releases/tag/v0.14.0) aus sechs Sammlungen ein Bundle mit 217 Vorgaben. Aus 81 synthetischen Fällen entstanden eine einzelne KPP und ein Bundle mit 74 Vorgaben. Die sechs gesperrten Fälle hatten eine fehlende Hauptmaske oder unbrauchbare Formwerte. FX öffnete alle drei Dateien ohne Ressourcenwarnung.

Ein automatisierter Dialogtest in Krita 5.3.5 öffnete in einem frischen Ressourcenprofil die Ressourcenverwaltung für die KPP und die Ressourcenbibliotheken für beide Bundles. Die Dateiauswahl erfolgte über Qt. Die Zahl der Testvorgaben stieg von 0 auf 1, dann auf 75 und schließlich auf 292. Nach dem Neustart ließen sich alle 292 auswählen und anhand ihres Dateinamens bestätigen.

**Starke Streuung bleibt ein Grenzfall.** 216 der 217 Sammlungspinsel erzeugten auf Anhieb Farbe. Ein Doppelpinsel erreichte erst im achten Versuch eine Alpha-Summe von 255 über die gesamte Ebene. Das entspricht insgesamt nur einem voll deckenden Pixel. Bei leeren Strichen hilft ein Export ohne zweite Spitze. Die frühere Gegenprobe im Abschnitt Doppelpinsel beschreibt die Wirkung dieser Option.

### Messungen

Jede Probe startete auf einer eigenen transparenten RGBA/U8-Ebene mit 768 × 512 px und 64 px Pinselgröße. Der Abstand von (256, 256) bis (257, 256) dient als Einzelabdruck. Die Gerade endet bei (512, 256). Die quadratische Kurve hat dieselben Endpunkte wie die Gerade und den Kontrollpunkt (384, 96). Der simulierte Druck beträgt 100 % oder steigt bei der Rampe von 10 auf 100 %. Beim doppelten Auftrag liegen zwei Geraden auf derselben Ebene. Die Alpha-Summe addiert alle Deckkraftwerte von 0 bis 255. Die Fläche zählt Pixel mit Deckkraft über null.

| Eigenschaft | Ergebnis |
| --- | --- |
| Form | Die Hauptachsen von FXTurn und FXBack lagen bei +30,03° und −30,03°. Das Verhältnis der Achsen betrug jeweils 0,494 bei einer Vorgabe von 0,50. Die Berechnung gewichtet die Pixel mit ihrer Deckkraft. |
| Größe | Bei FXMinSize sank die Fläche von 3.846 Pixeln auf der Geraden auf 3.254 bei der Druckrampe. |
| Deckkraft | FXMinOpacity belegte in beiden Fällen 3.846 Pixel. Die Alpha-Summe sank von 918.852 auf 558.490. Bei FXOff blieb sie bei 918.852. |
| Verteilung | FXSpace50 setzte auf der Geraden acht Abdrücke. Mit Zufallssteuerung ändern sich Lage, Form oder Ausrichtung. Bei FXClamp aus dual.abr blieb der Einzelabdruck im zweiten Lauf leer. |
| Struktur | FXPaper wiederholte das Streifenmuster alle 16 px. Beim zweiten Auftrag stieg die Alpha-Summe der Geraden von 1.426.350 auf 1.782.330. |
| Kombination | Mit zweiter Spitze und zusätzlicher Textur sank die Alpha-Summe auf der Kurve von 3.573.931 auf 2.735.056. |

Die 75 Kontrollpinsel durchliefen alle fünf Proben zweimal mit einem Neustart dazwischen. Bei 61 Pinseln ohne Zufallssteuerung stimmten alle 305 Alphakanäle per SHA-256 überein. Bei 14 Pinseln mit Zufallssteuerung unterschieden sich 69 von 70 Messungen. Für solche Pinsel sind Verteilungen über mehrere Striche aussagekräftiger als einzelne Prüfsummen.

### Prüfung wiederholen

1. Im Projektordner nach dem Build `powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File tests/Export-KritaChecks.ps1` ausführen. Für die veröffentlichte Version zusätzlich `-Executable` mit dem EXE-Pfad angeben. Das [Exportskript](../tests/Export-KritaChecks.ps1) legt die beiden synthetischen Dateien unter `dist/krita-checks` ab. Für einen weiteren Export mit `-Destination` einen neuen Ordner wählen.
2. In einem leeren Krita-Testprofil `fxSingle.kpp` über **Ressourcen verwalten** und `Controls.bundle` über **Ressourcenbibliotheken verwalten** importieren. Krita neu starten. Alle 75 Kontrollpinsel müssen verfügbar sein. Prüfe insbesondere die Textur von FXDualPaper aus der Einzeldatei.
3. [krita-strokes.py](../tests/krita-strokes.py) in Kritas Scripter öffnen und ausführen. Das Skript wählt die Testpinsel nacheinander aus und gibt den temporären Ordner der Datei `results.csv` aus. Die CSV enthält 375 Zeilen mit Messwerten und Prüfsummen. Nach einem weiteren Neustart wiederholen. Die 217 Sammlungspinsel sind für diesen Kontrolllauf nicht erforderlich.
4. Für die offene Stiftprobe FXMinSize und FXMinOpacity mit jeweils drei langsamen Strichen von leichtem zu kräftigem Druck prüfen. Gerät, Treiber und Druckkurve festhalten. Für den Photoshop-Vergleich dieselben Ausgangspinsel und Pfade verwenden, transparente Originalabdrücke sichern und die vier Eigenschaften Form, Deckkraft, Verteilung und Struktur getrennt beurteilen.

## Doppelpinsel · lokale Prüfung vom 15. Dezember 2026

**Zweite Spitze als Maske verwenden** gilt für die aktuelle Vorgabe. Die Vorschau zeigt weiterhin die Hauptspitze. FX schreibt beide Spitzen in die KPP oder ins Bundle. Die zweite Spitze folgt der Größe der ersten. Ihr Winkel und Abstand werden getrennt gespeichert. Berechnete Masken verwenden Rundheit und angenäherte Härte. Bei fehlender Zuordnung, ungültiger Form oder unbekanntem Modus bietet FX die Hauptspitze mit Verlusthinweis an. Eine lesbare Textur bleibt auch ohne Maske aktiv.

Kritas [Maskenpinsel](https://docs.krita.org/en/reference_manual/brushes/brush_settings/masked_brush.html) arbeitet im Modus Wash. Farbauftrag und Deckkraft können abweichen. FX begrenzt die Streuung der zweiten Spitze auf 500 % und übernimmt die Achsenwahl. Zufälliges Spiegeln wird horizontal angenähert. Für mehrere Abdrücke teilt FX den Abstand durch die mittlere Anzahl und begrenzt ihn auf mindestens 1 %. Zufall bei der Anzahl beeinflusst damit die mittlere Dichte. Einzelne Abdruckgruppen und zusätzliche Steuerungen werden nicht nachgebildet. Bei hoher Streuung können sich die beiden Spitzen verfehlen. Prüfe längere Striche und schalte bei Bedarf die Maske aus.

Aus sechs ABR-Dateien stammen 142 aktive Doppelpinsel mit 126 Rastermasken und 16 berechneten Masken. 84 enthalten zusätzlich eine Textur. Die Spalte n zählt die Vorgaben je Modus. α ist die Summe der 8-Bit-Deckkraftwerte des jeweiligen Kontrollabdrucks aus [dual.abr](../tests/dual.abr). Krita 5.3.5 unter Windows zeichnete auf einer leeren RGBA/U8-Ebene bei 64 px und vollem simuliertem Druck von (512, 512) nach (513, 512).

| ABR | Krita | n | α |
| --- | --- | ---: | ---: |
| `Mltp` | `multiply` | 2 | 209554 |
| `Drkn` | `darken` | 8 | 247566 |
| `Ovrl` | `overlay` | 6 | 418170 |
| `CBrn` | `burn` | 29 | 288392 |
| `linearBurn` | `linear_burn` | 5 | 172126 |
| `hardMix` | `hard_mix_photoshop` | 88 | 423300 |
| `linearHeight` | `hard_mix_softer_photoshop` * | 4 | 439020 |

\* Lineare Höhe ist in Krita 5.3.5 nur für die Textur verfügbar. Für die Maskenwirkung verwendet FX einen als Ersatz ausgewiesenen linearen Übergang mit begrenzten Werten. Die Textur bleibt frei für das Papiermuster.

- Ohne Maske und Textur betrug α 467816, nur mit Textur 279830, nur mit der multiplizierenden Maske 209554 und mit beiden 119926.
- Bei 10, 25, 50, 75 und 100 % Druck blieb α ohne Drucksteuerung konstant. Mit Deckkraftsteuerung stieg α von 21098 auf 209554. Die zweite Spitze erhielt keine zusätzliche Druckkurve.
- Je 32 Abdrücke zeigten beide Spiegelrichtungen und unterschiedliche Streuungen. Bei 256 px Strichlänge stieg α mit drei statt einem Abdruck pro Intervall von 2948304 auf 3223388.
- 36 deterministische Messungen stimmten pixelgenau zwischen KPP, Bundle und Bundle nach Neustart überein. Alle 217 Vorgaben ließen sich in FX ohne Ressourcenwarnung wieder öffnen. Die Zeichenprobe verwendete isolierte Ressourcenordner. Menüimport, physischer Stift und Vergleich mit Photoshop stehen aus.

**Grenzfall bei starker Streuung.** Bei 64 px und 256 px Strichlänge hinterließen 216 von 217 Vorgaben innerhalb von 32 Versuchen Farbe. Nach dem Neustart erreichte die übrige Vorgabe im 20. Versuch nur einen Alpha-Summenwert von 255. Bei einer Gegenprobe mit diesem Doppelpinsel (Hart mischen, kleine zweite Spitze, Streuung beider Spitzen) blieben 62 von 64 Strichen leer. Ohne Maske zeichneten alle 64 Striche. Für diese Kombination empfiehlt sich der Export ohne Maske.

## Texturen · lokale Prüfung vom 15. Dezember 2026

FX ordnet Muster nur über die Kennung innerhalb derselben ABR-Datei zu. Namen dienen der Anzeige. Unter **Pinselvorgaben** öffnet ein Klick auf die Textur die Detailansicht. **PNG** speichert das Originalmuster einschließlich Transparenz. Größe, Umkehrung und Tiefe der Vorgabe werden erst beim Malen angewendet. Die simulierte Hauptspitze und die FX-Strichvorschau zeigen die Papierwirkung nicht.

FX unterstützt 8-Bit-Graustufen und RGB mit optionaler Transparenz, unkomprimiert oder mit PackBits. Pro Muster gelten 16.384 Pixel je Achse und 16.777.216 Pixel insgesamt. Dieselben Grenzen gelten für die skalierte Kachel. Bei Überschreitung fällt die Skalierung auf ausgewiesene 100 % zurück. Fehlende, beschädigte, mehrdeutige oder nicht unterstützte Muster lassen sich nicht als PNG speichern. Vor dem vereinfachten Export zeigt FX die ausgelassene Textur an.

Skalierung, Umkehrung und konstante Tiefe sind Annäherungen. FX verwendet die Krita-Modi Multiplizieren, Subtrahieren, Abdunkeln, Farbig abwedeln, Farbig nachbelichten, Hart mischen, Höhe und Lineare Höhe. Bei unbekanntem Modus zeigt FX Multiplizieren als Ersatz an. Dynamische Tiefensteuerung und weitere Photoshop-Optionen können abweichen. Für KPP und Bundle wird das Muster als PNG mitgeliefert. Im Bundle können mehrere Vorgaben dieselbe Ressource verwenden.

| Prüfung | Ergebnis |
| --- | --- |
| Sechs ABR-Dateien | Alle 118 aktiven Verweise aufgelöst, davon 100 bei Rasterspitzen und 18 bei berechneten Formen. 30 verschiedene Kennungen in 31 Datensätzen. |
| Originalbilder | Ein unabhängiger Python-Leser verglich alle 31 Muster mit den exportierten PNGs. Maße und alle Farb- und Alphawerte stimmten überein. |
| Gemeinsames Bundle | FX öffnete 217 Vorgaben und alle 118 Texturverweise ohne Warnungen. Alle 118 Texturen waren nach erneutem Einlesen pixelgleich. Für 62 Vorgaben war ein Bundle erforderlich. Krita 5.3.5 unter Windows zeichnete mit jeder Vorgabe eine sichtbare Linie. |
| Kontrollen | Alle 14 Vorgaben aus `tests/paper.abr` lieferten dieselben Alphapixel als Einzel-KPP, im Bundle und nach einem Neustart. Getrennte Ressourcenordner enthielten vorab keine Testmuster. |

Für die Kontrollmessung bei 64 px und vollem simuliertem Druck auf einer leeren RGBA/U8-Ebene von (512, 512) nach (513, 512) zeichnen. In der mittleren Zeile von x = 488 bis 535 blieb das Alpha bei deaktivierter Textur und bei 0 % Tiefe konstant 255. Bei 25 % Tiefe lagen die Werte zwischen 199 und 247, bei 100 % zwischen 32 und 224. Verdoppeln der Skalierung vergrößerte die Streifenperiode von 16 auf 32 px. Die Umkehrung vertauschte helle und dunkle Bereiche. Die Messung belegt die Wirkung in Krita. Ein direkter Vergleich mit Photoshop steht aus.

## Dynamik · lokale Prüfung vom 14. Dezember 2026

Krita 5.3.5 unter Windows zeichnete mit allen 217 Vorgaben aus einem Bundle (190 Rasterspitzen und 27 berechnete Formen). Bei 64 px und vollem simuliertem Druck erzeugte jede Linie von (512, 512) bis (768, 512) sichtbare Deckkraft. Je 183 Vorgaben enthielten wirksame Größen- bzw. Winkelvariation, 140 eine Streuung über null. FX erkannte 189 Größen- und 22 Deckkraftsteuerungen durch Druck.

Für die Einzelmessung `tests/motion.abr` als Bundle exportieren. In Krita auf einer frischen transparenten Ebene (256 × 256, RGBA/U8) bei 64 px mit `paintLine` von (128, 128) nach (129, 128) zeichnen. Pro Zufallsstufe 32 Striche bei vollem Druck messen. Die Tabelle zeigt die Standardabweichung über alle 32 Striche. Der Durchmesser entspricht der vierfachen Wurzel des größten Eigenwerts der mit Alpha gewichteten Koordinatenkovarianz. Der Winkel folgt der Hauptachse der Ellipse.

| Messgröße | Aus | Niedrig | Hoch |
| --- | ---: | ---: | ---: |
| Durchmesser (20 / 75 %) | 0 px | 3,74 px | 13,14 px |
| Winkel (5 / 35 %) | 0° | 5,17° | 35,32° |
| Y-Position des Schwerpunkts (15 / 90 %) | 0 px | 3,75 px | 18,61 px |

Bei 10, 25, 50, 75 und 100 % Druck stieg der Durchmesser mit 40 % Minimum auf 27,93 / 33,68 / 43,26 / 52,83 / 62,42 px. Separat stieg das maximale Alpha mit 30 % Minimum auf 94 / 121 / 166 / 210 / 255. Bei ausgeschalteten Effekten blieben Durchmesser und Alpha konstant. Die Reihenfolge der Zufallsstufen blieb nach Neustart erhalten.

Bei kombinierter Größensteuerung multipliziert Krita zwei Faktoren. Für Minimum `m` und Größenvariation `j` (je 0 bis 1) verwendet FX einen Zufallsfaktor von `r = 1 − j × (1 − √m)` bis 1. Der Druckfaktor steigt linear von `m / r` bis 1, bei Minimum null von 0 bis 1. Das ist eine Annäherung. Bei `FXCombined` stieg die mittlere Größe über alle fünf Druckstufen sowohl im Bundle vor und nach Neustart als auch in der einzelnen KPP (je 32 Striche pro Stufe). Die Position und der Winkel variierten weiterhin.

Bei sehr hoher Streuung können Abdrücke außerhalb der Leinwand liegen. Der Grenzfall mit 950 % prüft die Begrenzung auf 500 % in der Datei. Physischer Stift, manueller Import und der direkte Vergleich in Photoshop bleiben offen.

## Berechnete Spitzen · lokale Prüfung vom 13. Dezember 2026

v0.10.0 ergänzt die 190 bisher exportierbaren Vorgaben um 27 berechnete Formen. Bei allen 27 stimmten Durchmesser, Rundheit, Winkel, Abstand und die aus der Härte abgeleiteten Werte im KPP mit den erkannten Quelldaten überein. Das separate Bundle der bisherigen 190 Vorgaben blieb bytegleich mit der geprüften Ausgabe von v0.9.0.

Krita 5.3.5 unter Windows lud alle 217 Vorgaben aus einem gemeinsamen Bundle und die 27 neuen Formen zusätzlich als einzelne KPP-Dateien in einem getrennten Ressourcenordner. Die gemeldeten Durchmesser der 27 Formen entsprachen den Ausgabewerten. Nach dem Wechsel auf 64 Pixel erzeugte jede Vorgabe auf einer eigenen leeren Ebene sichtbare Deckkraft. Für jede der 27 Formen stimmten die Alpha-Prüfsummen für Einzeldatei und Bundle bei Abdruck und Linie überein. Die Wiederholung nach Neustart ergab dieselben Werte.

**Kontrollformen.** In [computed.abr](../tests/computed.abr) sind sieben gültige und fünf gesperrte Beispiele enthalten. Die [Testreihe](../tests/Test-KritaExport.ps1) prüft auch fehlende Bildreferenzen, ungültige Formwerte, gemischte Bundles und die erneute Bestätigung bei geänderter Auswahl.

1. Alle sieben verfügbaren Formen als Bundle und FXTurn zusätzlich als Einzeldatei speichern. Für beide Varianten getrennte Ressourcenordner wie unten verwenden.
2. In Krita bei 64 Pixeln und vollem Druck jeweils von (64, 64) bis (65, 64) und auf einer zweiten Ebene bis (576, 64) zeichnen. Das Dokument hat 640 × 128 Pixel, RGBA/U8 und transparenten Hintergrund. Nach dem Zeichnen die Alpha-Werte auslesen.
3. Bei FXFlat ergab das Verhältnis der Hauptachsen rund 0,49 statt der vorgegebenen 0,50. Die Hauptachsen von FXTurn und FXBack lagen bei +30° und −30°. Zur Bestimmung der Achsen wurden die Pixelkoordinaten mit ihrer Deckkraft gewichtet. Am Punkt (88, 64) betrugen die Alpha-Werte der drei runden Spitzen mit 0, 40 und 100 % Härte jeweils 112, 131 und 255 von 255.

Diese Messungen zeigen, dass Krita auf die Formwerte reagiert. Der Vergleich mit Photoshop, der manuelle Menüimport und ein physischer Stift bleiben offen.

![Berechnete elliptische Spitze mit angenähertem Kantenverlauf](screenshots/krita-form-de.png)

## Ausgangsstand v0.9.0 · Prüfung vom 13. Dezember 2026

Die sechs [ABR-Beispielsammlungen](abr-formatpruefung.md) enthielten 217 Vorgaben. 190 ließen sich mit Einschränkungen übertragen. 27 hatten berechnete Hauptspitzen, davon drei in A und 24 in E. Ein separater Python-Leser verglich für alle 190 Ausgaben die ABR-Deskriptoren und die dekodierten Masken mit den Bundle-Daten. Maße, 8-Bit-Deckkraft und Abstand stimmten überein. ZIP-Prüfsummen, Manifest und Ressourcenverweise wurden kontrolliert.

Krita 5.3.5 für Windows (Build `1706bc8`) lud aus einem gemeinsamen Bundle alle 190 Vorgaben mit 88 unterschiedlichen Spitzen. Die über Kritas Schnittstelle ausgelesenen Durchmesser entsprachen den Ausgabewerten. Anschließend wurde für die Strichprobe jeweils eine Größe von 64 Pixeln eingestellt. Jede Vorgabe erzeugte auf einer eigenen leeren Ebene sichtbare Deckkraft.

### Reproduzierbare Zeichenprobe

1. Nach dem Build [Test-KritaExport.ps1](../tests/Test-KritaExport.ps1) ausführen. Die [Testdatei](../tests/conversion.abr) ist mit [diesem Skript](../tests/make-abr-fixtures.py) reproduzierbar.
2. Aus der Datei `FXSpace50` als einzelne KPP und alle neun möglichen Vorgaben als Bundle speichern. Der zehnte Eintrag bleibt gesperrt. Jeweils einen frischen Krita-Ressourcenordner verwenden. Die KPP in `paintoppresets` oder das Bundle ins Stammverzeichnis legen und Krita starten. So wurde das Einlesen ohne bereits installierte Testspitze geprüft.
3. Je Vorgabe auf einer eigenen transparenten Ebene eines RGBA/U8-Dokuments mit 640 × 128 Pixeln über Kritas Python-Schnittstelle `node.paintLine(QPoint(64,64), QPoint(576,64), 0.25, 1.0)` ausführen. Nach `doc.waitForDone()` die Alpha-Bytes von `node.pixelData(0,0,640,128)` vergleichen. Krita neu starten und wiederholen.

Alle zehn Strichproben lieferten nach Neustart dieselben Alpha-Prüfsummen. Für `FXSpace50` ergaben KPP und Bundle jeweils SHA-256 `6557e755e4f0ac19ab00cf416b6fcdfd740a1b937983847631ff2f260063be5a`. Bei 64 Pixeln Kantenlänge ergaben 1 % einen zusammenhängenden Strich, 50 % einen Abstand von 32 Pixeln und 60 % rund 38 Pixel. Bei FXSize wuchs der Abdruck mit dem Druck. Bei FXOpacity stieg die Deckkraft. Ohne Deckkraftsteuerung blieb der Spitzenwert auch bei geringem Druck bei 255. Die vereinfachte Doppelspitze ergab denselben Strich wie die Hauptspitze allein.

Die Druckwerte wurden programmgesteuert übergeben. Ein physischer Stift, der manuelle Importdialog und ein direkter Strichvergleich mit Photoshop wurden nicht geprüft. Die privaten Originalsätze sind nicht Teil des Projekts.

[Krita-Pinselvorgaben](https://docs.krita.org/en/reference_manual/resource_management/paintoppresets.html) · [Krita-Ressourcenverwaltung](https://docs.krita.org/en/reference_manual/resource_management.html)
