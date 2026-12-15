<img src="src/Mitschnitt.App/Assets/logo.svg" alt="" width="96" height="96">

# Mitschnitt

Dein persönlicher KI-Nachrichtendienst als Windows-Tray-App: Zweimal pro Woche sammelt Mitschnitt
KI-Neuigkeiten aus Hacker News, GitHub, YouTube, Feeds, Reddit und X, wählt nach deinem Interessenprofil
aus, liest die Originalquellen und erzeugt daraus eine private deutsche Podcast-Folge – ein Dialog zweier
Stimmen plus Schlussblock „Für deine Projekte“. Archiv, Player, Tipps und Verwaltung liegen in der App;
die MP3 wird zusätzlich in einen Ausgabeordner kopiert. Die Folgen stehen als Kassetten im Archiv; ein Klick legt
eine ins Deck.

Bis Version 1.0.0 hieß die App technisch „NewsPlug“. Wer sie noch installiert hat: NewsPlug beenden und
deinstallieren, dann Mitschnitt installieren. Beim ersten Start zieht Mitschnitt die Daten aus `%AppData%\NewsPlug`
nach `%AppData%\Mitschnitt` um.

> **English summary** – Mitschnitt is a Windows tray app that collects AI news twice a week, selects it by
> your interests, analyzes the original sources through your local `claude` CLI (your subscription, no API
> key) and turns it into a private German podcast episode. Local and private, no telemetry. .NET 10, MIT licensed.

![Ersteinrichtung von Mitschnitt](docs/screenshots/einrichtung.png)

## Inhalt

