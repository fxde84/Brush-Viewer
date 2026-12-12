# Projektregeln für Git, GitHub und Builds

[English](docs/project-rules.en.md) · **Deutsch**

Diese Regeln gelten für alle Änderungen am Projekt, auch für Dokumentation und Tests. `main` bezeichnet den Hauptzweig. Hat ein bestehendes Projekt einen anders benannten Standardzweig, gelten die Regeln für diesen Zweig.

## Projekt einrichten oder übernehmen

- Lies zu Beginn eines Chats die Projektanweisungen und die vorhandene Übergabe. Kläre aus diesen Unterlagen den Auftrag, die Abnahmekriterien und die passenden Testbefehle.
- Prüfe, ob der Projektordner bereits ein Git-Repository ist und welches GitHub-Repository als Remote eingetragen ist. Verwende das zugehörige Repository weiter. Bei einem neuen Projekt initialisiere Git, lege eine kurze `README.md` und eine passende `.gitignore` an und verwende für das neue GitHub-Repository zunächst private Sichtbarkeit.
- Bei einem leeren Repository lege zuerst den Hauptzweig mit einem initialen Commit an. Richte danach den Schutz für diesen Zweig ein. Jede weitere Änderung gelangt über einen Pull Request (PR) auf den Hauptzweig.
- Prüfe bei der Übernahme eines laufenden Projekts die tatsächlichen GitHub-Regeln und die vorhandenen Workflows. Erhalte strengere bestehende Freigaben, bis Flo eine Änderung bestätigt. Falls ein Schutz technisch nicht verfügbar ist, halte fest, welche Regel nur durch den vereinbarten Arbeitsablauf eingehalten wird.

## Auf einem Arbeitszweig entwickeln

- Prüfe vor Änderungen und erneut vor dem Merge den lokalen Status, die belegten Arbeitskopien und Zweige. Hole den aktuellen Stand von GitHub. Beginne neue Aufgaben auf einem eigenen, aussagekräftig benannten Arbeitszweig vom aktuellen Hauptzweig.
- Benenne neue Arbeitszweige nach ihrem Zweck. Verwende `funktion/<thema>` für Funktionen, `fix/<thema>` für Korrekturen und `doku/<thema>` für Dokumentation. Wähle kurze Themen in Kleinbuchstaben mit Bindestrichen. Halte die auf GitHub sichtbaren Namen und Pfade frei von Assistentennamen. Das gilt auch für PR-Titel, neue Datei- und Ordnerpfade sowie die Namen von Build-Artefakten.
- Verwende bei parallelen Chats pro Aufgabe einen eigenen Zweig, eine eigene Arbeitskopie (Git-Worktree) und bei kompilierten Projekten einen getrennten Build-Ordner. Führe Beiträge anderer Chats über Git zusammen. Erhalte fremde lokale Änderungen.
- Fasse zusammengehörige Änderungen in nachvollziehbaren Commits zusammen. Versioniere Quellcode, Dokumentation und reproduzierbare Testdaten. Schließe Zugangsdaten, private Nutzerdaten und generierte Build-Ausgaben über die `.gitignore` aus.
- Führe die lokalen Kurztests und die zur Änderung passenden Integrationstests aus. Pushe den fertigen Stand auf den zugehörigen Arbeitszweig auf GitHub. Fehlt der Schreibzugriff, sichere die Arbeit in lokalen Commits und nenne den ausstehenden Push.

## Pull Request und Merge

- Für den Hauptzweig gilt auf GitHub die PR-Pflicht mit **0 erforderlichen Review-Freigaben**. Sperre Force-Pushes und das Löschen dieses Zweigs. Die Arbeit kann lokal und auf dem Arbeitszweig fortgesetzt werden, während Flo über den PR entscheidet.
- Erkläre Flo kurz, was sich im konkreten PR prüfen lässt, und frage vor dem Öffnen nach seiner Bestätigung. Das gilt auch für Entwürfe. Ein „Ja“ genügt. Hat Flo den PR bereits ausdrücklich beauftragt, öffne ihn direkt.
- Ein „Ja, öffne den PR“ gibt das Öffnen frei. Bei „Prüfe und merge, wenn alles passt“ führe auch den Merge aus. Prüfe dafür den aktuellen Diff, die Testergebnisse, offene Review-Punkte und die Zusammenführbarkeit. Hat sich der geprüfte Stand geändert, teste die betroffenen Teile erneut.
- Prüfe nach dem Merge den Commit auf GitHub. Aktualisiere den lokalen Hauptzweig per Fast-Forward (`git pull --ff-only`), soweit der lokale Arbeitsstand dies zulässt. Nenne Flo den PR und den übernommenen Commit.

## Build, Download und Veröffentlichung

