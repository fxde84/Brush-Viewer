# Photoshop ABR · Pinselvorgaben und Masken

[English](abr-format-check.md) · **Deutsch** · [Anleitung](../README.de.md)

## Große ABR-Dateien · 14. Dezember 2026

FX prüft beim Öffnen einer Datei die Maskenköpfe und die PackBits-Läufe. Der Index enthält die Positionen und Prüfsummen der Bildblöcke. Beim Blättern teilen sich alle geöffneten ABR-Dateien bis zu 96 MiB für Masken und 48 MiB für Vorschauen. Der Prozess braucht zusätzlich Speicher für Fenster, aktive Bilder und Ausgaben. Es entsteht kein dauerhafter Bildcache.

[TestAbr.cs](../tests/TestAbr.cs) erzeugt komprimierte Sammlungen mit 512 MiB minus einem Byte, genau 512 MiB, einem Byte darüber sowie 1 und 2 GiB entpackter Bilddaten. Die lokale Prüfung umfasst gezielte Zugriffe, ungültige Lauflängen, Abbruch, Speicherfreigabe, fehlende oder veränderte Dateien und die Übernahme ins Pack. [Test-AbrPresets.ps1](../tests/Test-AbrPresets.ps1) prüft mehrere Quellen und die getrennten Grenzen für Einträge und dauerhaft geladene Bilder. Die Grenze für eigene Packs bleibt bestehen.

## Prüfung unter Windows · 12. Dezember 2026

Sechs echte ABR-6.2-Dateien lieferten 217 Vorgaben und 105 Masken. In Datei A verwenden drei Vorgaben dieselbe Maske mit 1 %, 50 % und 60 % Abstand. Die Übersicht zählt jedes gespeicherte Maskenbild einmal. Die letzte Spalte zählt aktive Doppelpinsel einschließlich berechneter zweiter Spitzen.

| Datei | Vorgaben | Masken | Doppelpinsel |
| --- | ---: | ---: | ---: |
| A | 12 | 3 | 8 |
| B | 10 | 9 | 10 |
| C | 24 | 17 | 1 |
| D | 77 | 28 | 54 |
| E | 41 | 19 | 24 |
| F | 53 | 29 | 45 |
| **Σ** | **217** | **105** | **142** |

Ein separater Python-Leser wertete die Deskriptoren und die Maskenblöcke aus. Namen, Reihenfolge, Abstände und Zuordnung der Haupt- und aktiven Zweitspitzen stimmten überein. Aktive Musterverweise wurden anhand ihrer Kennungen verglichen. Pillow dekodierte die PackBits-Daten und die von FX in Originalgröße exportierten PNGs. Bei allen 105 Bildern stimmten die Maße und der SHA-256-Wert der dekodierten 8-Bit-Deckkraft mit der Referenz überein. Drei Masken waren unkomprimiert. Die sechs Originaldateien sind nicht Bestandteil des Repositorys.

Mit v0.8.0 wurden alle 105 Masken in einem neuen Ordner exportiert und anschließend dreimal am selben Ort überschrieben. In allen vier Durchläufen stimmten die Dateiprüfsummen überein. Ein zuvor einmal beobachteter Schreibfehler trat dabei nicht erneut auf. Seine Ursache ist ungeklärt.

## Was FX anzeigt

- ABR 6, 7, 9 und 10 mit Unterversion 1 oder 2 können Vorgaben im Abschnitt `desc` enthalten. FX verbindet `Brsh/sampledData` mit einer eindeutigen Kennung in `samp`. Fehlende oder doppelte Kennungen bleiben sichtbar. Die Spitzengalerie enthält auch lesbare Masken ohne zugehörige Vorgabe.
- FX zeigt, soweit lesbar, Abstand, Durchmesser, Winkel, Rundheit, Härte und ausgewählte Werte für Streuung, Formeigenschaften und Transfer. Bei aktiver Dynamik kann FX Stiftdruck für Größe und Deckkraft erkennen. Die [Feldübersicht von brushkit](https://docs.rs/brushkit-abr/latest/brushkit_abr/struct.BrushDescriptor.html) dient als Vergleich. Der Leser prüft die Einheiten. Ein fehlender oder unbrauchbarer Abstand erscheint als **25 % · FX-Ersatzwert**. Die einzelne moderne Maske in der Galerie verwendet für spitzenbasierte Ausgaben weiter 25 %.
- Eine simulierte Rundform benötigt Durchmesser, Winkel, Rundheit und Härte. Der PNG-Export steht nur für echte Rasterbilder zur Verfügung. Für [unterstützte Muster](krita-export.de.md) sind Vorschau und PNG-Export verfügbar. FX lädt die Originale bei Bedarf und teilt die Zwischenspeicher mit den Masken (96 MiB für Originale, 48 MiB für Vorschauen). FX wertet weder alle Werkzeugoptionen noch unbekannte Dynamikfelder, spezielle Borstenspitzen oder die vollständige Gruppenhierarchie aus. Bei einem unbekannten Datentyp kann der restliche Deskriptorabschnitt entfallen. Vollständige frühere Vorgaben und lesbare Masken bleiben erhalten.
- Der Test prüft Dateidaten und Bildexport. Ein direkter Vergleich in Photoshop oder eine Übereinstimmung des Malverhaltens ist damit nicht belegt. [Die Übertragung nach Krita](krita-export.de.md) ist separat geprüft.

## Bibliothek und Tests

FX liest alte ABR-Einträge auch bei unveränderter Datei neu ein. Nur ein eindeutiger Treffer bei vollständigem Import übernimmt den bisherigen Maskenfavoriten automatisch. Eine Position oder der früher angezeigte Name genügt bei mehreren Kandidaten nicht. Für die spätere Wiedererkennung dient der SHA-256-Wert des einzelnen Vorgabendeskriptors. Bei identischen Deskriptoren darf die Position nur innerhalb derselben unveränderten Datei und Indexversion entscheiden. Bei geänderten Einstellungen kann eine manuelle Zuordnung erforderlich sein.

Die Sicherung vor der Umstellung erhält bei einer Namenskollision einen eindeutigen Zusatz. Zur Rückkehr die App schließen, die aktuelle Bibliothek separat sichern und die Sicherung in den Bibliotheksordner als `library.json` zurückkopieren. Die frühere App-Version mit dieser Kopie öffnen.

Nach dem [Build](../README.de.md#aus-dem-quellcode-bauen) prüfen [Test-Abr.ps1](../tests/Test-Abr.ps1) und [Test-AbrPresets.ps1](../tests/Test-AbrPresets.ps1) die bisherigen Maskenformate und acht [reproduzierbare Beispiele](../tests/make-abr-fixtures.py). Sie decken vertauschte Blöcke und Vorgaben, identische Einträge, unvollständige Daten, aktive Zweitspitzen, Simulation und Referenzen ab. Die Bibliothekstests verwenden eine isolierte Kopie und prüfen Sicherung, Auswahl, Schlagwörter, Verschieben und direktes Öffnen. Die Oberflächenprüfung umfasst Deutsch und Englisch sowie das helle und dunkle Atelier.
