# Roadmap für FX Brush Viewer

[English](roadmap.en.md) · **Deutsch** · [Projektregeln](../AGENTS.md) · [Handbuch](../README.de.md)

Wir schließen zuerst Lücken beim Öffnen, Verwalten und Übertragen von Pinseln. Danach erweitern wir die Auswahl und den Vergleich großer Sammlungen. Die portable Windows-App bleibt eigenständig nutzbar.

**Stand vom 12. Dezember 2026 · [v0.7.0](https://github.com/fxde84/Brush-Viewer/releases/tag/v0.7.0).** Als Nächstes steht **3.1 · Clip Studio Paint** an. Die Nummern bezeichnen Arbeitsschritte. Die Zuordnung zu Releases erfolgt separat.

## Reihenfolge und Abnahme

| Schritt | Stand | Ziel und prüfbares Ergebnis |
| --- | --- | --- |
| 1 · Procreate | [Umgesetzt](https://github.com/fxde84/Brush-Viewer/pull/12), iPad-Test offen | Ganze Pinsel aus mehreren Quellen als natives Set zusammenstellen. Windows hat Reihenfolge und Originaldaten bestätigt. [Import und Zeichenprobe auf dem iPad](procreate-formatpruefung.md) separat nachholen. |
| 2 · Dauerhafte Bibliothek | [Umgesetzt](https://github.com/fxde84/Brush-Viewer/pull/13) | Ordner rekursiv durchsuchen, Favoriten und Schlagwörter speichern. Nach einem Neustart einen Pinsel über sein Schlagwort finden und direkt öffnen. |
| 3.1 · Clip Studio Paint | Nächster Schritt | Echte `.sut`-Dateien öffnen, Vorschau und Ressourcen einem Pinsel zuordnen und eingebettete Originalbilder exportieren. Die Abnahmekriterien stehen unten. |
| 3.2 · Krita | Geplant | Einzelne `.kpp`-Vorgaben und Pinsel in `.bundle`-Archiven lesen. Vorschau, verfügbare Spitzen, Texturen und fehlende Verweise getrennt darstellen. Den Ressourcenexport wie bei 3.1 prüfen. |
| 3.2a · Gemeinsame Pinselstruktur und Photoshop | Geplant | Erfahrungen aus beiden Importen zusammenführen und den ABR-Leser erweitern. Zwei Vorgaben mit derselben Maske bleiben einzeln auswählbar und behalten getrennte Zuordnungen. |
| 3.3 · Native Zielformate | Geplant | Pro Formatpaar festlegen, welche Einstellungen erhalten bleiben. Abweichungen vor dem Speichern zeigen und die Ausgabe in der jeweiligen Zielanwendung prüfen. |
| 4 · Windows-Explorer | Geplant | Separate, optional aktivierbare Vorschau für `.abr` und `.brushset`. Die portable EXE funktioniert weiterhin ohne Erweiterung. |
| 5 · Visuelle Bibliothek | Geplant | Vorschauraster mit Cache, Verlauf, kombinierbaren Filtern und gespeicherten Suchen. Mehrere Treffer aus verschiedenen Dateien gemeinsam verschlagworten, vergleichen und ins Pack übernehmen. |
| 6 · Strichvergleich und Grafiktablett | Geplant | Mehr als zwei Spitzen mit demselben gespeicherten Strich vergleichen. Druckdaten eines Stifts reproduzierbar anwenden und die Bedienung mit der Maus erhalten. |
| 7 · Dubletten und Ähnlichkeit | Geplant | In der gesamten Bibliothek identische Dateien, pixelgleiche Spitzen und ähnliche Wirkungen unterscheiden. Treffer begründen und Unterschiede zeigen. Keine automatische Löschung. |
| 8 · Intelligente Auswahl | Geplant | Suche per Abdruck, Vergleich von Pack-Versionen und weitere Auswahlhilfen einzeln erproben. Mit bekannten Beispielpinseln prüfen, welche Vorschläge beim Wiederfinden oder Zusammenstellen tatsächlich helfen. |

## Für 3.1 und 3.2

1. Untersuche echte Beispieldateien und dokumentiere die zuverlässig lesbaren Felder. Halte private Originale aus dem öffentlichen Repository heraus. Nutze reproduzierbare Testdaten für die automatisierten Prüfungen.
2. Zeige den Pinsel mit Name und Quelle auch bei fehlender Spitze. Unterscheide Originalvorschau, eingebettete Spitzen, Texturen, Mehrfachspitzen und externe Verweise. Eine Strichvorschau darf nie als Originalspitze ausgegeben werden.
3. Prüfe Mehrfachimport, Drag-and-drop, Suche, Galerie und Bibliothek einschließlich Favoriten, Schlagwörtern und verschobenen Quellen. Teste Zoom, PNG in Originalgröße, Stapelexport, eigene Packs, Strichvergleich und OpenRaster mit geeigneten Ressourcen.
4. Vergleiche Bildmaße und dekodierte Pixel der ausgegebenen Originalbilder mit der Quelle. Teste unvollständige und beschädigte Dateien, beide Sprachen, beide Designs und bisherige Formate. Halte offene Gerätetests getrennt fest.
5. Nutze gemeinsame Strukturen, wo sie sich bereits bewähren. Dokumentiere Unterschiede für 3.2a. Ein vollständiger Umbau, neue native Zielformate und die Nachbildung des Malverhaltens gehören nicht zur Importabnahme.

## Vor der nativen Konvertierung

**3.2a** trennt Quelle, Pinselvorgabe, Vorschau, Bildressourcen, Verweise und Einstellungen. Gemeinsame Masken dürfen einmal gespeichert werden. Prüfe an einer ABR-Datei mit zwei Vorgaben und einer Maske, dass Namen, lesbare Einstellungen und Favoriten getrennt bleiben. Erhalte die bisherige Spitzenansicht. Übertrage alte Zuordnungen nur bei eindeutigen Treffern.

**3.3** weist für jedes angebotene Formatpaar aus, welche Werte wie Abstand, Druck und Körnung übernommen, angenähert, ausgelassen oder nicht erkannt wurden. Unterscheide Quelldaten, Ersatzwerte und simulierte Vorschauen. Prüfe Import und Strich in der Zielanwendung. Dokumentiere eine fehlende Prüfung ausdrücklich als offen.

## Ideen für die spätere Auswahl

Mögliche Versuche für Schritt 8 sind ein kleines, vielseitiges Set aus einer großen Sammlung, eine gezielt unterscheidende Testkurve, ein Vergleich in Ausgabegröße und die Wiederherstellung projektspezifischer Pinsel. Lege für jeden Versuch zuerst eine konkrete Aufgabe und einen Vergleich mit der bisherigen Bedienung fest.
