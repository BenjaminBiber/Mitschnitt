# Changelog

Alle nennenswerten Änderungen an diesem Projekt stehen in dieser Datei.

Das Format folgt [Keep a Changelog](https://keepachangelog.com/de/1.1.0/),
die Versionsnummern folgen [Semantic Versioning](https://semver.org/lang/de/).

## [Unreleased]

## [1.2.0] - 2026-12-15

### Added

- Themenkanäle: KI, Tech und Landwirtschaft sind jetzt Vorlagen für eigene Kanäle mit Name, Blickwinkel, Stichworten,
  Wichtigkeit und Schwellen. Bestehende Bereiche, Kacheln, Gewichte und Wichtigkeiten werden übernommen.
- Überblick: Eine eigene Ansicht zeigt je Kanal die neuesten Meldungen mit Satz, Quellen, Datum und Link. Ein eigener
  Lauf hält sie aktuell (Standard täglich 5:00 Uhr, abschaltbar, mit Obergrenze je Tag).
- Quellen lassen sich Kanälen zuordnen; die Quellen-Ansicht zeigt die Abdeckung je Kanal. Je Kanal ist ein Suchauftrag
  über die Websuche möglich.
- Quellenvorschläge aus einem Themenkatalog und von Claude; private Feeds für bezahlte Newsletter.
- Sperrliste für Quellen, auch direkt an einem Thema der Folge.
- Hintergrund mit Belegen je Thema; das Skript beantwortet Rückfragen damit.
- Daumen runter mit freiwilligem Grund.
- Kassettenansicht: Unter Einstellungen › Allgemein lässt sich von 3D auf flache 2D-Kassetten umstellen, falls die
  Leistung des Rechners nicht reicht.
- Bandsalat im Deck bei Folgen ohne Audio; Spulen der Material-Ansicht als echter Bandwickel.
- macOS: Das Release enthält ein DMG für Apple Silicon (`Mitschnitt-osx-arm64.dmg`).

### Changed

- Folgen bestehen aus Blöcken je Kanal mit vertieften Meldungen und Kurzmeldungen.
- Nicht gewählte Themen früherer Läufe werden nachgeholt.
- Der Verbrauch wird nach Podcast- und Überblicks-Läufen getrennt gezeigt.

### Fixed

- Wiederholte Beiträge werden vor der Vertonung aus dem Skript entfernt; vertonte Abschnitte werden nur bei passender
  Prüfsumme wiederverwendet.
- Feeds lesen den Zeichensatz aus der XML-Deklaration; bei toter IPv6-Adresse weicht die Verbindung auf IPv4 aus.
- Die Seitenbeobachtung liefert keine Navigationslinks mehr als Fundstücke.

## [1.1.0] - 2026-12-14

### Added

- Telegram: Einen eigenen Bot verbinden und Folgen automatisch nach dem Lauf oder auf Wunsch zusenden lassen; eine
  Anleitung in fünf Schritten führt durch die Einrichtung.
- Kassette und Kassettenspieler als 3D-Modell: Deck, Schaustück und die Standbilder der Liste. Die Kassette fliegt
  beim Einlegen, Auswerfen und Wechseln, ohne Klappe, Gehäuse oder eine zweite Kassette zu durchdringen.
- Schalter „Material-Ansicht“: Statt der Tintenzeichnung zeigen Kassette und Spieler Werkstoffe mit Licht, Schatten,
  Spiegelung und klaren Scheiben, gerundeten Kanten, versenkten Schrauben und fotografierten Oberflächen mit
  Kratzern und Fingerabdrücken. Beim Einschalten füllt sich das Modell von unten wie mit einer Flüssigkeit.

- Mitschnitt für macOS (Apple Silicon) mit der neuen Avalonia-Hülle `Mitschnitt.Desktop`: gleiche Oberfläche,
  Symbol in der Menüleiste, Schlüssel im Schlüsselbund, Autostart als LaunchAgent, ad hoc signiertes Bündel.
- Die Avalonia-Hülle läuft auch unter Windows (Toast-Benachrichtigungen, gleicher Datenordner, gleiche Schlüssel).
  Ausgeliefert wird unter Windows weiter die WPF-App, bis die neue Hülle dort geprüft ist.
- Themenbereiche: Neben KI gibt es die Bereiche Tech und Landwirtschaft mit je zwölf Themenkacheln. Eigene Themen
  lassen sich einem Bereich zuordnen. Bestehende Installationen bekommen die neuen Kacheln beim nächsten Start, keine
  davon ist ausgewählt.
- Quellen-Pakete: Jeder Bereich bringt empfohlene Quellen mit, die ein Knopf unter Themen einträgt. Vorhandene
  Quellen bleiben unverändert.
- Stimmen: Sprecher A und B lassen sich aus den Stimmen des eigenen ElevenLabs-Kontos auswählen; die Voice-ID bleibt
  direkt eintragbar.

### Fixed

- Läufe erzeugen wieder Folgen: Die App führte nur die Vorprüfung aus und meldete den Lauf danach als erfolgreich, weil
  die übrigen Schritte nicht eingehängt waren. Ebenso fehlten Zeitplan, Fortsetzung offener Läufe beim Start und die
  Aktualisierung der Projekt-Steckbriefe; alle drei laufen jetzt als Hintergrunddienste.
- Die Kontoprüfung nennt bei zu altem Claude Code die nötige Mindestversion 2.1.259 und den Befehl zum Aktualisieren,
  statt mit „unknown option '--restricted'“ zu scheitern (#1).

### Changed

- Einstellungen in drei Spalten mit Bereichen, Kurzfassungen und einer Speichern-Leiste.
- Die Prompts für Vorfilter, Analyse und Skript nennen kein Fachgebiet mehr. Worum es in einer Folge geht, bestimmt
  das Hörerprofil aus den gewählten Bereichen und Themen.
- Die App heißt jetzt „Mitschnitt“: Fenstertitel, Tray, Meldungen, Texte der Oberfläche, MP3-Dateiname
  (`Mitschnitt YYYY-MM-DD – Titel.mp3`) und Interpret im ID3-Tag.
- Auch technisch heißt alles „Mitschnitt“: Programmdatei `Mitschnitt.exe`, Installer `Mitschnitt-win-Setup.exe`,
  Datenordner `%AppData%\Mitschnitt`, Datenbank `mitschnitt.db`, Autostart-Eintrag, Paket-ID, Projekte und Namespaces.
  Beim ersten Start übernimmt die App den Datenordner `%AppData%\NewsPlug` samt Datenbank und entfernt den alten
  Autostart-Eintrag. Gespeicherte Schlüssel bleiben lesbar.
- **Neu installieren nötig**: Wegen der neuen Paket-ID aktualisiert sich ein installiertes NewsPlug nicht von selbst
  auf Mitschnitt. NewsPlug beenden und deinstallieren, dann `Mitschnitt-win-Setup.exe` installieren.
- Das Repository heißt jetzt `BenjaminBiber/Mitschnitt`; Update-Quelle und Verweise zeigen auf die neue Adresse,
  die alte leitet GitHub weiter.
- Neue Gestaltung nach dem Mitschnitt-Entwurf: Schrift Archivo, Papier/Tinte/Orange, Kopfleiste mit Bereichen,
  Statuszeile am unteren Rand.
- Folgen als Kassetten-Archiv: Ein Klick legt die Kassette ins Deck; das Deck spielt die Folge ab, spult über
  Tasten, Bandlineal oder gedrehte Spulen und klappt beim Lesen zusammen.
- Lauf-Ansicht: Bei den Sammelschritten steht statt `source:<id>` das Zeichen des Anbieters (Hacker News, GitHub,
  YouTube, Feed, Seite, Reddit, X) mit dem Namen der Quelle.
- Eigenes Logo statt Platzhalter: orange Bandspule mit weißer Nabe auf transparentem Grund (ohne schwarze Kachel)
  für Programmdatei, Fenster, Installer, Tray und macOS-Symbol; der Tray zeigt Lauf aktiv und Fehler mit einer Marke
  rechts unten, abgeschaltet in Grau.

## [1.0.0] - 2026-12-10

Erste vollständige Version: README mit Funktionen, Installation, `claude`-Profil und Datenschutz; Quickstart-Durchlauf V1–V19 dokumentiert.

### Added

- Spec-Kit, Constitution und Spezifikation `001-desktop-app`.
- Repository-Grundgerüst: Solution, zentrale Paketversionen, Build-Einstellungen, `.editorconfig`.
- Repo-Dokumente: `CLAUDE.md`, `README.md`, `LICENSE` (MIT), `SECURITY.md`, `CHANGELOG.md`,
  `THIRD-PARTY-NOTICES.md`.
- CI: `build.yml` (Build, `dotnet test`, `node --test`) und `release.yml` (Velopack-Release, sobald `<Version>`
  auf `main` steigt).
- Auto-Update: `UpdateService` (Velopack, GitHub Releases) und Reiter „Über/Updates“ mit Version, „Nach Updates
  suchen“ und „Installieren und neu starten“; Tray „Nach Updates suchen“ startet die Suche.
