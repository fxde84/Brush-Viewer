# Photoshop → Krita unter Windows

[English](krita-export.en.md) · **Deutsch** · [Anleitung](../README.de.md)

## Was in Krita ankommt

Eine moderne ABR-Vorgabe braucht eine eindeutig zugeordnete Rastermaske. Die einzelne KPP enthält ihre GBR-Spitze. Ein Bundle enthält die KPP-Vorgaben, gemeinsam verwendete GBR-Spitzen, Metadaten und ein Manifest. Die 200 × 200 Pixel große Vorschau zeigt nur die Hauptmaske. Die Ausgabe verwendet Kritas Pixelpinsel.

| Eigenschaft | Ergebnis |
| --- | --- |
| Name | Unterstriche werden zu Leerzeichen. Bei gleichem Namen erhält die nächste Vorgabe einen Zähler. Die Speicherpfade im Bundle sind unabhängig vom Anzeigenamen. |
| Hauptspitze | Breite, Höhe und 8-Bit-Deckkraft bleiben erhalten. Bei 16-Bit-Quellen verwendet FX die beim Einlesen umgerechnete Maske und kennzeichnet die Annäherung. |
| Abstand | Ein aktiver Abstand von 1 bis 1.000 % wird durch 100 geteilt. Die automatische Abstandsberechnung bleibt aus. Bei fehlendem, deaktiviertem oder unbrauchbarem Wert verwendet FX ausgewiesene 25 %. |
| Durchmesser und Winkel | Die längere Kante bestimmt den Maßstab. Ohne nutzbaren Wert gelten die Originalgröße und 0°. FX wandelt Winkel in Bogenmaß um. Die visuelle Entsprechung in Photoshop ist offen. |
| Druck | Erkannter Größen- oder Deckkraftdruck wird linear angenähert. Eigene Druckkurven, Transferdetails und Zufallswerte entfallen. |
| Weitere Einstellungen | Zweitspitzen, Texturen, Streuung, Rundheit und Härte werden nicht separat übertragen. Bei aktiven Doppelpinseln malt nur die Hauptspitze. Unbekannte Felder bleiben als Unsicherheit ausgewiesen. |
| Gesperrte Vorgaben | Fehlende, mehrdeutige oder berechnete Hauptspitzen haben keine eindeutige Rastermaske. FX übernimmt keine Simulation. Die maximale Kantenlänge beträgt 10.000 Pixel. |

**Übernommen** bezieht sich auf den jeweiligen lesbaren Wert. Für eingeschränkte Einträge ist eine Bestätigung erforderlich. Große eingebettete Masken über knapp 12 MiB brauchen ein Bundle. Für die Sammlung gilt das Speicherlimit von 512 MiB einschließlich wiederholter Verwendungen beim Einlesen. Ändert sich eine Quelldatei vor der Prüfung beim Speichern, muss sie neu geöffnet werden.

## Prüfung vom 13. Dezember 2026

Die sechs [ABR-Beispielsammlungen](abr-formatpruefung.md) enthielten 217 Vorgaben. 190 ließen sich mit Einschränkungen übertragen. 27 hatten berechnete Hauptspitzen, davon drei in A und 24 in E. Ein separater Python-Leser verglich für alle 190 Ausgaben die ABR-Deskriptoren und die dekodierten Masken mit den Bundle-Daten. Maße, 8-Bit-Deckkraft und Abstand stimmten überein. ZIP-Prüfsummen, Manifest und Ressourcenverweise wurden kontrolliert.

Krita 5.3.5 für Windows (Build `1706bc8`) lud aus einem gemeinsamen Bundle alle 190 Vorgaben mit 88 unterschiedlichen Spitzen. Die über Kritas Schnittstelle ausgelesenen Durchmesser entsprachen den Ausgabewerten. Anschließend wurde für die Strichprobe jeweils eine Größe von 64 Pixeln eingestellt. Jede Vorgabe erzeugte auf einer eigenen leeren Ebene sichtbare Deckkraft.

### Reproduzierbare Zeichenprobe

1. Nach dem Build [Test-KritaExport.ps1](../tests/Test-KritaExport.ps1) ausführen. Die [Testdatei](../tests/conversion.abr) ist mit [diesem Skript](../tests/make-abr-fixtures.py) reproduzierbar.
2. Aus der Datei `FXSpace50` als einzelne KPP und alle neun möglichen Vorgaben als Bundle speichern. Der zehnte Eintrag bleibt gesperrt. Jeweils einen frischen Krita-Ressourcenordner verwenden. Die KPP in `paintoppresets` oder das Bundle ins Stammverzeichnis legen und Krita starten. So wurde das Einlesen ohne bereits installierte Testspitze geprüft.
3. Je Vorgabe auf einer eigenen transparenten Ebene eines RGBA/U8-Dokuments mit 640 × 128 Pixeln über Kritas Python-Schnittstelle `node.paintLine(QPoint(64,64), QPoint(576,64), 0.25, 1.0)` ausführen. Nach `doc.waitForDone()` die Alpha-Bytes von `node.pixelData(0,0,640,128)` vergleichen. Krita neu starten und wiederholen.

Alle zehn Strichproben lieferten nach Neustart dieselben Alpha-Prüfsummen. Für `FXSpace50` ergaben KPP und Bundle jeweils SHA-256 `6557e755e4f0ac19ab00cf416b6fcdfd740a1b937983847631ff2f260063be5a`. Bei 64 Pixeln Kantenlänge ergaben 1 % einen zusammenhängenden Strich, 50 % einen Abstand von 32 Pixeln und 60 % rund 38 Pixel. Bei FXSize wuchs der Abdruck mit dem Druck. Bei FXOpacity stieg die Deckkraft. Ohne Deckkraftsteuerung blieb der Spitzenwert auch bei geringem Druck bei 255. Die vereinfachte Doppelspitze ergab denselben Strich wie die Hauptspitze allein.

Die Druckwerte wurden programmgesteuert übergeben. Ein physischer Stift, der manuelle Importdialog und ein direkter Strichvergleich mit Photoshop wurden nicht geprüft. Die privaten Originalsätze sind nicht Teil des Projekts.

[Krita-Pinselvorgaben](https://docs.krita.org/en/reference_manual/resource_management/paintoppresets.html) · [Krita-Ressourcenverwaltung](https://docs.krita.org/en/reference_manual/resource_management.html)
