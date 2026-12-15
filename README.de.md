# FX Brush Viewer

[English](README.md) · **Deutsch**

Öffne unter Windows Pinsel aus Photoshop, Clip Studio Paint, Krita, Procreate und GIMP. Prüfe Vorgaben, finde Favoriten über Schlagwörter und exportiere eingebettete Spitzen und Texturen. Übertrage geeignete Photoshop-Vorgaben als Einzelpinsel oder Sammlung nach Krita. Aus mehreren Sammlungen kannst du dir ein eigenes Brush Pack zusammenstellen.

## Download

[Neu in v0.14.0 und Hinweise zum Umstieg](docs/v0.14.0.md#deutsch)

**[FX Brush Viewer für Windows herunterladen](https://github.com/fxde84/Brush-Viewer/releases/latest/download/FX-Brush-Viewer.exe)** · [Alle Releases](https://github.com/fxde84/Brush-Viewer/releases)

Die portable EXE läuft lokal unter Windows 10 und 11 mit .NET Framework 4.8. Lade sie herunter und starte sie per Doppelklick.

Zum Ausprobieren ziehst du eine Pinseldatei ins Fenster, wählst eine Spitze und unter **Export** das Format **PNG**. Mit **Zum Pack hinzufügen** sammelst du Spitzen aus mehreren Dateien.

In v0.5.1 und v0.6.0 führt **Download öffnen** im Hinweis beim Start zur Seite des jeweiligen Releases. **Später** blendet den Hinweis bis zum nächsten App-Start aus.

### Version und Updates ab v0.7.0

**Umstieg auf v0.14.0.** Ab v0.7.0 kannst du das Update direkt in der App installieren, sobald es auf GitHub verfügbar ist. Bei älteren Versionen schließt du die App, sicherst die bisherige EXE und ersetzt sie durch den [aktuellen Windows-Download](https://github.com/fxde84/Brush-Viewer/releases/latest/download/FX-Brush-Viewer.exe). Prüfe vor dem Wechsel die Versionsnummer unter [Alle Releases](https://github.com/fxde84/Brush-Viewer/releases).

Unten rechts zeigt **Über** die laufende Version an. Klicke darauf, um **Über FX Brush Viewer** zu öffnen. Dort findest du die neueste stabile Version, die Versionshistorie, GitHub und die MIT-Lizenz. Die Historie und die Lizenz sind auch offline verfügbar. **Nach Updates suchen** wiederholt die GitHub-Abfrage und meldet Verbindungsfehler.

1. Öffne **Über** oder wähle im Hinweis beim Start **Update ansehen**. Speichere Änderungen an deinem eigenen Pack vor dem Update.
2. Wähle **Herunterladen und installieren** und bestätige den Neustart. Die Galerie und deine aktuelle Auswahl schließen sich. Bis der Download abgeschlossen ist, kannst du ihn durch Schließen des Fensters abbrechen.
3. Die App prüft die SHA-256-Prüfsumme von GitHub, den Produktnamen und die Version. Sie sichert die bisherige EXE als `.bak` im selben Ordner und startet die neue Datei unter dem gewohnten Namen. Falls Windows den Start verweigert, versucht die App, die Sicherung wiederherzustellen.

Der Ordner muss beschreibbar sein. Fehlt eine prüfbare EXE oder funktioniert der Austausch nicht, nutze **Alle Releases** für den manuellen Download.

![Über FX Brush Viewer mit laufender Version, Update-Suche und Versionshistorie](docs/screenshots/ueber.png)

*Beispiel mit simulierter Update-Antwort für v0.14.0. Die neueste stabile Version richtet sich nach dem letzten GitHub-Release.*

## Atelier-Oberfläche

Beide Galerieansichten zeigen dieselbe ABR-Sammlung in FX Brush Viewer v0.14.0.

### Hell

![FX Brush Viewer im hellen Atelier mit Pinselgalerie, Detailvorschau und Exportbereich](docs/screenshots/atelier-hell.png)

### Dunkel

![FX Brush Viewer im dunklen Atelier mit Pinselgalerie, Detailvorschau und Exportbereich](docs/screenshots/atelier-dunkel.png)

## Ordner, Favoriten und Schlagwörter

![Meine Bibliothek mit der Suche nach Atelier, einer Pinselvorschau, Favoriten und gespeicherten Schlagwörtern](docs/screenshots/bibliothek.png)

1. Öffne **Meine Bibliothek** auf der Startseite oder unten rechts in der Galerie. Wähle **Ordner hinzufügen**. FX durchsucht den Ordner und seine Unterordner nach ABR, GBR, GIH, PNG, BRUSH, BRUSHSET, SUT, KPP und BUNDLE. Jeder Procreate-Pinsel und jede lesbare Vorgabe aus modernen Photoshop-Dateien, Clip Studio Paint und Krita erhält einen eigenen Eintrag.
2. Wähle einen Pinsel, aktiviere **Als Favorit markieren** und trage Schlagwörter wie `Aquarell, Lasur` ein. Klicke auf **Zuordnung speichern**.
3. Öffne nach dem nächsten Start **Meine Bibliothek** und suche nach `Lasur`. Mit **Nur Favoriten** grenzt du die Treffer ein. Ein Doppelklick oder **Pinsel öffnen** wählt den Pinsel direkt in der Galerie oder der Vorgabenansicht aus. PNG-Dateien öffnet die Bibliothek in Originalfarbe und mit vollständigem Rand.

FX speichert Ordner, Pinselindex und Zuordnungen lokal in `%LOCALAPPDATA%\FX Brush Viewer\library.json`. **Bibliothek leeren** schließt die Dateien der laufenden Sitzung. Gespeicherte Favoriten und Schlagwörter findest du weiterhin unter **Meine Bibliothek**.

Beim Öffnen prüft FX die Ordner auf neue, geänderte und fehlende Dateien. **Aktualisieren** prüft zusätzlich den Dateiinhalt. Verschiebst du eine Datei, füge bei Bedarf den neuen Ordner hinzu. FX übernimmt die Zuordnungen, wenn sich die verschobene Datei anhand ihres Inhalts eindeutig zuordnen lässt. Bei fehlenden Quellen oder uneindeutigen Pinseln bleiben die bisherigen Zuordnungen mit einem Hinweis sichtbar. **Ordner entfernen** entfernt nach Bestätigung die Bibliothekseinträge dieses Ordners, soweit sie keinem weiteren gespeicherten Ordner angehören.

## Pinsel öffnen und exportieren

![Startansicht mit allen neun Dateitypen und Zugang zu Meine Bibliothek](docs/screenshots/dropzone.png)

1. Ziehe eine oder mehrere Dateien ins Fenster oder markiere sie im Dialog **Pinsel öffnen** mit Strg oder Umschalt. Unterstützt werden `.abr`, `.gbr`, `.gih`, `.png`, `.brush`, `.brushset`, `.sut`, `.kpp` und `.bundle`. Jeder weitere Import ergänzt die Bibliothek. Mit **Alle Quellen** lässt sich eine einzelne Datei in der gemeinsamen Galerie anzeigen.
2. Wähle eine Spitze in der Galerie. **Strich** zeigt eine Vorschau aus wiederholten Abdrücken. Per Doppelklick auf eine Kachel öffnest du die Detailansicht mit Zoom.
3. Wähle im Bereich **Export** den Umfang und das Dateiformat. Du kannst die aktuelle Spitze, markierte Spitzen, Suchtreffer oder die gesamte Sammlung speichern.
4. Wähle unter **Auflösung** eine Vorgabe oder gib die gewünschte Länge der längsten Kante in Pixeln ein. Die App berechnet die andere Seite proportional und berücksichtigt die Transparenz an den Kanten. Für die Originalgröße bleibt das Feld leer.

**Zwei Pinselspitzen vergleichen.** Markiere zwei Spitzen, auch aus unterschiedlichen Dateien, und klicke neben **Zum Pack hinzufügen** auf **Strichvergleich**. Beide Vorschauen verwenden dieselbe Spitzengröße (längste Kante in Pixeln), denselben Abstand (in Prozent dieser Größe) und dieselbe Strichdeckkraft. Ziehe in einem der Felder und lass los, um deinen eigenen Strich zu vergleichen. **Beispielstrich** stellt die Beispielkurve wieder her. **Originalgröße** und **Zielgröße** öffnen die jeweilige Spitze in der Detailansicht mit Zoom. Die Vergleichseinstellungen gelten nur für die Vorschau.

![Strichvergleich zweier Spitzen mit derselben Kurve und gemeinsamen Reglern für Größe, Abstand und Deckkraft](docs/screenshots/strichvergleich.png)

Beim PNG-Import kannst du Farbe und Transparenz behalten, die Transparenz als Deckkraftmaske verwenden oder eine Helligkeitsmaske aus den dunklen Bildbereichen erstellen. Die Vorschau zeigt die gewählte Variante. Leere Ränder lassen sich zuschneiden.

### Photoshop-Vorgaben öffnen (ab v0.8.0)

![Zwei Lasuren mit derselben Maske und die Einstellungen der ausgewählten Vorgabe](docs/screenshots/pinselvorgaben.png)

1. Öffne eine moderne ABR-Datei. Unter **Pinselvorgaben** siehst du die gespeicherte Reihenfolge. Wähle eine Karte aus, um Spitzen, Texturen und lesbare Einstellungen wie Abstand und Winkel zu prüfen. Zeige mit der Maus auf einen Wert, um das Quellfeld zu sehen.
2. **Spitzengalerie** zeigt jede gespeicherte Maske einmal. Du kannst sie in Originalgröße als PNG exportieren. Bei berechneten Rundformen zeigt die Karte eine gekennzeichnete Simulation. Es gibt keine gespeicherte Bildmaske für den PNG-Export.
3. In **Meine Bibliothek** kannst du jede Vorgabe einzeln markieren und verschlagworten. Beim ersten Umstieg von v0.7.0 sichert FX die bisherige Bibliothek neben `library.json` als `library.json.pre-abr.bak`. Bei mehrdeutigen Treffern wähle den Eintrag **Bisherige Zuordnung offen**, prüfe unter **Zielvorgabe auswählen** die Vorschau und klicke auf **Zuordnungen übernehmen**. Bestehende Schlagwörter und Favoriten am Ziel bleiben erhalten.

**Große ABR-Dateien.** FX prüft beim Öffnen die Masken und lädt die Bilder beim Blättern nach. Die Masken dürfen zusammen mehr als 512 MiB belegen. Über alle geöffneten Dateien hinweg zählen Spitzen und Vorgaben gemeinsam bis 20.000. Mit **Esc** kannst du den Import abbrechen. Lass die Datei am selben Ort. Wenn sie sich ändert, leere die Auswahl und öffne sie erneut. Bereits ins eigene Pack übernommene Spitzen bleiben erhalten. Für Packs und die Krita-Ausgabe gelten weiterhin eigene Grenzen.

**Texturen ab v0.13.0.** Klicke neben der ausgewählten Vorgabe auf das Muster, um es zu vergrößern. Mit **PNG** speicherst du die unveränderte Kachel. Beim [Krita-Export](docs/krita-export.de.md) übernimmt FX das Muster und nähert Größe, Tiefe, Umkehrung und Mischmodus an. Für große Muster wählt FX ein Bundle. Fehlt das Muster, zeigt der Dialog die Einschränkung an.

![Pinselspitze und Leinwandtextur mit getrenntem PNG-Export](docs/screenshots/textur-de.png)

**Zurück zu v0.7.0.** Schließe FX und sichere die aktuelle `library.json` separat. Stelle die Bibliothek aus der Sicherung vor der Umstellung als `library.json` wieder her, bevor du die frühere EXE startest. Falls der Sicherungsname schon vergeben war, trägt die neue Sicherung einen eindeutigen Zusatz. In der alten Kopie fehlen später hinzugefügte Favoriten und Schlagwörter.

Die FX-Strichvorschau verwendet weiterhin ihre eigenen Einstellungen. [Geprüfte ABR-Dateien, Grenzen und Migration](docs/abr-formatpruefung.md)

### Photoshop-Vorgaben nach Krita übertragen (ab v0.9.0)

Unter **Über** siehst du deine Version. Ab v0.9.0 kannst du Rasterspitzen übertragen, ab v0.10.0 auch berechnete runde und elliptische Spitzen. Das Bibliotheksformat bleibt beim Wechsel von v0.9.0 gleich.

1. Öffne eine moderne ABR-Datei unter **Pinselvorgaben**. Suche bei Bedarf nach einem Namen oder einer Quelle. Wähle eine Photoshop-Karte und dann **Nach Krita…**.
2. Prüfe links die angezeigten ABR-Vorgaben. Ein Klick auf eine Zeile zeigt die Details. Die Häkchen bestimmen, was gespeichert wird. **Alle möglichen** wählt alle übertragbaren Treffer der aktuellen Suche aus.
3. Vergleiche die Werte für Photoshop und Krita. Ab v0.14.0 kannst du bei Doppelpinseln **Zweite Spitze als Maske verwenden** für jede unterstützte Vorgabe ein- oder ausschalten. Die Textur bleibt unabhängig davon erhalten, wenn sie lesbar ist. Bei starker Streuung können kurze Striche leer bleiben. Unten siehst du für alle angehakten Vorgaben, wie viele Werte angenähert, ausgelassen oder nicht erkannt wurden. Halte den Mauszeiger über die Zahlen, um die betroffenen Eigenschaften zu sehen. Bestätige die Einschränkungen für die gesamte Auswahl. Änderst du die Auswahl, musst du sie erneut bestätigen.
4. Speichere eine einzelne Vorgabe als `.kpp` oder eine Sammlung als `.bundle`. Importiere in Krita die KPP über die Ressourcenverwaltung oder das Bundle über **Einstellungen → Ressourcenbibliotheken verwalten**. Wähle die Vorgabe im Pinselmenü und zeichne einen Probestrich.

**Dynamik ab v0.12.0.** FX nähert Größen- und Winkelvariation sowie Streuung bis 500 % an. Bei Stiftdruck berücksichtigt FX lesbare Mindestwerte für Größe und Deckkraft. Der Farbfluss bleibt konstant. Prüfe die Wirkung in Krita mit leichtem und kräftigem Druck.

**Berechnete Spitzen.** In Krita kannst du die Form bearbeiten. FX überträgt Durchmesser, Rundheit, Winkel und Abstand. Die Härte wird angenähert. Prüfe deshalb den Rand des Abdrucks mit einem Probestrich. Fehlen notwendige Formwerte oder ist eine Bildmaske nicht eindeutig zugeordnet, bleibt die Vorgabe gesperrt.

![Doppelpinsel mit optionaler Maske](docs/screenshots/krita-dual-de.png)

FX arbeitet lokal und benötigt für die Ausgabe keine Krita-Installation. [Übertragene Werte, Grenzen und Zeichenproben](docs/krita-export.de.md)

### Clip Studio Paint öffnen (ab v0.8.0)

1. Öffne eine oder mehrere `.sut`-Dateien über **Pinsel öffnen** oder ziehe sie ins Fenster. Unter **Pinselvorgaben** findest du jeden Pinsel über seinen Namen oder seine Quelle. Die Karte kennzeichnet das verfügbare Werkzeugsymbol oder die Materialvorschau.
2. Wähle eine Karte. Rechts siehst du die zugeordneten Spitzen, Texturen und Verweise. Klicke für den Zoom auf ein Ressourcenbild oder speichere es über **PNG** in Originalgröße. Vorschauen bleiben von der Ausgabe ausgeschlossen. Bei fehlenden oder nicht lesbaren Materialien bleibt die Karte erhalten.
3. Über **Spitzengalerie** verwendest du die eingebetteten Bilder für Stapelexport, Strichvergleich, eigene Packs und OpenRaster. Favoriten und Schlagwörter in **Meine Bibliothek** gelten für die gesamte Vorgabe. Bei gemischtem Import lassen sich nur Procreate-Pinsel für ein Procreate-Set markieren.

FX liest einzelne SUT-Vorgaben mit der Windows-Bibliothek `winsqlite3.dll`. Geprüft sind Alphamasken sowie Grau- und Farbbilder mit Transparenz. Bei aktiven Doppelpinseln zeigt FX die Spitzen und Texturen des zweiten Pinsels getrennt an. Fehlen die Materialpfade, kennzeichnet FX eindeutige Zuordnungen nach Materialtyp und Dateiname. Die Strichvorschau verwendet die FX-Einstellungen. [Beispiele, Grenzen und Pixelvergleich](docs/sut-formatpruefung.md)

### Krita-Pinsel öffnen (ab v0.8.0)

1. Öffne einzelne `.kpp`-Dateien oder ganze `.bundle`-Archive. Unter **Pinselvorgaben** siehst du die KPP-Vorschau, den Namen und bei Bundles den Pfad im Archiv.
2. Wähle die Karte aus. FX zeigt gespeicherte Spitzen, Texturen und aktive Maskenpinsel getrennt an. Bei berechneten Spitzen und fehlenden oder mehrdeutigen Verweisen bleibt die Vorgabe sichtbar. Die Vorschau dient nur zur Orientierung.
3. Speichere verfügbare Rasterbilder über **PNG** in Originalgröße oder nutze die **Spitzengalerie** für Vergleiche, eigene Packs und OpenRaster. Auch bei gemeinsamer Spitze kannst du jeder Vorgabe in **Meine Bibliothek** eigene Favoriten und Schlagwörter zuweisen.

FX simuliert Kritas Malverhalten nicht. [Geprüfte Dateien, Grenzen und Pixelvergleich](docs/krita-formatpruefung.md)

### Procreate-Pinsel auswählen und als Set speichern

![Procreate-Pinsel aus zwei Dateien mit Form und Körnung des ausgewählten Pinsels und der Reihenfolge für das neue Set](docs/screenshots/procreate-pinsel.png)

1. Öffne eine oder mehrere `.brush`- oder `.brushset`-Dateien. **Procreate-Pinsel** zeigt pro Pinsel eine Karte mit Name, Quelldatei und eingebetteter Strichvorschau, sofern vorhanden. **Pinsel suchen** durchsucht Namen und Quelldateien.
2. Wähle eine Karte, um **Form**, **Körnung** und bei Doppelpinseln die Ressourcen der **zweiten Spitze** zu sehen. Klicke auf ein Ressourcenbild für die Zoomansicht oder auf **PNG** für den Export in Originalgröße. Bei einer Bibliotheksreferenz zeigt FX den Procreate-Ressourcennamen. Auch einen Pinsel ohne eingebettete Form kannst du markieren.
3. Setze Häkchen bei den gewünschten Pinseln. Weitere Dateiimporte ergänzen die Auswahl. Gib unter **Name des neuen Procreate-Sets** einen Namen ein. Wähle einen Eintrag in der Exportreihenfolge und verschiebe ihn mit **↑** oder **↓**.
4. Klicke auf **Set exportieren**. FX prüft die ausgewählten Originalarchive vor dem Speicherdialog. Bei einem Fehler nennt FX den betroffenen Pinsel, seine Quelle und den Grund. Die `.brushset`-Datei enthält die Originaldaten einschließlich Einstellungen, Bibliotheksverweisen, Vorschauen und Doppelpinsel-Daten. Gleichnamige Pinsel erhalten eigene Einträge.

Über **Spitzengalerie** erreichst du die eingebetteten Einzelbilder für Strichvergleich, Stapelexport, eigene FX-Packs und OpenRaster. Mit **Procreate-Pinsel** kehrst du zu deiner Set-Auswahl zurück. Die Windows-Prüfung mit drei Originalquellen ist dokumentiert. Die Import- und Zeichenprüfung auf einem iPad steht noch aus. [Formatprüfung und Abnahme](docs/procreate-formatpruefung.md)

Die Galerie lässt sich nach Namen oder Bildgröße sortieren. Markierungen bleiben beim Suchen, Filtern und Sortieren erhalten. **Bibliothek leeren** führt zurück zur Dropzone und behält die Spitzen in **Eigenes Pack**. Oben wechselst du zwischen hellem und dunklem Atelier sowie über **DE / EN** zwischen Deutsch und Englisch. Die App merkt sich beide Einstellungen.

| Einzel- und Stapelexport | Ausgabe |
| --- | --- |
| PNG und TIFF | Bild mit Transparenz |
| WebP | Verlustfreies Bild mit Transparenz |
| JPEG und BMP | Bild auf weißem Grund |
| GBR | GIMP-Pinselspitze mit Name und Spitzenabstand, als Deckkraftmaske oder in Farbe mit Alpha |

## Eigenes Brush Pack zusammenstellen

Über **Zum Pack hinzufügen** sammelst du die aktuelle Spitze. Mit **Markierte zum Pack** übernimmst du mehrere auf einmal. Öffne weitere Dateien und ergänze deine Auswahl. Im Fenster **Eigenes Pack** kannst du Spitzen umbenennen, verschieben und entfernen. Haben mehrere Einträge dieselben Maße und Pixel, nennt jede Zeile eine andere passende Spitze. Du kannst jedes Preset einzeln auswählen und exportieren.

- **Projekt speichern** legt eine bearbeitbare `.fxbrushpack`-Datei mit den eingebetteten Spitzen in ihrer jeweiligen Größe, ihrer Reihenfolge und den Exportvorgaben an. Über **Projekt öffnen** kannst du sie auch ohne die Quelldateien weiterbearbeiten.
- **Vorschaubogen exportieren** erstellt eine nummerierte PNG-Übersicht mit Namen und Originalgrößen. Für mehr als 60 Spitzen enthält ein ZIP mehrere PNG-Seiten.
- **Pack exportieren** erzeugt die Dateien für andere Programme. Dafür kannst du Format und Auflösung wählen.

![Eigenes Brush Pack im dunklen Atelier mit Hinweisen auf pixelgleiche Spitzen und Schaltflächen zum Speichern und Öffnen des Projekts](docs/screenshots/eigenes-pack.png)

| Pack-Format | Ausgabe |
| --- | --- |
| ZIP | Einzeldateien als PNG, WebP, TIFF, JPEG, BMP oder GBR |
| ABR v2 | Legacy-Pinseldatei für Rastermasken mit Spitzenabstand |
| GIH | GIMP-Pinselgruppe für Masken und Farbspitzen, die beim Zeichnen nacheinander verwendet werden |
| OpenRaster (.ora) | Editierbares Bild mit einer benannten Ebene je Spitze, z. B. für PhotoCraft. Die erste Pack-Spitze liegt oben. |

Für eine Ebenendatei wähle in **Eigenes Pack** unter **Pack-Format** den Eintrag **OpenRaster (.ora)** und anschließend **Pack exportieren**. Die Spitzen liegen zentriert auf einer transparenten Arbeitsfläche. Deren Breite und Höhe richten sich nach den größten Spitzenmaßen bei der gewählten Auflösung. Der Export schneidet transparente Ebenenränder ab und speichert die Position jeder Ebene. In PhotoCraft kannst du die Ebenen einzeln auswählen, ausblenden und verschieben.

## Tastenkürzel

| Kürzel | Aktion |
| --- | --- |
| **Strg+O** | Pinseldatei öffnen |
| **Strg+F** | Pinsel suchen |
| **Strg+S** | Aktuell angezeigte Spitze speichern |
| **Strg+Klick** | Markierung einer Kachel umschalten |
| **Strg+A** in der Galerie | Alle sichtbaren Spitzen markieren |

<details>
<summary>Formatdetails und Größenlimits</summary>

- **ABR-Import.** Liest eingebettete Rasterspitzen aus ABR 1 und 2 sowie ABR 6, 7, 9 und 10 mit den Unterversionen 1 und 2. Unterstützt werden rohe und PackBits-komprimierte Masken mit 1, 8 oder 16 Bit. Für den Bildexport werden 16-Bit-Masken in 8-Bit-Deckkraft umgerechnet. Gemeinsam genutzte Masken erscheinen einmal in der Galerie. ABR 1 und 2 sowie Dateien ohne lesbare Vorgaben öffnen sich weiterhin in der Spitzengalerie. Bei übersprungenen Einträgen zeigt die App Importhinweise.
- **GBR und GIH.** GBR 1 und 2 unterstützen Masken und RGBA-Spitzen. GBR 3 aus CinePaint wird mit Formatkennung 18 in 8-Bit-Deckkraft umgerechnet. GIH-Spitzen werden in der gespeicherten Reihenfolge angezeigt. Beim Einzelexport aus einer GIH bleibt die Position im Dateinamen erkennbar, etwa `002 - Blatt.webp`. Die App schreibt GBR 2 mit bis zu 255 UTF-8-Bytes für den Pinselnamen. Fehlt der Spitzenabstand, verwendet sie 25 Prozent. [GBR-Spezifikation](https://developer.gimp.org/core/standards/gbr/) · [GIH-Spezifikation](https://developer.gimp.org/core/standards/gih/)
- **Auflösung.** Es gelten bis zu 16.384 Pixel pro Kante und 64 MiPixel pro Spitze. Für GBR und GIH sind es höchstens 10.000 Pixel pro Kante. Beim Vergrößern werden Zwischenpixel aus den vorhandenen Daten berechnet. Für dauerhaft geladene Bilddaten gilt beim Import eine Grenze von 512 MiB. ABR-Masken lädt FX bei Bedarf nach.
- **Dateinamen.** Bereits belegte Dateinamen erhalten beim Stapelexport einen nummerierten Zusatz. ZIP-Packs nummerieren die Einträge in der Reihenfolge des Packs.

</details>

## Aus dem Quellcode bauen

Führe den Build im Projektordner mit Windows PowerShell aus. Er verwendet den C#-Compiler des installierten .NET Frameworks und schreibt `dist/FX Brush Viewer.exe`.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Die Tests decken Import, Bildexport, Skalierung, Dropzone, Update-Prüfung und Pack-Export ab. Der WebP-Test verwendet FFmpeg als unabhängigen Decoder.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Abr.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-AbrPresets.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Gimp.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Procreate.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Sut.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Krita.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-KritaExport.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-ImageExport.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Workbench.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Catalog.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Update.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-PortableUpdate.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-BrushPack.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-WebP.ps1
```

Die Procreate-Formatprüfung beschreibt die zwei Einzelpinsel und das Set, mit denen der Import erprobt wurde. [Ergebnisse der Formatprüfung](docs/procreate-formatpruefung.md)

[Roadmap und Abnahmekriterien](docs/roadmap.de.md)

## Lizenz

FX Brush Viewer steht unter der MIT-Lizenz. [Lizenztext](LICENSE)
