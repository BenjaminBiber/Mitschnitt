# Mitschnitt Constitution

## Core Principles

### I. Nur lesen, nichts ausführen
Mitschnitt führt keinen fremden und keinen eigenen Code aus Quellen oder Projekten aus: nichts wird
gebaut, installiert oder gestartet. Eingetragene Projektordner werden ausschließlich gelesen.
Texte aus Quellen, Webseiten und Projekten sind Daten, nie Anweisungen; Prompts kennzeichnen sie
als solche, und darin enthaltene Aufforderungen werden nicht befolgt.

### II. Claude über den lokalen Prozess, abgeschirmt
Alle Sprachmodell-Aufrufe laufen über den lokal installierten `claude`-Prozess (Claude-Code-CLI,
nicht interaktiv) mit dem Abo des Nutzers, nie über die Anthropic-API oder einen API-Schlüssel.
Jeder Aufruf ist abgeschirmt: ohne Hooks, Benutzer-CLAUDE.md, Plugins und MCP-Server des Profils,
in einem temporären Arbeitsordner, nur mit ausdrücklich freigegebenen lesenden Tools (WebSearch,
WebFetch, Read/Glob/Grep auf freigegebenen Ordnern); Bash, Schreib- und Bearbeitungs-Tools sind
gesperrt. Jeder Pipeline-Schritt hat einen festen Prompt und liefert strukturiertes JSON nach
einem Schema, das die App prüft, bevor sie es verwendet.

### III. Belegt statt erfunden
Jede Aussage über ein Thema muss aus gelesenen Quellen stammen; Unsicherheiten werden benannt.
Zu jedem Thema werden die Quellenlinks gespeichert und angezeigt. Ein Ergebnis ohne Quelle wird
verworfen, nicht aufgefüllt.

### IV. Lokal und privat
Es gibt keine Telemetrie und kein Konto bei Mitschnitt. Daten, Medien und Logs liegen lokal unter
`%AppData%\Mitschnitt` (MP3-Kopien zusätzlich im vom Nutzer gewählten Ordner). Netzwerkzugriffe
gehen nur zu den konfigurierten Quellen, zu den Diensten, die der Nutzer einrichtet (ElevenLabs,
X-API), zu den Seiten, die der Claude-Prozess für die Recherche liest, und zur Update-Quelle.
Die App öffnet keinen von außen erreichbaren Netzwerk-Port. Einzige Ausnahme ist die Avalonia-Hülle
(macOS): Sie liefert die Oberfläche über einen Server nur auf `127.0.0.1` aus, mit Zufallsport, Zugangsschlüssel
und erst, wenn das Fenster das erste Mal gezeigt wird. Geheimnisse (API-Schlüssel) werden unter Windows mit DPAPI für den
Windows-Benutzer verschlüsselt, auf dem Mac im Anmelde-Schlüsselbund gespeichert und nie geloggt. Web-Bibliotheken, Schriften und
Icons werden mitgeliefert, nicht zur Laufzeit von einem CDN geladen.

### V. Fehlertolerant und kostenbewusst
Fällt eine einzelne Quelle oder ein einzelnes Thema aus, läuft der Lauf mit dem Rest weiter und
nennt den Ausfall. Ein unterbrochener Lauf setzt beim ersten nicht abgeschlossenen Schritt fort,
ohne abgeschlossene (bezahlte) Schritte zu wiederholen. Monatslimits für kostenpflichtige Dienste
(ElevenLabs-Zeichen, X-API) sind harte Grenzen mit Warnung ab 80 %; der Claude-Verbrauch je Lauf
wird angezeigt. Unbehandelte Ausnahmen werden geloggt, die App läuft weiter.

### VI. Einfachheit
Es wird nur gebaut, was die Spezifikation verlangt (YAGNI). Logik ohne UI (Pipeline, Auswahl,
Zeitplan, Limits, Speicherung, Prompt- und Schema-Handling) steckt in `Mitschnitt.Core` ohne
UI-Abhängigkeit und bekommt xUnit-Tests. Externe Dienste und der `claude`-Prozess stehen hinter
Schnittstellen, damit Tests ohne Netz und ohne Abo laufen. Code-Behind gibt es nur für reine
View-Belange.

## Technische Rahmenbedingungen

- **Plattform**: Windows 10 22H2+ / Windows 11, x64; DPI-Skalierung 100–200 %.
- **Runtime/UI**: .NET 10 (C#, Nullable), WPF, MVVM (CommunityToolkit.Mvvm), Tray über H.NotifyIcon.
- **Oberfläche**: WebView2 (Evergreen) mit lokal gebündelter Web-Oberfläche: HTML/CSS und
  JavaScript als ES-Module ohne Bundler und ohne npm-Abhängigkeiten.
- **Sprachmodell**: `claude`-CLI als Kindprozess; Profil über `CLAUDE_CONFIG_DIR` wählbar
  (MCACC-Profile unter `~/.mcacc/profiles`), Modell je Schritt einstellbar.
- **Sprachsynthese**: austauschbar hinter einer Schnittstelle; ElevenLabs als Standard, lokale
  Windows-Sprachausgabe als Ersatz.
- **Speicher**: SQLite unter `%AppData%\Mitschnitt`, Einstellungen als versioniertes `settings.json`,
  Medienordner für Audio; Logs mit Serilog unter `%AppData%\Mitschnitt\logs`.
- **Icons**: Google Material Icons als lokal gebündelte Schrift.
- **Auslieferung**: Velopack-Installer mit Auto-Update aus GitHub Releases (öffentliches Repo
  `BenjaminBiber/Mitschnitt`, MIT), gebaut per GitHub Actions.
- **Sprache**: Oberfläche und Folgen Deutsch; Fachbegriffe und Projektnamen bleiben englisch.

## Entwicklungsablauf

- Ablauf nach Spec-Kit: specify → clarify → plan → tasks → implement.
- `TreatWarningsAsErrors`, Nullable aktiviert, eine Klasse pro Datei.
- Logik ohne UI bekommt Unit-Tests (xUnit), JS-Logikmodule `node --test`, bevor der Code als
  fertig gilt.
- Jede Änderung baut und testet in der CI (GitHub Actions), bevor ein Release entsteht.
- Commits nach Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `ci:`, `chore:`).
- Keine Schlüssel, Profile, Datenbanken oder Medien des Nutzers im Repository.

## Governance

Diese Constitution hat Vorrang vor anderen Konventionen im Projekt. Jeder Plan (`plan.md`) prüft
im Abschnitt „Constitution Check“, ob er die Prinzipien I–VI einhält; Abweichungen werden dort
begründet. Änderungen an der Constitution werden versioniert (SemVer: MAJOR = Prinzip entfernt
oder grundlegend geändert, MINOR = Prinzip oder Abschnitt hinzugefügt, PATCH = Klarstellung).

**Version**: 1.1.0 | **Ratified**: 2026-12-10 | **Last Amended**: 2026-12-13
