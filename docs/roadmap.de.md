# Roadmap für FX Brush Viewer

[English](roadmap.en.md) · **Deutsch** · [Handbuch](../README.de.md)

Wir schließen zuerst Lücken beim Öffnen, Verwalten und Übertragen von Pinseln. Danach erweitern wir die Auswahl und den Vergleich großer Sammlungen. Die portable Windows-App bleibt eigenständig nutzbar.

**Stand vom 15. Dezember 2026** · [Aktueller Download](https://github.com/fxde84/Brush-Viewer/releases/latest) · [Hinweise zu v0.14.0](v0.14.0.md#deutsch)

**3.1 bis 3.2a** sind umgesetzt und lokal geprüft. In Clip Studio Paint wurden drei Pinsel praktisch erprobt. Mit Krita wurden zehn Vorschauen verglichen. Ein direkter Vergleich in Photoshop und die iPad-Abnahme für Procreate stehen aus. Für **3.3a und 3.3a.1** wurden Rasterspitzen und berechnete Formen in Krita unter Windows lokal geprüft. Die Nummern bezeichnen Arbeitsschritte. Die Zuordnung zu Releases erfolgt separat.

## Reihenfolge und Abnahme

| Schritt | Stand | Ziel und prüfbares Ergebnis |
| --- | --- | --- |
| 1 · Procreate | [Umgesetzt](https://github.com/fxde84/Brush-Viewer/pull/12), iPad-Test offen | Ganze Pinsel aus mehreren Quellen als natives Set zusammenstellen. Windows hat Reihenfolge und Originaldaten bestätigt. [Import und Zeichenprobe auf dem iPad](procreate-formatpruefung.md) separat nachholen. |
| 2 · Dauerhafte Bibliothek | [Umgesetzt](https://github.com/fxde84/Brush-Viewer/pull/13) | Ordner rekursiv durchsuchen, Favoriten und Schlagwörter speichern. Nach einem Neustart einen Pinsel über sein Schlagwort finden und direkt öffnen. |
| 3.1 · Clip Studio Paint | [Umgesetzt](https://github.com/fxde84/Brush-Viewer/pull/19) und [mit Clip Studio Paint geprüft](sut-formatpruefung.md) | Echte `.sut`-Dateien öffnen, Vorschau und Ressourcen einem Pinsel zuordnen und eingebettete Originalbilder exportieren. Die Abnahmekriterien stehen unten. |
| 3.2 · Krita | [Umgesetzt](https://github.com/fxde84/Brush-Viewer/pull/21) und [mit Krita 5.3.5 verglichen](krita-formatpruefung.md) | Einzelne `.kpp`-Vorgaben und Pinsel in `.bundle`-Archiven lesen. Vorschau, verfügbare Spitzen, Texturen und fehlende Verweise getrennt darstellen. Den Ressourcenexport wie bei 3.1 prüfen. |
| 3.2a · Gemeinsame Pinselstruktur und Photoshop | [Umgesetzt und lokal geprüft](abr-formatpruefung.md) | Sechs ABR-Dateien ergaben 217 Vorgaben und 105 Bildmasken. Zwei Vorgaben mit derselben Maske bleiben einzeln auswählbar und behalten getrennte Zuordnungen. |
| 3.3 · Native Zielformate | In Arbeit | Pro Formatpaar festlegen, welche Einstellungen erhalten bleiben. Abweichungen vor dem Speichern zeigen und die Ausgabe in der jeweiligen Zielanwendung prüfen. |
| 3.3a · Photoshop → Krita | [In v0.9.0 veröffentlicht](krita-export.de.md) | KPP und Bundle mit Verlustanzeige. Krita lud 190 vereinfachte Vorgaben und zeichnete mit jeder. 27 berechnete Hauptspitzen blieben in v0.9.0 gesperrt. |
| 3.3a.1 · Berechnete Spitzen | [Umgesetzt und lokal geprüft](krita-export.de.md) | Alle 27 zuvor gesperrten Formen lassen sich als native Krita-Spitzen speichern. Krita zeichnete mit allen 217 Vorgaben. Die Strichwirkung in Photoshop bleibt zu vergleichen. |
| Große ABR-Dateien | [Lokal geprüft](abr-formatpruefung.md) | Masken bei Bedarf laden. Große Sammlungen durchblättern, einzelne Spitzen in Originalgröße exportieren und in eigene Packs übernehmen. |
| 3.3a.2 · Dynamik | [Umgesetzt und lokal geprüft](krita-export.de.md) | Größen- und Winkelvariation, Streuung und Druck mit Mindestwerten in Krita gemessen. Physischer Stift und Photoshop-Vergleich offen. |
| 3.3a.3 · Texturen | [Umgesetzt und lokal geprüft](krita-export.de.md) | 118 Musterverweise aufgelöst. Vorschau, PNG-Export und Texturwirkung in Krita geprüft. Direkter Photoshop-Vergleich offen. |
| 3.3a.4 · Doppelpinsel | [Umgesetzt und lokal geprüft](krita-export.de.md) | 142 Maskenpinsel, davon 84 mit Textur. Sieben Modi geprüft, lineare Höhe mit Ersatz. Ein Streuungsfall mit fast leeren Strichen. Photoshop-Vergleich und physischer Stift offen. |
| 3.3a.5 · Gesamtabnahme | [Technisch geprüft, Praxisabnahme offen](krita-export.de.md) | Automatisierter Dialogimport und Neustart mit 292 Vorgaben. 75 Kontrollpinsel mit je fünf Proben in zwei Läufen. Manueller Import, physischer Stift und Photoshop-Vergleich offen. |
| 3.3b · Krita → Photoshop | Geplant | Nach der Erweiterung von 3.3a die moderne ABR-Ausgabe und die Gegenrichtung untersuchen. |
| 4 · Windows-Explorer | Geplant | Separate, optional aktivierbare Vorschau für `.abr` und `.brushset`. Die portable EXE funktioniert weiterhin ohne Erweiterung. |
| 5 · Visuelle Bibliothek | Geplant | Vorschauraster mit Cache, Verlauf, kombinierbaren Filtern und gespeicherten Suchen. Mehrere Treffer aus verschiedenen Dateien gemeinsam verschlagworten, vergleichen und ins Pack übernehmen. |
| 6 · Strichvergleich und Grafiktablett | Geplant | Mehr als zwei Spitzen mit demselben gespeicherten Strich vergleichen. Druckdaten eines Stifts reproduzierbar anwenden und die Bedienung mit der Maus erhalten. |
| 7 · Dubletten und Ähnlichkeit | Geplant | In der gesamten Bibliothek identische Dateien, pixelgleiche Spitzen und ähnliche Wirkungen unterscheiden. Treffer begründen und Unterschiede zeigen. Keine automatische Löschung. |
| 8 · Intelligente Auswahl | Geplant | Suche per Abdruck, Vergleich von Pack-Versionen und weitere Auswahlhilfen einzeln erproben. Mit bekannten Beispielpinseln prüfen, welche Vorschläge beim Wiederfinden oder Zusammenstellen tatsächlich helfen. |

## Import aus Clip Studio Paint und Krita

Für 3.1 und 3.2 gelten dieselben Abnahmekriterien.

- **Darstellung.** Jeder Pinsel bleibt mit Name und Quelle sichtbar, auch wenn seine Spitze fehlt. Vorschau, eingebettete Spitzen, Texturen und externe Verweise sind unterscheidbar. Bei mehreren Spitzen ist die Zuordnung zum Pinsel erkennbar.
- **Bibliothek.** Mehrfachimport, Drag-and-drop, Suche, Galerie, Favoriten und Schlagwörter funktionieren auch mit den neuen Formaten. Verschobene Quellen bleiben bei eindeutiger Zuordnung verknüpft.
- **Export.** Ein PNG in Originalgröße stimmt in Maßen und dekodierten Pixeln mit der eingebetteten Ressource überein. Eine Strichvorschau ersetzt keine Originalspitze. Geeignete Ressourcen lassen sich vergrößern, im Stapel exportieren, vergleichen und in eigenen Packs oder OpenRaster verwenden.
- **Prüfung.** Formatberichte zeigen anhand echter Dateien, welche Daten verfügbar sind. Die Tests berücksichtigen auch beschädigte Dateien, beide Sprachen, beide Designs und bisherige Formate. Ausstehende Gerätetests bleiben ausgewiesen.

## Von der Pinselvorgabe zur Konvertierung

**3.2a** führt die Erfahrungen aus den Importen zusammen. Das gemeinsame Modell unterscheidet Quelle, Pinselvorgabe, Vorschau, Bildressourcen, Verweise und Einstellungen. Zwei ABR-Vorgaben mit derselben Maske behalten ihre eigenen Namen, lesbaren Einstellungen und Favoriten. Die bisherige Spitzenansicht bleibt erhalten. Bei mehrdeutigen Treffern bleibt die Zuordnung zur Auswahl offen.

**3.3** erweitert den Export um native Zielformate. Vor dem Speichern zeigt FX je Formatpaar, welche Werte wie Abstand, Druck und Körnung übernommen, angenähert, ausgelassen oder nicht erkannt werden. Die Anzeige unterscheidet Quelldaten, Ersatzwerte und simulierte Vorschauen. Der Prüfbericht hält fest, ob Import und Zeichenprobe in der Zielanwendung gelungen sind oder noch ausstehen.

## Ideen für die spätere Auswahl

Mögliche Versuche für Schritt 8 sind ein kleines, vielseitiges Set aus einer großen Sammlung, eine gezielt unterscheidende Testkurve, ein Vergleich in Ausgabegröße und die Wiederherstellung projektspezifischer Pinsel. Entscheidend ist, ob sich die jeweilige Aufgabe damit leichter als bisher lösen lässt.
