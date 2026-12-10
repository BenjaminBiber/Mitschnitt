# NewsPlug

Dein persönlicher KI-Nachrichtendienst als Windows-Tray-App: Zweimal pro Woche sammelt NewsPlug
KI-Neuigkeiten aus Hacker News, GitHub, YouTube, Feeds, Reddit und X, wählt nach deinem Interessenprofil
aus, liest die Originalquellen und erzeugt daraus eine private deutsche Podcast-Folge – ein Dialog zweier
Stimmen plus Schlussblock „Für deine Projekte“. Archiv, Player, Tipps und Verwaltung liegen in der App;
die MP3 wird zusätzlich in einen Ausgabeordner kopiert.

> **Stand:** in Entwicklung (Version 0.1.0). Es gibt noch kein Release; Installation und Bedienung
> werden mit den ersten Funktionen ergänzt.

> **English summary** – NewsPlug is a Windows tray app that collects AI news twice a week, selects it by
> your interests, analyzes the original sources through your local `claude` CLI (your subscription, no API
> key) and turns it into a private German podcast episode. Local and private, no telemetry. .NET 10, MIT licensed.

## Inhalt

- [Voraussetzungen](#voraussetzungen)
- [Installation](#installation)
- [Entwicklung](#entwicklung)
- [Dokumentation](#dokumentation)
- [Lizenz und Drittkomponenten](#lizenz-und-drittkomponenten)

## Voraussetzungen

- Windows 10 22H2 oder neuer bzw. Windows 11, x64, mit WebView2-Runtime (bei Windows 11 dabei).
- Die **`claude`-CLI** (Claude Code, Version 2.1 oder neuer), im gewünschten Profil angemeldet: `claude` einmal
  interaktiv starten und anmelden. NewsPlug nutzt dein Abo über den lokalen `claude`-Prozess, nie die
  Anthropic-API und keinen API-Schlüssel.
- Optional: ElevenLabs-Schlüssel für die Dialogstimmen (sonst liest die Windows-Sprachausgabe als Ersatz),
  X-API-Token, GitHub-Token.

## Installation

Noch kein Release. Sobald eines vorliegt: unter [Releases](https://github.com/BenjaminBiber/NewsPlug/releases/latest)
den Installer laden und ausführen; die App installiert sich ohne Adminrechte und aktualisiert sich selbst
aus GitHub Releases.

## Entwicklung

Benötigt: Windows, .NET 10 SDK, Node.js 22 oder neuer (nur für die JS-Tests).

```powershell
dotnet build NewsPlug.slnx -c Debug
dotnet test NewsPlug.slnx
node --test "src/NewsPlug.App/Web/tests/*.test.mjs"
dotnet run --project src/NewsPlug.App
```

Daten einer Entwicklungsinstanz liegen unter `%AppData%\NewsPlug`; zum Zurücksetzen die App beenden und den
Ordner umbenennen. Konventionen und Regeln stehen in [CLAUDE.md](CLAUDE.md), Änderungen im
[CHANGELOG](CHANGELOG.md).

## Dokumentation

Anforderungen, Plan und Entscheidungen liegen unter [`specs/001-desktop-app/`](specs/001-desktop-app/)
([Spezifikation](specs/001-desktop-app/spec.md), [Plan](specs/001-desktop-app/plan.md),
[Recherche](specs/001-desktop-app/research.md), [Quickstart](specs/001-desktop-app/quickstart.md)); die
Projektprinzipien in [`.specify/memory/constitution.md`](.specify/memory/constitution.md).

## Lizenz und Drittkomponenten

[MIT](LICENSE) © 2026 Benjamin Biber. Verwendete Komponenten und ihre Lizenzen:
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Sicherheitslücken bitte nach [SECURITY.md](SECURITY.md) melden.