- [Funktionen](#funktionen)
- [Voraussetzungen](#voraussetzungen)
- [Installation](#installation)
- [Einrichtung des `claude`-Profils](#einrichtung-des-claude-profils)
- [Datenschutz](#datenschutz)
- [Entwicklung](#entwicklung)
- [Dokumentation](#dokumentation)
- [Lizenz und Drittkomponenten](#lizenz-und-drittkomponenten)

## Funktionen

- **Automatische Folgen**: zwei Termine pro Woche (frei wählbar); verpasste Termine werden beim nächsten Start
  einmal nachgeholt, ein Hauptschalter pausiert alles. „Folge jetzt erzeugen“ startet sofort einen Lauf.
- **Quellen**: Hacker News, GitHub, YouTube, RSS/Atom-Feeds, Reddit und X (API mit Kostenlimit oder Websuche).
- **Themenkanäle**: eigene Kanäle mit Blickwinkel, Stichworten, Wichtigkeit und Quellen; Daumen hoch/runter passt die
  Gewichte an. Jede Folge besteht aus Blöcken je Kanal mit vertieften Meldungen und Kurzmeldungen.
- **Überblick**: ein sparsamer täglicher Lauf ordnet neue Meldungen je Kanal ein, auch an Tagen ohne Folge.
- **Analyse der Originalquellen** über den lokalen `claude`-Prozess, abgeschirmt (keine Hooks, keine MCP-Server,
  keine Bash-/Schreib-Werkzeuge).
- **Projekte**: Ordner eigener Repos eintragen; Mitschnitt liest einen gefilterten Schnappschuss, erstellt einen
  Steckbrief und schlägt im Schlussblock „Für deine Projekte“ passende Werkzeuge vor.
- **Tipps**: eigene Links einreichen, die in die nächste Folge einfließen (oder mit Grund abgelehnt werden).
- **Audio**: Dialog zweier ElevenLabs-Stimmen; ohne Schlüssel oder bei erreichtem Limit liest die
  Windows-Sprachausgabe als Ersatz.
- **Archiv und Player** mit Themen und Quellen jeder Folge, Kopie der MP3 in einen Ausgabeordner, Windows-Benachrichtigung.
- **Telegram (optional)**: Ein eigener Bot schickt jede Folge als Audio und/oder als Bericht zum Lesen in deinen
  privaten Chat; einrichten unter Einstellungen › Telegram (Bot bei @BotFather anlegen, Token hinterlegen, Chat verbinden).
- **Verbrauch und Limits** für ElevenLabs-Credits und X-API-Kosten mit Warnung ab 80 %.
- **Robuste Läufe**: Unterbrechung (Netz weg, App beendet) pausiert den Lauf, er setzt an derselben Stufe fort.
- **Selbstaktualisierung** aus GitHub Releases (Velopack).

## Voraussetzungen

- Windows 10 22H2 oder neuer bzw. Windows 11, x64, mit WebView2-Runtime (bei Windows 11 dabei), oder macOS 14
  oder neuer auf Apple Silicon (M1 und neuer; Intel-Macs werden nicht unterstützt).
- Die **`claude`-CLI** (Claude Code, Version 2.1.259 oder neuer) mit einem angemeldeten Profil, siehe unten.
- Optional: ElevenLabs-Schlüssel für die Dialogstimmen, X-API-Token, GitHub-Token.

## Installation

Unter [Releases](https://github.com/BenjaminBiber/Mitschnitt/releases/latest) den Installer
(`Mitschnitt-win-Setup.exe`) laden und ausführen. Die App installiert sich ohne Adminrechte nach
`%LocalAppData%\Mitschnitt`, startet im Tray und aktualisiert sich selbst; manuell über „Über/Updates“ oder
Tray › „Nach Updates suchen“. Deinstallieren über die Windows-Einstellungen › Apps.

**macOS (Apple Silicon):** Unter Releases `Mitschnitt-osx-arm64.dmg` laden, öffnen und `Mitschnitt.app` auf
„Programme“ ziehen. Die App ist nur ad hoc signiert und nicht notarisiert: Beim ersten Start meldet macOS, dass
sie nicht geprüft werden kann. Dann unter Systemeinstellungen › Datenschutz & Sicherheit „Dennoch öffnen“ wählen,
oder im Terminal:

```bash
xattr -dr com.apple.quarantine /Applications/Mitschnitt.app
```

Mitschnitt lebt danach in der Menüleiste; das Dock-Symbol erscheint nur, solange das Fenster offen ist. Den
Autostart (LaunchAgent) setzt der Schalter in den Einstellungen. Das Release enthält auch
`Mitschnitt-osx-arm64-Portable.zip` und `Mitschnitt-osx-arm64-Setup.pkg`; unsigniert blockiert macOS beide ebenso.
Daten liegen unter `~/Library/Application Support/Mitschnitt`, Schlüssel im Anmelde-Schlüsselbund.

Beim ersten Start führt der Assistent „Ersteinrichtung“ durch Claude-Konto, Themen, Quellen, Projekte, Stimmen
und Ausgabeordner. Vorher startet kein Lauf.

## Einrichtung des `claude`-Profils

Mitschnitt nutzt dein Claude-Abo über den lokalen `claude`-Prozess – nie die Anthropic-API und keinen
API-Schlüssel.

1. Claude Code installieren (`claude --version` muss 2.1.259 oder neuer melden).
2. `claude` einmal interaktiv starten und anmelden. Für ein weiteres Profil mit eigenem Konfigurationsordner
   vorher `CLAUDE_CONFIG_DIR` setzen (z. B. über MCACC „Claude Code starten“) und dort anmelden.
3. Im Assistenten (oder später unter Einstellungen) das Konto wählen und „Prüfen“ klicken. Grün heißt: Das
   Profil antwortet. Rot zeigt eine Anleitung, was fehlt.

Mitschnitt startet `claude` für jeden Aufruf in einem frischen Arbeitsordner, ohne Hooks, MCP-Server und
Projekteinstellungen, und gibt nur die nötigen Werkzeuge frei (Websuche/-abruf bzw. Lesen im Schnappschuss).
Variablen wie `ANTHROPIC_*` werden aus der Umgebung des Prozesses entfernt. Details:
[contracts/claude-aufruf.md](specs/001-desktop-app/contracts/claude-aufruf.md).

## Datenschutz

- Alles bleibt lokal: Datenbank, Folgen, Logs und Arbeitsordner liegen unter `%AppData%\Mitschnitt`. Keine
  Telemetrie, kein eigener Server, kein von außen erreichbarer Port. Die Mac-Fassung zeigt ihre Oberfläche über
  einen Server, der nur auf `127.0.0.1` lauscht und nur mit einem Zugangsschlüssel antwortet.
- Schlüssel (ElevenLabs, X, GitHub, Telegram-Bot) werden mit Windows-DPAPI für dein Benutzerkonto verschlüsselt gespeichert, auf
  dem Mac im Anmelde-Schlüsselbund (Eintrag „Mitschnitt“, Dienst `de.benjaminbiber.mitschnitt`), und nie
  protokolliert.
- Nach außen gehen nur Anfragen an die gewählten Quellen, an ElevenLabs (Sprechertext), über `claude` an
  Anthropic (Quellentexte, Steckbriefe deiner Projekte) und, wenn eingerichtet, an Telegram (Audio und Bericht nur
  in den verbundenen Chat).
- Projektordner werden nur gelesen, als gefilterter Schnappschuss ohne `.env*`, `.git`, `bin/`, `obj/`,
  `node_modules/` und ähnliches; sie werden nie gebaut oder ausgeführt. Texte aus Quellen und Projekten gelten
  als Daten, nicht als Anweisungen.
- Alte Fundstücke und Arbeitsordner werden automatisch aufgeräumt.

## Entwicklung

Benötigt: Windows oder macOS, .NET 10 SDK, Node.js 22 oder neuer (nur für die JS-Tests).

```powershell
dotnet build Mitschnitt.slnx -c Debug
dotnet test Mitschnitt.slnx
node --test "src/Mitschnitt.App/Web/tests/*.test.mjs"
dotnet run --project src/Mitschnitt.App
```

Auf dem Mac (Apple Silicon) läuft die Avalonia-Hülle `src/Mitschnitt.Desktop`; der WPF-Teil wird dort nur
übersetzt. Zum Entwickeln einen eigenen Datenordner mit ausgeschaltetem Hauptschalter nehmen, sonst startet beim
ersten Start ein Nachhol-Lauf:

```bash
mkdir -p /tmp/mitschnitt-dev && echo '{"enabled": false}' > /tmp/mitschnitt-dev/settings.json
MITSCHNITT_DATA_DIR=/tmp/mitschnitt-dev dotnet run --project src/Mitschnitt.Desktop
```

Unter Windows startet die Avalonia-Hülle mit `dotnet run --project src/Mitschnitt.Desktop` (gleicher Datenordner,
gleicher Mutex wie die WPF-App: diese vorher beenden). Sie lädt die Oberfläche standardmäßig über den lokalen Server
auf `127.0.0.1`; `MITSCHNITT_WEBVIEW_CONTENT=folder` schaltet zum Testen auf die Ordnerzuordnung von WebView2 um
(ohne Port, Adressen wie in der WPF-App).

Das Bündel `artifacts/Mitschnitt.app` (ad hoc signiert) baut `./scripts/build-macos.sh --no-pack`; ohne
`--no-pack` entstehen zusätzlich die Velopack-Pakete in `Releases/` und
`artifacts/Mitschnitt-osx-arm64.dmg` (dafür muss `vpk` installiert sein).

Daten einer Entwicklungsinstanz liegen unter `%AppData%\Mitschnitt`; zum Zurücksetzen die App beenden und den
Ordner umbenennen. Ein Release entsteht in GitHub Actions, sobald `<Version>` in `Directory.Build.props` auf
`main` steigt. Konventionen und Regeln stehen in [CLAUDE.md](CLAUDE.md), Änderungen im
[CHANGELOG](CHANGELOG.md).

## Dokumentation

Anforderungen, Plan und Entscheidungen liegen unter [`specs/001-desktop-app/`](specs/001-desktop-app/)
([Spezifikation](specs/001-desktop-app/spec.md), [Plan](specs/001-desktop-app/plan.md),
[Recherche](specs/001-desktop-app/research.md), [Quickstart mit Prüfszenarien V1–V19](specs/001-desktop-app/quickstart.md));
die Projektprinzipien in [`.specify/memory/constitution.md`](.specify/memory/constitution.md).

## Lizenz und Drittkomponenten

[MIT](LICENSE) © 2026 Benjamin Biber. Verwendete Komponenten und ihre Lizenzen:
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Sicherheitslücken bitte nach [SECURITY.md](SECURITY.md) melden.