- Der vollständige GitHub-Build startet ausschließlich manuell über `workflow_dispatch`. Verwende dafür **Actions → Build und Abnahme → Run workflow** oder den entsprechenden Workflow des Projekts. Wähle den gewünschten Zweig. Für eine Abnahme nach dem Merge wähle den Hauptzweig und prüfe den Commit des gestarteten Laufs.
- Ist die Abnahme beauftragt, begleite den Lauf bis zum Ende. Melde das Ergebnis je unterstützter Plattform, etwa für Windows und Linux. Verlinke bei Fehlern den betroffenen Job und nenne den fehlgeschlagenen Schritt.
- Wird eine getestete Programmdatei angefordert, verwende das Build-Artefakt des erfolgreichen Laufs für den gewünschten Commit und die richtige Plattform. Beim Ersetzen einer lokalen Installation oder einer EXE hinter einer Verknüpfung prüfe den Zielpfad, sichere die Vorgängerversion und vergleiche die installierte Datei per SHA-256 mit der Datei aus dem Artefakt.
- Hole Flos ausdrückliche Freigabe ein, bevor du ein Repository öffentlich schaltest oder einen Release mit Downloads veröffentlichst.

## Roadmap für FX Brush Viewer

- Lies zu Beginn jedes Chats die [aktuelle Roadmap](docs/roadmap.de.md) zusammen mit der Übergabe. Gleiche den Stand mit dem aktuellen Hauptzweig und laufenden Arbeiten ab. Nenne in Technik-Übergaben den aktuellen Schritt, die offenen Abnahmen und den nächsten Schritt.
- Halte dich bei der Weiterentwicklung an die Reihenfolge und Abnahmekriterien der Roadmap. Bei Abweichungen zu älteren Übergaben gilt die aktuelle Roadmap. Flos ausdrückliche Änderungen haben Vorrang. Die Planung allein erteilt keine Freigabe für weitere Aufträge, PRs, Merges oder Releases.
- Aktualisiere bei geänderter Planung oder geändertem Meilensteinstatus beide Sprachfassungen der Roadmap zusammen. Unterscheide Umsetzung, bestandene Prüfungen und offene Abnahmen. Halte die Reihenfolge zentral in der Roadmap fest.

## Projektspezifische Anweisungen für FX Brush Viewer

- Dieses Projekt ist die portable Windows-App **FX Brush Viewer** mit WPF und .NET Framework 4.8. Das zugehörige Repository ist `fxde84/Brush-Viewer` mit dem Hauptzweig `main`. Es wurde von Flo bereits öffentlich freigegeben und verwendet die MIT-Lizenz.
- Baue unter Windows im jeweiligen Arbeitsbaum mit `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`. Das Skript schreibt `dist/FX Brush Viewer.exe`. Die Tests unter `tests/Test-*.ps1` verwenden die neu gebaute EXE oder kompilieren die betroffenen Leser direkt. Die konkreten Testbefehle stehen im [deutschen README](README.de.md#aus-dem-quellcode-bauen). Der WebP-Test benötigt FFmpeg.
- Der vollständige Workflow heißt **Build und Abnahme** (`.github/workflows/build-abnahme.yml`). Er baut und testet den gewählten Commit unter Windows. Sein Artefakt enthält `FX-Brush-Viewer.exe`, `LICENSE.txt` und `SHA256SUMS.txt`. Nimm für neue GitHub-Releases die geprüfte EXE aus dem passenden Lauf.
- `dist/` enthält lokale Build-Ausgaben und ist von Git ausgeschlossen. Stelle geprüfte Windows-EXEs über das Actions-Artefakt des passenden Commits und über ausdrücklich freigegebene GitHub-Releases bereit.
- Pflege das Haupt-README auf Englisch und die vollständige deutsche Fassung in `README.de.md`. Verlinke beide miteinander. Stelle Release-Beschreibungen und öffentliche Projektdokumentation auf Englisch und Deutsch bereit.
- Halte `website-karte.json` im Hauptordner auf Deutsch und auf dem Stand des veröffentlichten Tools. Aktualisiere sie bei Änderungen an Funktionen, Bedienung, Voraussetzungen, Screenshots oder Release-Dateinamen im selben Commit oder spätestens vor dem Release. Prüfe vor jedem Release gültiges UTF-8-JSON mit zwei Leerzeichen Einrückung, alle Pflichtfelder (`name`, `kategorie`, `kurz`, `text`, `funktionen`, `downloads`), höchstens 180 Zeichen für `kurz`, genau einen Hauptdownload, genau einen Upload-Treffer pro Downloadmuster (`*` steht für die Versionsnummer) und alle Screenshot-Pfade einschließlich Groß- und Kleinschreibung. Prüfsummen und Lizenzdateien bleiben aus der Downloadliste.
